using System.Globalization;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Reportes;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>Catálogo de reportes contables soportados por la secuencia común.</summary>
public enum TipoReporteContable
{
    BalanceGeneral = 1,
    EstadoResultados = 2,
    BalanceComprobacion = 3,
    MayorGeneral = 4,
    DiarioGeneral = 5,
    FlujoEfectivo = 6,
    PlanDeCuentas = 7,
}

/// <summary>Parámetros de entrada para presentar o exportar un reporte contable al corte.</summary>
public sealed record SolicitudReporteContable(
    TipoReporteContable Tipo,
    DateOnly FechaCorte,
    DateOnly? FechaDesde = null,
    int? Nivel = null,
    Guid? CuentaContableId = null);

/// <summary>
/// Caso de uso transversal Presentar y exportar un reporte:
/// consulta las proyecciones contables al corte y delega la generación documental al puerto
/// <see cref="IExportadorReporte"/> sin persistir binarios en base de datos.
/// </summary>
public sealed class PresentarReporte
{
    private const string PermisoReportesBasicos = "d10.consultar_reportes_contables_basicos";
    private const string PermisoOtrosReportes = "d10.consultar_otros_reportes_contables";
    private const string PermisoEstadosFinancieros = "d10.emitir_estados_financieros";
    private const string PermisoPlanCuentas = "d8.mantener_plan_de_cuentas_y_matriz_contable";

