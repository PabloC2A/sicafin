using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D13;

/// <summary>Comando idempotente para registrar un incidente de seguridad (<c>CU-D13.8</c>).</summary>
public sealed record RegistrarIncidenteSeguridadComando(
    Guid ComandoId,
    DateTimeOffset DetectadoUtc,
    DateTimeOffset? FechaConocimientoUtc,
    string Tipo,
    bool AfectaDatosPersonales,
    long TitularesAfectados,
    string Medidas,
    IReadOnlyList<Guid>? ArchivoEvidenciaIds = null);

/// <summary>Comando idempotente para actualizar medidas de contención y fecha de conocimiento de un incidente (<c>CU-D13.8</c>).</summary>
public sealed record RegistrarContencionIncidenteComando(
    Guid ComandoId,
    Guid IncidenteId,
    string Medidas,
    DateTimeOffset? FechaConocimientoUtc = null,
    IReadOnlyList<Guid>? ArchivoEvidenciaIds = null);

/// <summary>Comando idempotente para marcar excepción de riesgo improbable LOPDP Art. 43 (<c>CA-3</c>).</summary>
public sealed record MarcarRiesgoImprobableComando(
    Guid ComandoId,
    Guid IncidenteId,
    string JustificacionRiesgo);

/// <summary>Comando idempotente para documentar una notificación legal separada del incidente (<c>CA-1</c>).</summary>
public sealed record NotificarIncidenteSeguridadComando(
    Guid ComandoId,
    Guid IncidenteId,
    string Destinatario,
    DateTimeOffset FechaNotificacionUtc);

/// <summary>Comando idempotente para registrar medidas correctivas de cierre del incidente (<c>CU-D13.8</c>).</summary>
public sealed record CerrarIncidenteSeguridadComando(
    Guid ComandoId,
    Guid IncidenteId,
    string MedidasCorrectivas,
    IReadOnlyList<Guid>? ArchivoEvidenciaIds = null);

