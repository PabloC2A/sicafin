using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ReportesEIndicadores;

namespace SICAFIN.Aplicacion.D10;

/// <summary>Catálogo de los cuatro reportes contables básicos (<c>CU-D10.7</c>, <c>SCRUM-146</c>).</summary>
public enum TipoReporteContableBasico
{
    BalanceGeneral = 1,
    EstadoResultados = 2,
    BalanceComprobacion = 3,
    MayorGeneral = 4,
}

/// <summary>Solicitud de consulta de un reporte contable básico al corte (<c>SCRUM-146</c>).</summary>
public sealed record ConsultarReporteContableBasicoSolicitud(
    TipoReporteContableBasico Tipo,
    DateOnly FechaCorte,
    int? NivelDetalle = null,
    DateOnly? FechaDesde = null,
    Guid? CuentaContableId = null,
    FormatoSalida? FormatoExportacion = null);

/// <summary>
/// Proyección de un reporte contable básico al corte (solo lectura, no persistido),
/// con marca preliminar y líneas para firma manual sobre impresión o PDF.
/// </summary>
public sealed record ReporteContableBasicoDto(
    TablaReporte Tabla,
    bool EsPreliminar,
    bool Cuadra,
    IReadOnlyList<string> LineasFirmaManual,
    ArchivoSalida? ArchivoExportado);