    private readonly IConsultasContables _consultas;
    private readonly IExportadorReporte _exportador;
    private readonly IUnidadDeTrabajo? _unidadDeTrabajo;
    private readonly ISesion? _sesion;
    private readonly ISesionUsuarioRepositorio? _sesiones;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa la secuencia común de presentación y exportación de reportes.</summary>
    public PresentarReporte(
        IConsultasContables consultas,
        IExportadorReporte exportador,
        IUnidadDeTrabajo? unidadDeTrabajo = null,
        ISesion? sesion = null,
        ISesionUsuarioRepositorio? sesiones = null,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ArgumentNullException.ThrowIfNull(exportador);

        _consultas = consultas;
        _exportador = exportador;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Consulta y proyecta el reporte contable solicitado en formato tabular para vista previa.</summary>
    public async Task<Resultado<TablaReporte>> ConsultarReporteContable(
        SolicitudReporteContable solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var hoy = RelojNegocio.FechaActual(_reloj);
        if (solicitud.FechaCorte > hoy)
        {
            return Error.Funcional("E-REP-FECHA-FUTURA", "La fecha de corte no puede ser posterior a la fecha actual.");
        }

        var fechaDesdePorDefecto = new DateOnly(solicitud.FechaCorte.Year, solicitud.FechaCorte.Month, 1);

        var consulta = solicitud.Tipo switch
        {
            TipoReporteContable.BalanceGeneral =>
                await _consultas.BalanceGeneral(solicitud.FechaCorte, solicitud.Nivel, ct).ConfigureAwait(false),
            TipoReporteContable.EstadoResultados =>
                await _consultas.EstadoResultados(solicitud.FechaCorte, solicitud.Nivel, ct).ConfigureAwait(false),
            TipoReporteContable.BalanceComprobacion =>
                await _consultas.BalanceComprobacion(solicitud.FechaCorte, solicitud.Nivel, ct).ConfigureAwait(false),
            TipoReporteContable.MayorGeneral =>
                await _consultas.MayorGeneral(
                    solicitud.CuentaContableId,
                    solicitud.FechaDesde ?? fechaDesdePorDefecto,
                    solicitud.FechaCorte,
                    ct).ConfigureAwait(false),
            TipoReporteContable.DiarioGeneral =>
                await _consultas.DiarioGeneral(
                    solicitud.FechaDesde ?? fechaDesdePorDefecto,
                    solicitud.FechaCorte,
                    ct).ConfigureAwait(false),
            TipoReporteContable.FlujoEfectivo =>
                await _consultas.FlujoEfectivo(solicitud.FechaCorte, ct).ConfigureAwait(false),
            TipoReporteContable.PlanDeCuentas =>
                await _consultas.PlanDeCuentas(ct).ConfigureAwait(false),
            _ => ResultTipoInvalido(),
        };

        if (consulta.EsFallo)
        {
            return consulta.Error;
        }

        var cuadre = ValidarTotalesDeControl(solicitud.Tipo, consulta.Valor);
        return cuadre.EsFallo ? cuadre.Error : consulta;

        static Resultado<TablaReporte> ResultTipoInvalido() =>
            Error.Funcional("E-REP-TIPO", "El tipo de reporte contable solicitado no es válido.");
    }

    internal static Resultado ValidarTotalesDeControl(TipoReporteContable tipo, TablaReporte tabla) =>
        tipo switch
        {
            TipoReporteContable.BalanceGeneral => ValidarBalanceGeneral(tabla),
            TipoReporteContable.BalanceComprobacion => ValidarBalanceComprobacion(tabla),
            TipoReporteContable.MayorGeneral => ValidarMayorGeneralTabla(tabla),
            TipoReporteContable.EstadoResultados
                or TipoReporteContable.DiarioGeneral
                or TipoReporteContable.FlujoEfectivo
                or TipoReporteContable.PlanDeCuentas => Resultado.Exito(),
            _ => Error.Funcional("E-REP-TIPO", "El tipo de reporte contable solicitado no es válido."),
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

    private static Resultado ValidarMayorGeneralTabla(TablaReporte tabla)
    {
        if (tabla.Filas.Count == 0)
        {
            return ValidadorCuadreContable.ValidarMayorGeneral(0L, 0L, 0L);
        }

        var porCuenta = new Dictionary<string, List<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
        foreach (var fila in tabla.Filas)
        {
            var codigo = fila.TryGetValue("codigo", out var c) ? c?.ToString()?.Trim() ?? string.Empty : string.Empty;
            if (!porCuenta.TryGetValue(codigo, out var grupo))
            {
                grupo = [];
                porCuenta[codigo] = grupo;
            }

            grupo.Add(fila);
        }

        foreach (var (codigo, grupo) in porCuenta)
        {
            var indiceMovimiento = 0;
            var saldoInicial = 0L;
            var primera = grupo[0];
            var numPrimera = primera.TryGetValue("numero", out var numVal) ? numVal?.ToString()?.Trim() : null;
            if (string.Equals(numPrimera, "SALDO_INICIAL", StringComparison.OrdinalIgnoreCase))
            {
                saldoInicial = ExtraerCentavos(primera, "saldo");
                indiceMovimiento = 1;
            }

            if (indiceMovimiento >= grupo.Count)
            {
                var soloInicial = ValidadorCuadreContable.ValidarMayorGeneral(saldoInicial, 0L, saldoInicial);
                if (soloInicial.EsFallo)
                {
                    return soloInicial.Error;
                }

                continue;
            }

            var saldoCorridoD = saldoInicial;
            var saldoCorridoA = saldoInicial;
            var consistenteD = true;
            var consistenteA = true;
            var deltaDebeMenosHaber = 0L;
            var saldoFinal = 0L;

            for (var i = indiceMovimiento; i < grupo.Count; i++)
            {
                var mov = grupo[i];
                var debe = ExtraerCentavos(mov, "debe");
                var haber = ExtraerCentavos(mov, "haber");
                var saldo = ExtraerCentavos(mov, "saldo");
                var efectoD = checked(debe - haber);

                deltaDebeMenosHaber = checked(deltaDebeMenosHaber + efectoD);
                saldoCorridoD = checked(saldoCorridoD + efectoD);
                saldoCorridoA = checked(saldoCorridoA - efectoD);
                if (saldo != saldoCorridoD)
                {
                    consistenteD = false;
                }

                if (saldo != saldoCorridoA)
                {
                    consistenteA = false;
                }

                saldoFinal = saldo;
            }

            var variacion = consistenteA && !consistenteD ? -deltaDebeMenosHaber : deltaDebeMenosHaber;
            var validacion = ValidadorCuadreContable.ValidarMayorGeneral(saldoInicial, variacion, saldoFinal);
            if (validacion.EsFallo)
            {
                return validacion.Error;
            }

            if (!consistenteD && !consistenteA)
            {
                return Error.Funcional(
                    "E-REP-NO-CUADRA",
                    $"El saldo corrido del mayor general presenta inconsistencia en la cuenta '{codigo}'.");
            }
        }

        return Resultado.Exito();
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

    /// <summary>Presenta una tabla contable validada para vista previa en el cliente.</summary>
    public Task<Resultado<TablaReporte>> Presentar(
        SolicitudReporteContable solicitud,
        CancellationToken ct = default) =>
        ConsultarReporteContable(solicitud, ct);

    /// <summary>Consulta el reporte contable devolviendo una respuesta libre de tipos de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<TablaReporte>> ConsultarParaServicio(
        SolicitudReporteContable solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var auth = await AutorizarParaServicioAsync(solicitud.Tipo, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return RespuestaAplicacion.Desde<TablaReporte>(auth.Error);
        }

        return RespuestaAplicacion.Desde(await ConsultarReporteContable(solicitud, ct).ConfigureAwait(false));
    }

    /// <summary>Exporta el reporte sobre <paramref name="destino"/> devolviendo una respuesta libre de tipos de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<MetadatosArchivoSalida>> ExportarEnFlujoParaServicio(
        SolicitudReporteContable solicitud,
        FormatoSalida formato,
        Stream destino,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var auth = await AutorizarParaServicioAsync(solicitud.Tipo, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return RespuestaAplicacion.Desde<MetadatosArchivoSalida>(auth.Error);
        }

        return RespuestaAplicacion.Desde(await ExportarEnFlujo(solicitud, formato, destino, ct).ConfigureAwait(false));
    }

    private async Task<Resultado> AutorizarParaServicioAsync(TipoReporteContable tipo, CancellationToken ct)
    {
        if (_sesion is null || _sesiones is null || _unidadDeTrabajo is null)
        {
            return Error.Tecnico(
                "E-SEG-CONFIGURACION",
                "El servicio de reportes requiere sesión, repositorio de permisos y unidad de trabajo configurados.");
        }

        if (!_sesion.Autenticada ||
            _sesion.EsSistema ||
            _sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para consultar o exportar reportes.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(actorId, ct).ConfigureAwait(false);
        var autorizado = tipo switch
        {
            TipoReporteContable.BalanceGeneral
                or TipoReporteContable.EstadoResultados
                or TipoReporteContable.BalanceComprobacion
                or TipoReporteContable.MayorGeneral =>
                rolesYPermisos.Permisos.Contains(PermisoReportesBasicos, StringComparer.Ordinal)
                || rolesYPermisos.Permisos.Contains(PermisoEstadosFinancieros, StringComparer.Ordinal),
            TipoReporteContable.DiarioGeneral or TipoReporteContable.FlujoEfectivo =>
                rolesYPermisos.Permisos.Contains(PermisoOtrosReportes, StringComparer.Ordinal)
                || rolesYPermisos.Permisos.Contains(PermisoEstadosFinancieros, StringComparer.Ordinal),
            TipoReporteContable.PlanDeCuentas =>
                rolesYPermisos.Permisos.Contains(PermisoReportesBasicos, StringComparer.Ordinal)
                || rolesYPermisos.Permisos.Contains(PermisoOtrosReportes, StringComparer.Ordinal)
                || rolesYPermisos.Permisos.Contains(PermisoPlanCuentas, StringComparer.Ordinal),
            _ => false,
        };

        return autorizado
            ? Resultado.Exito()
            : Error.Funcional("E-SEG-PERMISO", "No cuenta con el permiso vigente para consultar o exportar este reporte contable.");
    }

    /// <summary>Valida una proyección tabular existente para vista previa.</summary>
    public static Task<Resultado<TablaReporte>> Presentar(TablaReporte tabla, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tabla);
        ct.ThrowIfCancellationRequested();

        if (tabla.Columnas.Count == 0)
        {
            return Task.FromResult(Resultado<TablaReporte>.Fallo(
                Error.Funcional("E-REP-SIN-COLUMNAS", "El reporte no contiene columnas definidas para presentar.")));
        }

        return Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
    }

    /// <summary>Exporta una tabla ya consultada al formato documental indicado.</summary>
    public Task<Resultado<ArchivoSalida>> Exportar(
        TablaReporte tabla,
        FormatoSalida formato,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tabla);
        return _exportador.GenerarArchivo(tabla, formato, ct);
    }