/// <summary>Proyección libre de dominio de un incidente de seguridad y sus vencimientos normativos (<c>ADR-034</c>).</summary>
public sealed record IncidenteSeguridadDto(
    Guid IncidenteId,
    DateTimeOffset DetectadoUtc,
    DateTimeOffset? FechaConocimientoUtc,
    string Tipo,
    bool AfectaDatosPersonales,
    long TitularesAfectados,
    DateTimeOffset? NotificadoAutoridadUtc,
    DateTimeOffset? NotificadoSepsUtc,
    DateTimeOffset? NotificadoCsirtUtc,
    DateTimeOffset? NotificadoTitularesUtc,
    DateTimeOffset? NotificadoDesdeEncargadoUtc,
    bool RiesgoImprobable,
    string? JustificacionRiesgo,
    string Medidas,
    DateOnly? FechaLimiteAutoridades,
    DateOnly? FechaLimiteTitulares,
    DateOnly? FechaLimiteEncargado,
    long? PlazoAutoridadesValor,
    long? PlazoTitularesValor,
    long? PlazoEncargadoValor,
    bool? AutoridadEnPlazo,
    bool? SepsEnPlazo,
    bool? CsirtEnPlazo,
    bool? TitularesEnPlazo,
    bool? EncargadoEnPlazo,
    IReadOnlyList<Guid> ArchivoEvidenciaIds,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D13.8 Gestionar incidente de seguridad</c> (<c>SD-D13.8</c>, <c>SCRUM-111</c>):
/// registra incidentes de seguridad y vulneraciones de datos personales, calcula los tres vencimientos
/// LOPDP desde <c>reg_parametro_normativo</c> (<c>PLAZO_NOTIFICACION_VULNERACION</c>,
/// <c>PLAZO_NOTIFICACION_TITULAR</c>, <c>PLAZO_NOTIFICACION_ENCARGADO</c>), documenta notificaciones
/// manuales separadas a SPDP/SEPS/CSIRT/titulares/encargado, gestiona la excepción de riesgo improbable
/// con justificación obligatoria y cierra el incidente con medidas correctivas.
/// </summary>
public sealed class ServicioGestionarIncidenteDeSeguridad(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IIncidenteSeguridadRepositorio incidentes,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    TimeProvider reloj)
{
    /// <summary>Código del permiso funcional asignado al caso de uso (<c>SCRUM-111</c>).</summary>
    public const string PermisoGestionarIncidenteDeSeguridad = "d13.gestionar_incidente_de_seguridad";

    private const string TablaIncidentes = "aud_incidente_seguridad";
    private const string OperacionRegistrar = "D13.RegistrarIncidenteSeguridad";
    private const string OperacionContencion = "D13.RegistrarContencionIncidente";
    private const string OperacionRiesgoImprobable = "D13.MarcarRiesgoImprobableIncidente";
    private const string OperacionNotificar = "D13.NotificarIncidenteSeguridad";
    private const string OperacionCerrar = "D13.CerrarIncidenteSeguridad";

    /// <summary>
    /// Registra un incidente de seguridad con sus evidencias y calcula los vencimientos de notificación vigentes
    /// (<c>ServicioGestionarIncidenteDeSeguridad.registrarIncidente</c>; <c>CA-1</c>, <c>CA-2</c>, <c>CA-4</c>, <c>CA-5</c>).
    /// </summary>
    public Task<RespuestaAplicacion<IncidenteSeguridadDto>> RegistrarIncidente(
        RegistrarIncidenteSeguridadComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        var tipoRes = IncidenteSeguridad.ParsearTipo(comando.Tipo);
        if (tipoRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                tipoRes.Error.Codigo,
                tipoRes.Error.Mensaje));
        }

        var detectadoUtc = comando.DetectadoUtc == default
            ? reloj.GetUtcNow().ToUniversalTime()
            : comando.DetectadoUtc.ToUniversalTime();
        var conocimientoUtc = comando.FechaConocimientoUtc?.ToUniversalTime();
        var evidencias = NormalizarEvidencias(comando.ArchivoEvidenciaIds);
        var huella = CalcularHuellaRegistro(
            detectadoUtc,
            conocimientoUtc,
            IncidenteSeguridad.TipoATexto(tipoRes.Valor),
            comando.AfectaDatosPersonales,
            comando.TitularesAfectados,
            comando.Medidas,
            evidencias);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarIncidente(
                this,
                comando.ComandoId,
                actorId,
                detectadoUtc,
                conocimientoUtc,
                tipoRes.Valor,
                comando.AfectaDatosPersonales,
                comando.TitularesAfectados,
                comando.Medidas,
                evidencias,
                huella),
            ct);
    }

    /// <summary>Actualiza medidas de contención y opcionalmente registra la fecha de conocimiento del incidente.</summary>
    public Task<RespuestaAplicacion<IncidenteSeguridadDto>> RegistrarContencion(
        RegistrarContencionIncidenteComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.IncidenteId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-INCIDENTE-ID",
                "El identificador del incidente de seguridad es obligatorio."));
        }

        var conocimientoUtc = comando.FechaConocimientoUtc?.ToUniversalTime();
        var evidencias = NormalizarEvidencias(comando.ArchivoEvidenciaIds);
        var huella = CalcularHuellaContencion(comando.IncidenteId, comando.Medidas, conocimientoUtc, evidencias);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarContencion(
                this,
                comando.ComandoId,
                actorId,
                comando.IncidenteId,
                comando.Medidas,
                conocimientoUtc,
                evidencias,
                huella),
            ct);
    }

    /// <summary>
    /// Clasifica el incidente bajo excepción de riesgo improbable (LOPDP Art. 43) exigiendo
    /// justificación documentada (<c>CA-3</c>, <c>CA-4</c>, <c>CA-5</c>).
    /// </summary>
    public Task<RespuestaAplicacion<IncidenteSeguridadDto>> MarcarRiesgoImprobable(
        MarcarRiesgoImprobableComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.IncidenteId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-INCIDENTE-ID",
                "El identificador del incidente de seguridad es obligatorio."));
        }

        var huella = CalcularHuellaRiesgoImprobable(comando.IncidenteId, comando.JustificacionRiesgo);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaMarcarRiesgoImprobable(
                this,
                comando.ComandoId,
                actorId,
                comando.IncidenteId,
                comando.JustificacionRiesgo,
                huella),
            ct);
    }

    /// <summary>
    /// Documenta de forma separada la notificación manual a <c>AUTORIDAD</c> (SPDP), <c>SEPS</c>,
    /// <c>CSIRT</c>, <c>TITULARES</c> o la constancia de aviso desde el <c>ENCARGADO</c> (<c>CA-1</c>, <c>CA-4</c>, <c>CA-5</c>).
    /// </summary>
    public Task<RespuestaAplicacion<IncidenteSeguridadDto>> NotificarIncidente(
        NotificarIncidenteSeguridadComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.IncidenteId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-INCIDENTE-ID",
                "El identificador del incidente de seguridad es obligatorio."));
        }

        var destinatarioNormalizado = NormalizarDestinatario(comando.Destinatario);
        if (destinatarioNormalizado is null)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-DESTINATARIO-INVALIDO",
                "El destinatario debe ser AUTORIDAD, SEPS, CSIRT, TITULARES o ENCARGADO."));
        }

        var fechaNotificacionUtc = comando.FechaNotificacionUtc == default
            ? reloj.GetUtcNow().ToUniversalTime()
            : comando.FechaNotificacionUtc.ToUniversalTime();
        var huella = CalcularHuellaNotificacion(comando.IncidenteId, destinatarioNormalizado, fechaNotificacionUtc);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaNotificarIncidente(
                this,
                comando.ComandoId,
                actorId,
                comando.IncidenteId,
                destinatarioNormalizado,
                fechaNotificacionUtc,
                huella),
            ct);
    }

    /// <summary>Registra el cierre del incidente con sus medidas correctivas definitivas (<c>CU-D13.8</c>).</summary>
    public Task<RespuestaAplicacion<IncidenteSeguridadDto>> CerrarIncidente(
        CerrarIncidenteSeguridadComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.IncidenteId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-INCIDENTE-ID",
                "El identificador del incidente de seguridad es obligatorio."));
        }

        var evidencias = NormalizarEvidencias(comando.ArchivoEvidenciaIds);
        var huella = CalcularHuellaCierre(comando.IncidenteId, comando.MedidasCorrectivas, evidencias);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCerrarIncidente(
                this,
                comando.ComandoId,
                actorId,
                comando.IncidenteId,
                comando.MedidasCorrectivas,
                evidencias,
                huella),
            ct);
    }

    /// <summary>Consulta un incidente de seguridad por identificador con sus vencimientos normativos vigentes.</summary>
    public async Task<RespuestaAplicacion<IncidenteSeguridadDto>> ObtenerIncidente(
        Guid incidenteId,
        CancellationToken ct = default)
    {
        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(errorSesion!);
        }

        if (incidenteId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                "E-AUD-INCIDENTE-ID",
                "El identificador del incidente de seguridad es obligatorio.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarActorAsync(tx, actorId, permitirAuditorLectura: true, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                    autorizado.Error.Codigo,
                    autorizado.Error.Mensaje,
                    autorizado.Error.Tipo == TipoError.Tecnico);
            }

            var entidad = await incidentes.ObtenerPorId(tx, incidenteId, ct).ConfigureAwait(false);
            if (entidad is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                    "E-AUD-INCIDENTE-NO-ENCONTRADO",
                    "El incidente de seguridad indicado no existe.");
            }

            var dtoRes = await ConstruirDtoAsync(tx, entidad, string.Empty, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            if (dtoRes.EsFallo)
            {
                return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                    dtoRes.Error.Codigo,
                    dtoRes.Error.Mensaje,
                    dtoRes.Error.Tipo == TipoError.Tecnico);
            }

            return RespuestaAplicacion.Exito(dtoRes.Valor);
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<IncidenteSeguridadDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>Lista los incidentes de seguridad registrados con sus vencimientos calculados desde la normativa vigente.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<IncidenteSeguridadDto>>> ListarIncidentes(
        bool? soloDatosPersonales = null,
        CancellationToken ct = default)
    {
        if (!ValidarSesionActiva(out var actorId, out var errorSesion))
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<IncidenteSeguridadDto>>(errorSesion!);
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarActorAsync(tx, actorId, permitirAuditorLectura: true, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<IReadOnlyList<IncidenteSeguridadDto>>(
                    autorizado.Error.Codigo,
                    autorizado.Error.Mensaje,
                    autorizado.Error.Tipo == TipoError.Tecnico);
            }

            var lista = await incidentes.Listar(tx, soloDatosPersonales, ct).ConfigureAwait(false);
            var resultado = new List<IncidenteSeguridadDto>(lista.Count);
            foreach (var entidad in lista)
            {
                var dtoRes = await ConstruirDtoAsync(tx, entidad, string.Empty, ct).ConfigureAwait(false);
                if (dtoRes.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Fallo<IReadOnlyList<IncidenteSeguridadDto>>(
                        dtoRes.Error.Codigo,
                        dtoRes.Error.Mensaje,
                        dtoRes.Error.Tipo == TipoError.Tecnico);
                }

                resultado.Add(dtoRes.Valor);
            }

            await tx.Deshacer(ct).ConfigureAwait(false);
            return RespuestaAplicacion.Exito<IReadOnlyList<IncidenteSeguridadDto>>(resultado);
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<IReadOnlyList<IncidenteSeguridadDto>>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    private async Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> EjecutarRegistroAsync(
        ITransaccionUnidadDeTrabajo tx,
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        TipoIncidenteSeguridad tipo,
        bool afectaDatosPersonales,
        long titularesAfectados,
        string medidas,
        IReadOnlyList<Guid> evidencias,
        string huella,
        CancellationToken ct)
    {
        var validacionEvidencias = await ValidarEvidenciasAsync(tx, evidencias, ct).ConfigureAwait(false);
        if (validacionEvidencias.EsFallo)
        {
            return validacionEvidencias.Error;
        }

        var creacion = IncidenteSeguridad.Registrar(
            Guid.CreateVersion7(),
            detectadoUtc,
            fechaConocimientoUtc,
            tipo,
            afectaDatosPersonales,
            titularesAfectados,
            medidas);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var entidad = creacion.Valor;
        await incidentes.Insertar(tx, entidad, evidencias, ct).ConfigureAwait(false);

        var dtoRes = await ConstruirDtoAsync(tx, entidad, huella, ct).ConfigureAwait(false);
        if (dtoRes.EsFallo)
        {
            return dtoRes.Error;
        }

        return new SalidaComando<IncidenteSeguridadDto>(entidad.IncidenteId.ToString("D"), dtoRes.Valor);
    }

    private async Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> EjecutarContencionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid incidenteId,
        string medidas,
        DateTimeOffset? fechaConocimientoUtc,
        IReadOnlyList<Guid> evidencias,
        string huella,
        CancellationToken ct)
    {
        var entidad = await incidentes.ObtenerPorId(tx, incidenteId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional("E-AUD-INCIDENTE-NO-ENCONTRADO", "El incidente de seguridad indicado no existe.");
        }

        var validacionEvidencias = await ValidarEvidenciasAsync(tx, evidencias, ct).ConfigureAwait(false);
        if (validacionEvidencias.EsFallo)
        {
            return validacionEvidencias.Error;
        }

        var res = entidad.RegistrarContencion(medidas, fechaConocimientoUtc);
        if (res.EsFallo)
        {
            return res.Error;
        }

        await incidentes.ActualizarGestion(tx, entidad, evidencias, ct).ConfigureAwait(false);

        var dtoRes = await ConstruirDtoAsync(tx, entidad, huella, ct).ConfigureAwait(false);
        if (dtoRes.EsFallo)
        {
            return dtoRes.Error;
        }

        return new SalidaComando<IncidenteSeguridadDto>(entidad.IncidenteId.ToString("D"), dtoRes.Valor);
    }

    private async Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> EjecutarRiesgoImprobableAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid incidenteId,
        string justificacionRiesgo,
        string huella,
        CancellationToken ct)
    {
        var entidad = await incidentes.ObtenerPorId(tx, incidenteId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional("E-AUD-INCIDENTE-NO-ENCONTRADO", "El incidente de seguridad indicado no existe.");
        }

        var res = entidad.MarcarRiesgoImprobable(justificacionRiesgo);
        if (res.EsFallo)
        {
            return res.Error;
        }

        await incidentes.ActualizarGestion(tx, entidad, nuevosArchivoEvidenciaIds: null, ct).ConfigureAwait(false);

        var dtoRes = await ConstruirDtoAsync(tx, entidad, huella, ct).ConfigureAwait(false);
        if (dtoRes.EsFallo)
        {
            return dtoRes.Error;
        }

        return new SalidaComando<IncidenteSeguridadDto>(entidad.IncidenteId.ToString("D"), dtoRes.Valor);
    }

    private async Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> EjecutarNotificacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid incidenteId,
        string destinatario,
        DateTimeOffset fechaNotificacionUtc,
        string huella,
        CancellationToken ct)
    {
        var entidad = await incidentes.ObtenerPorId(tx, incidenteId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional("E-AUD-INCIDENTE-NO-ENCONTRADO", "El incidente de seguridad indicado no existe.");
        }

        var res = destinatario switch
        {
            "AUTORIDAD" => entidad.NotificarAutoridad(fechaNotificacionUtc),
            "SEPS" => entidad.NotificarSeps(fechaNotificacionUtc),
            "CSIRT" => entidad.NotificarCsirt(fechaNotificacionUtc),
            "TITULARES" => entidad.NotificarTitulares(fechaNotificacionUtc),
            "ENCARGADO" => entidad.RegistrarNotificacionEncargado(fechaNotificacionUtc),
            _ => Error.Funcional("E-AUD-DESTINATARIO-INVALIDO", "Destinatario de notificación no soportado."),
        };

        if (res.EsFallo)
        {
            return res.Error;
        }

        await incidentes.ActualizarGestion(tx, entidad, nuevosArchivoEvidenciaIds: null, ct).ConfigureAwait(false);

        var dtoRes = await ConstruirDtoAsync(tx, entidad, huella, ct).ConfigureAwait(false);
        if (dtoRes.EsFallo)
        {
            return dtoRes.Error;
        }

        return new SalidaComando<IncidenteSeguridadDto>(entidad.IncidenteId.ToString("D"), dtoRes.Valor);
    }

    private async Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> EjecutarCierreAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid incidenteId,
        string medidasCorrectivas,
        IReadOnlyList<Guid> evidencias,
        string huella,
        CancellationToken ct)
    {
        var entidad = await incidentes.ObtenerPorId(tx, incidenteId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional("E-AUD-INCIDENTE-NO-ENCONTRADO", "El incidente de seguridad indicado no existe.");
        }

        var validacionEvidencias = await ValidarEvidenciasAsync(tx, evidencias, ct).ConfigureAwait(false);
        if (validacionEvidencias.EsFallo)
        {
            return validacionEvidencias.Error;
        }

        var res = entidad.CerrarConMedidasCorrectivas(medidasCorrectivas);
        if (res.EsFallo)
        {
            return res.Error;
        }

        await incidentes.ActualizarGestion(tx, entidad, evidencias, ct).ConfigureAwait(false);

        var dtoRes = await ConstruirDtoAsync(tx, entidad, huella, ct).ConfigureAwait(false);
        if (dtoRes.EsFallo)
        {
            return dtoRes.Error;
        }

        return new SalidaComando<IncidenteSeguridadDto>(entidad.IncidenteId.ToString("D"), dtoRes.Valor);
    }

    private async Task<Resultado> ValidarEvidenciasAsync(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<Guid> evidencias,
        CancellationToken ct)
    {
        foreach (var archivoId in evidencias)
        {
            if (archivoId == Guid.Empty)
            {
                return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del archivo de evidencia no puede estar vacío.");
            }

            if (!await incidentes.ArchivoDigitalExiste(tx, archivoId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CMP-ARCHIVO-NO-ENCONTRADO",
                    $"El archivo digital de evidencia '{archivoId:D}' no existe.");
            }
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<IncidenteSeguridadDto>> ConstruirDtoAsync(
        ITransaccionUnidadDeTrabajo tx,
        IncidenteSeguridad entidad,
        string huella,
        CancellationToken ct)
    {
        DateOnly? limiteAutoridades = null;
        DateOnly? limiteTitulares = null;
        DateOnly? limiteEncargado = null;
        long? valorAutoridades = null;
        long? valorTitulares = null;
        long? valorEncargado = null;

        if (entidad.FechaConocimientoUtc.HasValue)
        {
            var fechaBase = DateOnly.FromDateTime(entidad.FechaConocimientoUtc.Value.UtcDateTime);
            var paramAutoridades = await parametrosVigentes.ObtenerVigente(
                IncidenteSeguridad.CodigoParametroPlazoAutoridades, fechaBase, ct).ConfigureAwait(false);
            if (paramAutoridades is null)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    $"No existe un parámetro normativo vigente '{IncidenteSeguridad.CodigoParametroPlazoAutoridades}' para la fecha {fechaBase:yyyy-MM-dd}.");
            }

            var paramTitulares = await parametrosVigentes.ObtenerVigente(
                IncidenteSeguridad.CodigoParametroPlazoTitulares, fechaBase, ct).ConfigureAwait(false);
            if (paramTitulares is null)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    $"No existe un parámetro normativo vigente '{IncidenteSeguridad.CodigoParametroPlazoTitulares}' para la fecha {fechaBase:yyyy-MM-dd}.");
            }

            var paramEncargado = await parametrosVigentes.ObtenerVigente(
                IncidenteSeguridad.CodigoParametroPlazoEncargado, fechaBase, ct).ConfigureAwait(false);
            if (paramEncargado is null)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    $"No existe un parámetro normativo vigente '{IncidenteSeguridad.CodigoParametroPlazoEncargado}' para la fecha {fechaBase:yyyy-MM-dd}.");
            }

            IReadOnlyList<DateOnly>? feriadosVigentes = null;
            if (UsaDiasTermino(paramAutoridades) || UsaDiasTermino(paramTitulares) || UsaDiasTermino(paramEncargado))
            {
                var maxDias = Math.Max(paramAutoridades.Valor, Math.Max(paramTitulares.Valor, paramEncargado.Valor));
                var limiteBusqueda = fechaBase.AddDays(Math.Min(3650, (int)maxDias * 3 + 30));
                feriadosVigentes = await incidentes.ListarFeriadosVigentes(tx, fechaBase, limiteBusqueda, ct).ConfigureAwait(false);
            }

            var resAutoridades = IncidenteSeguridad.CalcularFechaLimite(fechaBase, paramAutoridades.Valor, paramAutoridades.Unidad, feriadosVigentes);
            if (resAutoridades.EsFallo)
            {
                return resAutoridades.Error;
            }

            var resTitulares = IncidenteSeguridad.CalcularFechaLimite(fechaBase, paramTitulares.Valor, paramTitulares.Unidad, feriadosVigentes);
            if (resTitulares.EsFallo)
            {
                return resTitulares.Error;
            }

            var resEncargado = IncidenteSeguridad.CalcularFechaLimite(fechaBase, paramEncargado.Valor, paramEncargado.Unidad, feriadosVigentes);
            if (resEncargado.EsFallo)
            {
                return resEncargado.Error;
            }

            limiteAutoridades = resAutoridades.Valor;
            limiteTitulares = resTitulares.Valor;
            limiteEncargado = resEncargado.Valor;
            valorAutoridades = paramAutoridades.Valor;
            valorTitulares = paramTitulares.Valor;
            valorEncargado = paramEncargado.Valor;
        }

        var evidencias = await incidentes.ListarEvidenciasArchivoId(tx, entidad.IncidenteId, ct).ConfigureAwait(false);

        return new IncidenteSeguridadDto(
            entidad.IncidenteId,
            entidad.DetectadoUtc,
            entidad.FechaConocimientoUtc,
            entidad.TipoComoTexto(),
            entidad.AfectaDatosPersonales,
            entidad.TitularesAfectados,
            entidad.NotificadoAutoridadUtc,
            entidad.NotificadoSepsUtc,
            entidad.NotificadoCsirtUtc,
            entidad.NotificadoTitularesUtc,
            entidad.NotificadoDesdeEncargadoUtc,
            entidad.RiesgoImprobable,
            entidad.JustificacionRiesgo,
            entidad.Medidas,
            limiteAutoridades,
            limiteTitulares,
            limiteEncargado,
            valorAutoridades,
            valorTitulares,
            valorEncargado,
            EvaluarEnPlazo(entidad.NotificadoAutoridadUtc, limiteAutoridades),
            EvaluarEnPlazo(entidad.NotificadoSepsUtc, limiteAutoridades),
            EvaluarEnPlazo(entidad.NotificadoCsirtUtc, limiteAutoridades),
            EvaluarEnPlazo(entidad.NotificadoTitularesUtc, limiteTitulares),
            EvaluarEnPlazo(entidad.NotificadoDesdeEncargadoUtc, limiteEncargado),
            evidencias,
            huella);
    }

    private static bool UsaDiasTermino(ParametroVigente parametro) =>
        string.Equals(parametro.Unidad, "DIAS_TERMINO", StringComparison.OrdinalIgnoreCase);

    private static bool? EvaluarEnPlazo(DateTimeOffset? notificadoUtc, DateOnly? fechaLimite) =>
        notificadoUtc.HasValue && fechaLimite.HasValue
            ? DateOnly.FromDateTime(notificadoUtc.Value.UtcDateTime) <= fechaLimite.Value
            : null;

    private static IReadOnlyList<Guid> NormalizarEvidencias(IReadOnlyList<Guid>? archivoEvidenciaIds) =>
        archivoEvidenciaIds is { Count: > 0 }
            ? [.. archivoEvidenciaIds.Distinct()]
            : [];

    private static string? NormalizarDestinatario(string? destinatario)
    {
        var limpio = destinatario?.Trim().ToUpperInvariant() ?? string.Empty;
        return limpio is "AUTORIDAD" or "SEPS" or "CSIRT" or "TITULARES" or "ENCARGADO"
            ? limpio
            : null;
    }

    private bool ValidarSesionActiva(out Guid actorId, out ErrorAplicacion? error)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuario || usuario == Guid.Empty ||
            sesion.SesionId is not { } sesionActual || sesionActual == Guid.Empty)
        {
            actorId = Guid.Empty;
            error = ErrorAplicacion.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada para gestionar incidentes de seguridad.");
            return false;
        }

        actorId = usuario;
        error = null;
        return true;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        bool permitirAuditorLectura,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var esAdministrador = rolesYPermisos.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal);
        var esAuditor = rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal);
        var tienePermiso = rolesYPermisos.Permisos.Contains(PermisoGestionarIncidenteDeSeguridad, StringComparer.Ordinal);

        if (!tienePermiso)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "El usuario no posee el permiso d13.gestionar_incidente_de_seguridad.");
        }

        if (permitirAuditorLectura && (esAdministrador || esAuditor))
        {
            return Resultado.Exito();
        }

        if (!esAdministrador || esAuditor)
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador del sistema autorizado con el permiso d13.gestionar_incidente_de_seguridad puede ejecutar operaciones sobre incidentes.");
        }

        return Resultado.Exito();
    }

    private static string CalcularHuellaRegistro(
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        string tipo,
        bool afectaDatosPersonales,
        long titularesAfectados,
        string? medidas,
        IReadOnlyList<Guid> evidencias)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TipoOperacion = "REGISTRO",
            DetectadoUtc = detectadoUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            FechaConocimientoUtc = fechaConocimientoUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            Tipo = tipo,
            AfectaDatosPersonales = afectaDatosPersonales,
            TitularesAfectados = titularesAfectados,
            Medidas = (medidas ?? string.Empty).Trim(),
            Evidencias = evidencias.Select(static id => id.ToString("D")).ToArray(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaContencion(
        Guid incidenteId,
        string? medidas,
        DateTimeOffset? fechaConocimientoUtc,
        IReadOnlyList<Guid> evidencias)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TipoOperacion = "CONTENCION",
            IncidenteId = incidenteId.ToString("D"),
            Medidas = (medidas ?? string.Empty).Trim(),
            FechaConocimientoUtc = fechaConocimientoUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            Evidencias = evidencias.Select(static id => id.ToString("D")).ToArray(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaRiesgoImprobable(Guid incidenteId, string? justificacionRiesgo)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TipoOperacion = "RIESGO_IMPROBABLE",
            IncidenteId = incidenteId.ToString("D"),
            JustificacionRiesgo = (justificacionRiesgo ?? string.Empty).Trim(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaNotificacion(
        Guid incidenteId,
        string destinatario,
        DateTimeOffset fechaNotificacionUtc)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TipoOperacion = "NOTIFICACION",
            IncidenteId = incidenteId.ToString("D"),
            Destinatario = destinatario,
            FechaNotificacionUtc = fechaNotificacionUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaCierre(
        Guid incidenteId,
        string? medidasCorrectivas,
        IReadOnlyList<Guid> evidencias)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TipoOperacion = "CIERRE",
            IncidenteId = incidenteId.ToString("D"),
            MedidasCorrectivas = (medidasCorrectivas ?? string.Empty).Trim(),
            Evidencias = evidencias.Select(static id => id.ToString("D")).ToArray(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static Resultado<IncidenteSeguridadDto> ValidarHuellaIdempotencia(ComandoProcesado existente, string huella)
    {
        var guardado = existente.Como<IncidenteSeguridadDto>();
        return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
            ? guardado
            : Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros distintos.");
    }

    private sealed class EstrategiaRegistrarIncidente(
        ServicioGestionarIncidenteDeSeguridad servicio,
        Guid comandoId,
        Guid actorId,
        DateTimeOffset detectadoUtc,
        DateTimeOffset? fechaConocimientoUtc,
        TipoIncidenteSeguridad tipo,
        bool afectaDatosPersonales,
        long titularesAfectados,
        string medidas,
        IReadOnlyList<Guid> evidencias,
        string huella) : IEstrategiaComandoIdempotente<IncidenteSeguridadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionRegistrar;
        public string EntidadTabla => TablaIncidentes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditorLectura: false, ct);

        public Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistroAsync(
                transaccion,
                detectadoUtc,
                fechaConocimientoUtc,
                tipo,
                afectaDatosPersonales,
                titularesAfectados,
                medidas,
                evidencias,
                huella,
                ct);

        public Resultado<IncidenteSeguridadDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia(existente, huella);
    }

    private sealed class EstrategiaRegistrarContencion(
        ServicioGestionarIncidenteDeSeguridad servicio,
        Guid comandoId,
        Guid actorId,
        Guid incidenteId,
        string medidas,
        DateTimeOffset? fechaConocimientoUtc,
        IReadOnlyList<Guid> evidencias,
        string huella) : IEstrategiaComandoIdempotente<IncidenteSeguridadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionContencion;
        public string EntidadTabla => TablaIncidentes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditorLectura: false, ct);

        public Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarContencionAsync(
                transaccion,
                incidenteId,
                medidas,
                fechaConocimientoUtc,
                evidencias,
                huella,
                ct);

        public Resultado<IncidenteSeguridadDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia(existente, huella);
    }

    private sealed class EstrategiaMarcarRiesgoImprobable(
        ServicioGestionarIncidenteDeSeguridad servicio,
        Guid comandoId,
        Guid actorId,
        Guid incidenteId,
        string justificacionRiesgo,
        string huella) : IEstrategiaComandoIdempotente<IncidenteSeguridadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionRiesgoImprobable;
        public string EntidadTabla => TablaIncidentes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditorLectura: false, ct);

        public Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRiesgoImprobableAsync(
                transaccion,
                incidenteId,
                justificacionRiesgo,
                huella,
                ct);

        public Resultado<IncidenteSeguridadDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia(existente, huella);
    }

    private sealed class EstrategiaNotificarIncidente(
        ServicioGestionarIncidenteDeSeguridad servicio,
        Guid comandoId,
        Guid actorId,
        Guid incidenteId,
        string destinatario,
        DateTimeOffset fechaNotificacionUtc,
        string huella) : IEstrategiaComandoIdempotente<IncidenteSeguridadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionNotificar;
        public string EntidadTabla => TablaIncidentes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditorLectura: false, ct);

        public Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarNotificacionAsync(
                transaccion,
                incidenteId,
                destinatario,
                fechaNotificacionUtc,
                huella,
                ct);

        public Resultado<IncidenteSeguridadDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia(existente, huella);
    }

    private sealed class EstrategiaCerrarIncidente(
        ServicioGestionarIncidenteDeSeguridad servicio,
        Guid comandoId,
        Guid actorId,
        Guid incidenteId,
        string medidasCorrectivas,
        IReadOnlyList<Guid> evidencias,
        string huella) : IEstrategiaComandoIdempotente<IncidenteSeguridadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionCerrar;
        public string EntidadTabla => TablaIncidentes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, permitirAuditorLectura: false, ct);

        public Task<Resultado<SalidaComando<IncidenteSeguridadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCierreAsync(
                transaccion,
                incidenteId,
                medidasCorrectivas,
                evidencias,
                huella,
                ct);

        public Resultado<IncidenteSeguridadDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia(existente, huella);
    }
}