/// <summary>
/// Caso de uso <c>CU-D10.7 Consultar reportes contables básicos</c> (<c>SCRUM-146</c>):
/// consulta al corte balance general, estado de resultados (sin asientos <c>CIERRE</c>),
/// balance de comprobación y mayor general; rechaza fechas futuras, verifica totales de control
/// antes de mostrar o exportar, y nunca persiste filas ni invoca <c>YaProcesado</c>.
/// </summary>
public sealed class ServicioConsultarReportesContablesBasicos(
    IConsultasContables consultasContables,
    IExportadorReporte exportadorReporte,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional asignado a <c>CU-D10.7</c>.</summary>
    public const string PermisoConsultarReportesBasicos = "d10.consultar_reportes_contables_basicos";

    private static readonly IReadOnlyList<string> FirmasManuales =
    [
        "Representante legal",
        "Contador",
    ];

    /// <summary>Consulta y valida un reporte contable básico al corte solicitado.</summary>
    public async Task<RespuestaAplicacion<ReporteContableBasicoDto>> ConsultarReporteBasico(
        ConsultarReporteContableBasicoSolicitud solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var auth = await AutorizarAsync(ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<ReporteContableBasicoDto>.Fallo(auth.Error));
        }

        // CA-2 (Flujo 1a): la fecha de corte no puede ser posterior a hoy.
        var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);
        if (solicitud.FechaCorte > hoy)
        {
            return RespuestaAplicacion.Fallo<ReporteContableBasicoDto>(
                "E-REP-FECHA-FUTURA",
                "La fecha de corte no puede ser posterior a la fecha actual.");
        }

        var fechaDesde = solicitud.FechaDesde ?? new DateOnly(solicitud.FechaCorte.Year, solicitud.FechaCorte.Month, 1);

        Resultado<TablaReporte> consulta = solicitud.Tipo switch
        {
            TipoReporteContableBasico.BalanceGeneral =>
                await consultasContables.BalanceGeneral(solicitud.FechaCorte, solicitud.NivelDetalle, ct).ConfigureAwait(false),
            TipoReporteContableBasico.EstadoResultados =>
                await consultasContables.EstadoResultados(solicitud.FechaCorte, solicitud.NivelDetalle, ct).ConfigureAwait(false),
            TipoReporteContableBasico.BalanceComprobacion =>
                await consultasContables.BalanceComprobacion(solicitud.FechaCorte, solicitud.NivelDetalle, ct).ConfigureAwait(false),
            TipoReporteContableBasico.MayorGeneral =>
                await consultasContables.MayorGeneral(solicitud.CuentaContableId, fechaDesde, solicitud.FechaCorte, ct).ConfigureAwait(false),
            _ => Error.Funcional("E-REP-TIPO", "Seleccione un tipo de reporte contable básico válido."),
        };

        if (consulta.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<ReporteContableBasicoDto>.Fallo(consulta.Error));
        }

        var tabla = consulta.Valor;

        // CA-3 (Flujo 3a): comprobar totales de control antes de mostrar o exportar.
        var validacionCuadre = ValidarTotalesDeControl(solicitud.Tipo, tabla);
        if (validacionCuadre.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<ReporteContableBasicoDto>.Fallo(validacionCuadre.Error));
        }

        ArchivoSalida? archivo = null;
        if (solicitud.FormatoExportacion is { } formato)
        {
            var exportacion = await exportadorReporte.GenerarArchivo(tabla, formato, ct).ConfigureAwait(false);
            if (exportacion.EsFallo)
            {
                return RespuestaAplicacion.Desde(Resultado<ReporteContableBasicoDto>.Fallo(exportacion.Error));
            }

            archivo = exportacion.Valor;
        }

        return RespuestaAplicacion.Exito(new ReporteContableBasicoDto(
            tabla,
            tabla.EsPreliminar,
            Cuadra: true,
            FirmasManuales,
            archivo));
    }

    /// <summary>Exporta una tabla contable básica ya validada a PDF o Excel (sin guardar en base).</summary>
    public async Task<RespuestaAplicacion<ArchivoSalida>> PresentarReporte(
        TipoReporteContableBasico tipo,
        TablaReporte tabla,
        FormatoSalida formato,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tabla);

        var auth = await AutorizarAsync(ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<ArchivoSalida>.Fallo(auth.Error));
        }

        var validacionCuadre = ValidarTotalesDeControl(tipo, tabla);
        if (validacionCuadre.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<ArchivoSalida>.Fallo(validacionCuadre.Error));
        }

        var exportacion = await exportadorReporte.GenerarArchivo(tabla, formato, ct).ConfigureAwait(false);
        return RespuestaAplicacion.Desde(exportacion);
    }

    internal static Resultado ValidarTotalesDeControl(TipoReporteContableBasico tipo, TablaReporte tabla) =>
        tipo switch
        {
            TipoReporteContableBasico.BalanceGeneral => ValidarBalanceGeneral(tabla),
            TipoReporteContableBasico.BalanceComprobacion => ValidarBalanceComprobacion(tabla),
            TipoReporteContableBasico.EstadoResultados => Resultado.Exito(),
            TipoReporteContableBasico.MayorGeneral => Resultado.Exito(),
            _ => Error.Funcional("E-REP-TIPO", "Tipo de reporte contable básico no reconocido."),
        };

    private static Resultado ValidarBalanceGeneral(TablaReporte tabla)
    {
        long activo = 0L;
        long pasivo = 0L;
        long patrimonio = 0L;
        long resultado = 0L;

        foreach (var fila in tabla.Filas)
        {
            var codigo = fila.TryGetValue("codigo", out var c) ? c?.ToString()?.Trim() ?? string.Empty : string.Empty;
            var nivel = fila.TryGetValue("nivel", out var n) && n is int ni ? ni : 0;
            var centavos = ExtraerCentavos(fila, "saldo");

            if (string.Equals(codigo, "RESULTADO", StringComparison.OrdinalIgnoreCase))
            {
                resultado = checked(resultado + centavos);
                continue;
            }

            if (nivel != 1)
            {
                continue;
            }

            if (codigo.StartsWith('1'))
            {
                activo = checked(activo + centavos);
            }
            else if (codigo.StartsWith('2'))
            {
                pasivo = checked(pasivo + centavos);
            }
            else if (codigo.StartsWith('3'))
            {
                patrimonio = checked(patrimonio + centavos);
            }
        }

        return ValidadorCuadreContable.ValidarEcuacionBalance(activo, pasivo, patrimonio, resultado);
    }

    private static Resultado ValidarBalanceComprobacion(TablaReporte tabla)
    {
        long sumaDebe = 0L;
        long sumaHaber = 0L;
        long saldoDeudor = 0L;
        long saldoAcreedor = 0L;

        foreach (var fila in tabla.Filas)
        {
            sumaDebe = checked(sumaDebe + ExtraerCentavos(fila, "suma_debe"));
            sumaHaber = checked(sumaHaber + ExtraerCentavos(fila, "suma_haber"));
            saldoDeudor = checked(saldoDeudor + ExtraerCentavos(fila, "saldo_deudor"));
            saldoAcreedor = checked(saldoAcreedor + ExtraerCentavos(fila, "saldo_acreedor"));
        }

        return ValidadorCuadreContable.ValidarBalanceComprobacion(sumaDebe, sumaHaber, saldoDeudor, saldoAcreedor);
    }

    private static long ExtraerCentavos(IReadOnlyDictionary<string, object?> fila, string clave)
    {
        if (!fila.TryGetValue(clave, out var valor) || valor is null)
        {
            return 0L;
        }

        return valor switch
        {
            Dinero dinero => dinero.Centavos,
            long enteroLargo => enteroLargo,
            int entero => entero,
            _ => 0L,
        };
    }

    private async Task<Resultado> AutorizarAsync(CancellationToken ct)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar reportes contables básicos.");
        }

        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoConsultarReportesBasicos, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    $"El usuario no cuenta con el permiso {PermisoConsultarReportesBasicos}.");
            }

            return Resultado.Exito();
        }
        finally
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
    }
}