    /// <summary>Consulta el reporte solicitado y lo exporta al formato documental indicado.</summary>
    public async Task<Resultado<ArchivoSalida>> Exportar(
        SolicitudReporteContable solicitud,
        FormatoSalida formato,
        CancellationToken ct = default)
    {
        var consulta = await ConsultarReporteContable(solicitud, ct).ConfigureAwait(false);
        if (consulta.EsFallo)
        {
            return consulta.Error;
        }

        return await _exportador.GenerarArchivo(consulta.Valor, formato, ct).ConfigureAwait(false);
    }

    /// <summary>Exporta una tabla directamente sobre <paramref name="destino"/> sin retener duplicados.</summary>
    public Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
        TablaReporte tabla,
        FormatoSalida formato,
        Stream destino,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tabla);
        ArgumentNullException.ThrowIfNull(destino);
        return _exportador.ExportarEnFlujo(tabla, formato, destino, ct);
    }

    /// <summary>Consulta el reporte solicitado y lo exporta directamente sobre <paramref name="destino"/>.</summary>
    public async Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
        SolicitudReporteContable solicitud,
        FormatoSalida formato,
        Stream destino,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(destino);

        var consulta = await ConsultarReporteContable(solicitud, ct).ConfigureAwait(false);
        if (consulta.EsFallo)
        {
            return consulta.Error;
        }

        return await _exportador.ExportarEnFlujo(consulta.Valor, formato, destino, ct).ConfigureAwait(false);
    }

    /// <summary>Solicita impresión en servidor (siempre rechazada con <c>E-REP-IMPRESION-CLIENTE</c>).</summary>
    public Task<Resultado> Imprimir(TablaReporte tabla, string impresora, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tabla);
        return _exportador.Imprimir(tabla, impresora, ct);
    }

    /// <summary>
    /// Formatea el valor de una celda tabular de manera uniforme para vista previa y exportación PDF.
    /// </summary>
    public static string FormatearCeldaTexto(object? valor) => valor switch
    {
        null => string.Empty,
        Dinero dinero => dinero.ADolares().ToString("N2", CultureInfo.InvariantCulture),
        Tasa tasa => tasa.APorcentaje().ToString("N4", CultureInfo.InvariantCulture),
        decimal montoDecimal => montoDecimal.ToString("N2", CultureInfo.InvariantCulture),
        long enteroLargo => enteroLargo.ToString(CultureInfo.InvariantCulture),
        int entero => entero.ToString(CultureInfo.InvariantCulture),
        bool booleano => booleano ? "Sí" : "No",
        DateOnly fecha => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTimeOffset fechaHoraUtc => fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
        _ => Convert.ToString(valor, CultureInfo.InvariantCulture) ?? string.Empty,
    };
}
