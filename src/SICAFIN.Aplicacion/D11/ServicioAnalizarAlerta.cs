using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.D11;

/// <summary>Comando idempotente para registrar la revisión de una alerta de lavado (<c>CU-D11.2</c>, <c>SCRUM-90</c>).</summary>
public sealed record RevisarAlertaComando(
    Guid ComandoId,
    Guid AlertaLavadoId,
    string? Analisis);

/// <summary>Comando idempotente para registrar la decisión del oficial y cerrar una alerta (<c>CU-D11.2</c>, <c>SCRUM-90</c>).</summary>
public sealed record CerrarAlertaComando(
    Guid ComandoId,
    Guid AlertaLavadoId,
    string? Decision,
    string? Analisis = null);

/// <summary>Consulta de solo lectura para listar alertas de lavado bajo reserva (<c>CU-D11.2</c>, <c>SCRUM-90</c>).</summary>
public sealed record ConsultarAlertasConsulta(
    string? Estado = null,
    string? Decision = null,
    int Limite = 200);

/// <summary>Resultado confirmado de revisar o cerrar una alerta de lavado (<c>SCRUM-90</c>).</summary>
public sealed record AlertaAnalizadaDto(
    Guid AlertaLavadoId,
    string Estado,
    string Analisis,
    DateOnly FechaRevision,
    string? Decision,
    Guid OficialId,
    int? PlazoRosDiasTermino,
    string Huella);

/// <summary>Resumen de solo lectura de una alerta de lavado (<c>SCRUM-90</c>).</summary>
public sealed record AlertaLavadoResumenDto(
    Guid AlertaLavadoId,
    Guid? ContraparteId,
    Guid SenalId,
    Guid? TransaccionId,
    DateOnly Fecha,
    long MontoCentavos,
    string Motivo,
    string Estado,
    string? Analisis,
    DateOnly? FechaRevision,
    string? Decision,
    Guid OficialId);

