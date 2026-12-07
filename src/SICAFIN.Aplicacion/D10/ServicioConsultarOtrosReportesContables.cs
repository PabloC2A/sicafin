using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.D10;

/// <summary>Catálogo de otros reportes contables operativos (<c>CU-D10.1</c>, <c>SCRUM-58</c>).</summary>
public enum TipoOtroReporteContable
{
    DiarioGeneral = 1,
    SaldosAlCorte = 2,
    FlujoEfectivo = 3,
    PresupuestoContraReal = 4,
    PlanDeCuentas = 5,
}

/// <summary>Solicitud de consulta de otros reportes contables de solo lectura (<c>SCRUM-58</c>).</summary>
public sealed record ConsultarOtroReporteContableSolicitud(
    TipoOtroReporteContable Tipo,
    DateOnly? FechaDesde = null,
    DateOnly? FechaCorte = null,
    IReadOnlyList<string>? GruposContables = null,
    Guid? EjercicioId = null,
    FormatoSalida? FormatoExportacion = null);

/// <summary>Resultado de consulta y exportación opcional (no persistido) de otros reportes contables.</summary>
public sealed record OtroReporteContableDto(
    TablaReporte Tabla,
    ArchivoSalida? ArchivoExportado);

/// <summary>
/// Caso de uso <c>CU-D10.1 Consultar otros reportes contables</c> (<c>SCRUM-58</c>):
/// consulta vistas operativas sobre asientos aprobados (diario general, saldos al corte, flujo de
/// efectivo, presupuesto contra real o plan de cuentas) y opcionalmente genera PDF o Excel sin guardar
/// registros en base de datos.
/// </summary>
public sealed class ServicioConsultarOtrosReportesContables(
    IConsultasContables consultasContables,
    IExportadorReporte exportadorReporte,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional asignado a <c>CU-D10.1</c>.</summary>
    public const string PermisoConsultarOtrosReportes = "d10.consultar_otros_reportes_contables";

    /// <summary>Consulta el reporte contable operativo solicitado y, si se pidió, genera el archivo de salida.</summary>
    public async Task<RespuestaAplicacion<OtroReporteContableDto>> ConsultarReporte(
        ConsultarOtroReporteContableSolicitud solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var auth = await AutorizarAsync(ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<OtroReporteContableDto>.Fallo(auth.Error));
        }

        var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);
        var fechaCorte = solicitud.FechaCorte ?? hoy;
        var fechaDesde = solicitud.FechaDesde ?? new DateOnly(fechaCorte.Year, fechaCorte.Month, 1);

        Resultado<TablaReporte> consulta = solicitud.Tipo switch
        {
            TipoOtroReporteContable.DiarioGeneral =>
                await consultasContables.DiarioGeneral(fechaDesde, fechaCorte, ct).ConfigureAwait(false),
            TipoOtroReporteContable.SaldosAlCorte =>
                await consultasContables.SaldosAlCorte(
                    fechaCorte,
                    solicitud.GruposContables is { Count: > 0 } g ? g : ["1", "2", "3", "4", "5"],
                    ct).ConfigureAwait(false),
            TipoOtroReporteContable.FlujoEfectivo =>
                await consultasContables.FlujoEfectivo(fechaCorte, ct).ConfigureAwait(false),
            TipoOtroReporteContable.PresupuestoContraReal =>
                solicitud.EjercicioId is { } ej && ej != Guid.Empty
                    ? await consultasContables.PresupuestoContraReal(ej, ct).ConfigureAwait(false)
                    : Error.Funcional("E-REP-EJERCICIO", "Seleccione un ejercicio fiscal válido para consultar presupuesto contra real."),
            TipoOtroReporteContable.PlanDeCuentas =>
                await consultasContables.PlanDeCuentas(ct).ConfigureAwait(false),
            _ => Error.Funcional("E-REP-TIPO", "Seleccione un tipo de reporte contable operativo válido."),
        };

        if (consulta.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<OtroReporteContableDto>.Fallo(consulta.Error));
        }

        ArchivoSalida? archivo = null;
        if (solicitud.FormatoExportacion is { } formato)
        {
            var exportacion = await exportadorReporte.GenerarArchivo(consulta.Valor, formato, ct).ConfigureAwait(false);
            if (exportacion.EsFallo)
            {
                return RespuestaAplicacion.Desde(Resultado<OtroReporteContableDto>.Fallo(exportacion.Error));
            }

            archivo = exportacion.Valor;
        }

        return RespuestaAplicacion.Exito(new OtroReporteContableDto(consulta.Valor, archivo));
    }

    /// <summary>Exporta una tabla ya vista en vista previa al formato PDF o Excel sin guardarla.</summary>
    public async Task<RespuestaAplicacion<ArchivoSalida>> PresentarReporte(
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

        var presentacion = await PresentarReporteComun(tabla, formato, ct).ConfigureAwait(false);
        return RespuestaAplicacion.Desde(presentacion);
    }

    private Task<Resultado<ArchivoSalida>> PresentarReporteComun(
        TablaReporte tabla,
        FormatoSalida formato,
        CancellationToken ct) =>
        exportadorReporte.GenerarArchivo(tabla, formato, ct);

    private async Task<Resultado> AutorizarAsync(CancellationToken ct)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar otros reportes contables.");
        }

        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoConsultarOtrosReportes, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    $"El usuario no cuenta con el permiso {PermisoConsultarOtrosReportes}.");
            }

            return Resultado.Exito();
        }
        finally
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
    }
}
