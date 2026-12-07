using System.Globalization;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>Catálogo de reportes contables soportados por la secuencia común SD-C4.</summary>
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
/// Caso de uso transversal <c>SD-C4 Presentar y exportar un reporte</c> (<c>SCRUM-147</c>):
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
    public Task<Resultado<TablaReporte>> ConsultarReporteContable(
        SolicitudReporteContable solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var hoy = DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);
        if (solicitud.FechaCorte > hoy)
        {
            return Task.FromResult(Resultado<TablaReporte>.Fallo(
                Error.Funcional("E-REP-FECHA-FUTURA", "La fecha de corte no puede ser posterior a la fecha actual.")));
        }

        var fechaDesdePorDefecto = new DateOnly(solicitud.FechaCorte.Year, solicitud.FechaCorte.Month, 1);

        return solicitud.Tipo switch
        {
            TipoReporteContable.BalanceGeneral =>
                _consultas.BalanceGeneral(solicitud.FechaCorte, solicitud.Nivel, ct),
            TipoReporteContable.EstadoResultados =>
                _consultas.EstadoResultados(solicitud.FechaCorte, solicitud.Nivel, ct),
            TipoReporteContable.BalanceComprobacion =>
                _consultas.BalanceComprobacion(solicitud.FechaCorte, solicitud.Nivel, ct),
            TipoReporteContable.MayorGeneral =>
                _consultas.MayorGeneral(
                    solicitud.CuentaContableId,
                    solicitud.FechaDesde ?? fechaDesdePorDefecto,
                    solicitud.FechaCorte,
                    ct),
            TipoReporteContable.DiarioGeneral =>
                _consultas.DiarioGeneral(
                    solicitud.FechaDesde ?? fechaDesdePorDefecto,
                    solicitud.FechaCorte,
                    ct),
            TipoReporteContable.FlujoEfectivo =>
                _consultas.FlujoEfectivo(solicitud.FechaCorte, ct),
            TipoReporteContable.PlanDeCuentas =>
                _consultas.PlanDeCuentas(ct),
            _ => Task.FromResult(Resultado<TablaReporte>.Fallo(
                Error.Funcional("E-REP-TIPO", "El tipo de reporte contable solicitado no es válido."))),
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

        await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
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