/// <summary>
/// Caso de uso <c>CU-D11.2 Analizar alerta</c> (<c>SD-D11.2</c>, <c>SCRUM-90</c>):
/// permite al oficial de cumplimiento (o al representante legal con suplencia temporal vigente)
/// revisar y cerrar alertas de operaciones inusuales, y al auditor consultarlas en solo lectura
/// bajo estricta reserva legal (<c>SEPS-2025-0174</c>, <c>JPRF-T-2025-0158</c>, <c>DEC-43</c>, <c>DEC-103</c>).
/// </summary>
public sealed class ServicioAnalizarAlerta(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAlertaLavadoRepositorio alertas,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";
    public const string RolAuditor = "AUDITOR";
    public const string PermisoAnalizarAlerta = "d11.analizar_alerta";

    public const string OperacionRevisar = "D11.RevisarAlerta";
    public const string OperacionCerrar = "D11.CerrarAlerta";

    public const string CodigoErrorAuditorSoloLectura = "E-SEG-AUDITOR-SOLO-LECTURA";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorAlertaNoEncontrada = "E-PLA-ALERTA-NO-ENCONTRADA";

    private const string TablaAlertaLavado = "pla_alerta_lavado";
    private const string CodigoParametroPlazoRos = "PLAZO_ROS";

    /// <summary>Registra la revisión del oficial dejando la alerta en estado <c>REVISADA</c> (flujo 3a).</summary>
    public Task<Resultado<AlertaAnalizadaDto>> RevisarAlerta(
        RevisarAlertaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRevisar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<AlertaAnalizadaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<AlertaAnalizadaDto>> RevisarAlertaParaServicio(
        RevisarAlertaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRevisar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<AlertaAnalizadaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra la decisión documentada del oficial y cierra la alerta en <c>pla_alerta_lavado</c>.</summary>
    public Task<Resultado<AlertaAnalizadaDto>> CerrarAlerta(
        CerrarAlertaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaCerrar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<AlertaAnalizadaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<AlertaAnalizadaDto>> CerrarAlertaParaServicio(
        CerrarAlertaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaCerrar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<AlertaAnalizadaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>
    /// Consulta de solo lectura de alertas de lavado para el oficial de cumplimiento (o suplente vigente)
    /// y el auditor en solo lectura evaluadora bajo estricta reserva legal (<c>DEC-103</c>).
    /// </summary>
    public async Task<Resultado<IReadOnlyList<AlertaLavadoResumenDto>>> ConsultarAlertas(
        ConsultarAlertasConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var filtro = consulta ?? new ConsultarAlertasConsulta();
        string? estadoFiltro = null;
        if (!string.IsNullOrWhiteSpace(filtro.Estado))
        {
            estadoFiltro = filtro.Estado.Trim().ToUpperInvariant();
            if (estadoFiltro is not (AlertaLavado.EstadoPendiente or AlertaLavado.EstadoRevisada or AlertaLavado.EstadoCerrada))
            {
                return Error.Funcional(
                    AlertaLavado.CodigoErrorEstado,
                    "El estado indicado para filtrar alertas debe ser PENDIENTE, REVISADA o CERRADA.");
            }
        }

        string? decisionFiltro = null;
        if (!string.IsNullOrWhiteSpace(filtro.Decision))
        {
            var decisionValida = AlertaLavado.ValidarDecision(filtro.Decision);
            if (decisionValida.EsFallo)
            {
                return decisionValida.Error;
            }

            decisionFiltro = decisionValida.Valor;
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarLectura(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var lista = await alertas.Listar(tx, estadoFiltro, decisionFiltro, filtro.Limite, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            IReadOnlyList<AlertaLavadoResumenDto> resultado = lista.Select(static a => new AlertaLavadoResumenDto(
                a.AlertaLavadoId,
                a.ContraparteId,
                a.SenalId,
                a.TransaccionId,
                a.Fecha,
                a.Monto.Centavos,
                a.Motivo,
                a.Estado,
                a.Analisis,
                a.FechaRevision,
                a.Decision,
                a.OficialId)).ToArray();

            return Resultado<IReadOnlyList<AlertaLavadoResumenDto>>.Exito(resultado);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<AlertaLavadoResumenDto>>> ConsultarAlertasParaServicio(
        ConsultarAlertasConsulta? consulta = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarAlertas(consulta, ct).ConfigureAwait(false));

    private Resultado<EstrategiaRevisarAlerta> PrepararEstrategiaRevisar(RevisarAlertaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.AlertaLavadoId == Guid.Empty)
        {
            return Error.Funcional(AlertaLavado.CodigoErrorDatos, "El identificador de la alerta de lavado es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.AlertaLavadoId,
            Analisis = comando.Analisis?.Trim(),
        });

        return new EstrategiaRevisarAlerta(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaCerrarAlerta> PrepararEstrategiaCerrar(CerrarAlertaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.AlertaLavadoId == Guid.Empty)
        {
            return Error.Funcional(AlertaLavado.CodigoErrorDatos, "El identificador de la alerta de lavado es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.AlertaLavadoId,
            Decision = comando.Decision?.Trim().ToUpperInvariant(),
            Analisis = comando.Analisis?.Trim(),
        });

        return new EstrategiaCerrarAlerta(this, comando, actor.Valor, huella);
    }

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional(CodigoErrorSesion, "Se requiere una sesión de usuario autenticada.");
        }

        return actorId;
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarEscritura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (actor.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorAuditorSoloLectura,
                "El rol Auditor tiene acceso exclusivo de solo lectura evaluadora y no puede revisar ni cerrar alertas de lavado.");
        }

        return actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            && actor.Permisos.Contains(PermisoAnalizarAlerta, StringComparer.Ordinal)
                ? Resultado.Exito()
                : Error.Funcional(
                    CodigoErrorPermiso,
                    "Se requieren el rol Oficial de cumplimiento (o suplencia temporal vigente) y el permiso d11.analizar_alerta.");
    }

    private async Task<Resultado> AutorizarLectura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var rolHabilitado = actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            || actor.Roles.Contains(RolAuditor, StringComparer.Ordinal);

        return rolHabilitado && actor.Permisos.Contains(PermisoAnalizarAlerta, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Oficial de cumplimiento o Auditor con permiso d11.analizar_alerta bajo reserva legal.");
    }

    private async Task<Resultado<SalidaComando<AlertaAnalizadaDto>>> EjecutarRevisar(
        ITransaccionUnidadDeTrabajo tx,
        RevisarAlertaComando comando,
        string huella,
        CancellationToken ct)
    {
        var alerta = await alertas.ObtenerPorId(tx, comando.AlertaLavadoId, ct).ConfigureAwait(false);
        if (alerta is null)
        {
            return Error.Funcional(CodigoErrorAlertaNoEncontrada, "La alerta de lavado indicada no existe.");
        }

        var fechaOperativa = await alertas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para revisar la alerta.");
        }

        var revisada = alerta.Revisar(comando.Analisis, fechaOperativa.Value);
        if (revisada.EsFallo)
        {
            return revisada.Error;
        }

        var actualizada = await alertas.ActualizarAnalisis(tx, revisada.Valor, ct).ConfigureAwait(false);
        if (!actualizada)
        {
            return Error.Funcional(CodigoErrorAlertaNoEncontrada, "La alerta de lavado indicada no existe.");
        }

        var dto = new AlertaAnalizadaDto(
            revisada.Valor.AlertaLavadoId,
            revisada.Valor.Estado,
            revisada.Valor.Analisis!,
            revisada.Valor.FechaRevision!.Value,
            revisada.Valor.Decision,
            revisada.Valor.OficialId,
            PlazoRosDiasTermino: null,
            huella);

        return new SalidaComando<AlertaAnalizadaDto>(revisada.Valor.AlertaLavadoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<AlertaAnalizadaDto>>> EjecutarCerrar(
        ITransaccionUnidadDeTrabajo tx,
        CerrarAlertaComando comando,
        string huella,
        CancellationToken ct)
    {
        var alerta = await alertas.ObtenerPorId(tx, comando.AlertaLavadoId, ct).ConfigureAwait(false);
        if (alerta is null)
        {
            return Error.Funcional(CodigoErrorAlertaNoEncontrada, "La alerta de lavado indicada no existe.");
        }

        var fechaOperativa = await alertas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para cerrar la alerta.");
        }

        var cerrada = alerta.Cerrar(comando.Decision, comando.Analisis, fechaOperativa.Value);
        if (cerrada.EsFallo)
        {
            return cerrada.Error;
        }

        int? plazoRosDias = null;
        if (cerrada.Valor.Decision == AlertaLavado.DecisionReportar)
        {
            var parametroPlazo = await parametrosVigentes
                .ObtenerVigente(CodigoParametroPlazoRos, fechaOperativa.Value, ct)
                .ConfigureAwait(false);
            if (parametroPlazo is not null)
            {
                plazoRosDias = checked((int)parametroPlazo.Valor);
            }
        }

        var actualizada = await alertas.ActualizarAnalisis(tx, cerrada.Valor, ct).ConfigureAwait(false);
        if (!actualizada)
        {
            return Error.Funcional(CodigoErrorAlertaNoEncontrada, "La alerta de lavado indicada no existe.");
        }

        var dto = new AlertaAnalizadaDto(
            cerrada.Valor.AlertaLavadoId,
            cerrada.Valor.Estado,
            cerrada.Valor.Analisis!,
            cerrada.Valor.FechaRevision!.Value,
            cerrada.Valor.Decision,
            cerrada.Valor.OficialId,
            plazoRosDias,
            huella);

        return new SalidaComando<AlertaAnalizadaDto>(cerrada.Valor.AlertaLavadoId.ToString("D"), dto);
    }

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed class EstrategiaRevisarAlerta(
        ServicioAnalizarAlerta servicio,
        RevisarAlertaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<AlertaAnalizadaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRevisar;

        public string EntidadTabla => TablaAlertaLavado;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AlertaAnalizadaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRevisar(transaccion, comando, huella, ct);

        public Resultado<AlertaAnalizadaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<AlertaAnalizadaDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaCerrarAlerta(
        ServicioAnalizarAlerta servicio,
        CerrarAlertaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<AlertaAnalizadaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionCerrar;

        public string EntidadTabla => TablaAlertaLavado;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AlertaAnalizadaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCerrar(transaccion, comando, huella, ct);

        public Resultado<AlertaAnalizadaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<AlertaAnalizadaDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
