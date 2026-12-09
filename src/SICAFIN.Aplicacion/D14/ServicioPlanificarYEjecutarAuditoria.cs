using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.D14;

/// <summary>Comando idempotente para registrar un auditor nuevo o actualizar su calificación SEPS (<c>SCRUM-119 CA-2</c>).</summary>
public sealed record RegistrarOActualizarAuditorComando(
    Guid ComandoId,
    Guid PersonaId,
    string Tipo,
    string RegistroCalificacionSeps,
    Guid? AuditorId = null);

/// <summary>Resultado confirmado del registro o actualización de un auditor (<c>SCRUM-119 CA-2</c>).</summary>
public sealed record AuditorRegistradoDto(
    Guid AuditorId,
    Guid PersonaId,
    string Tipo,
    string RegistroCalificacionSeps,
    bool FueActualizado,
    string Huella);

/// <summary>Comando idempotente para planificar y abrir una auditoría de período (<c>SCRUM-119 CA-1/CA-2/CA-3</c>).</summary>
public sealed record AbrirAuditoriaComando(
    Guid ComandoId,
    Guid? AuditorId,
    Guid? PersonaAuditorId,
    string? TipoAuditor,
    string? RegistroCalificacionSeps,
    string TipoAuditoria,
    DateOnly PeriodoDesde,
    DateOnly? PeriodoHasta = null,
    Guid? PlanControlId = null,
    int? PlanAnio = null,
    string? PlanActividades = null,
    Guid? ResolucionId = null,
    bool EsVerificacionIndependientePla = false,
    int? VerificacionPlaAnio = null,
    string? VerificacionPlaConclusion = null);

/// <summary>Resultado confirmado de abrir una auditoría y su plan/verificación PLA opcional (<c>SCRUM-119</c>).</summary>
public sealed record AuditoriaAbiertaDto(
    Guid AuditoriaId,
    Guid AuditorId,
    Guid? PlanControlId,
    Guid? ResolucionId,
    string TipoAuditoria,
    DateOnly PeriodoDesde,
    DateOnly? PeriodoHasta,
    Guid? VerificacionPlaId,
    int? VerificacionPlaAnio,
    string? VerificacionPlaConclusion,
    string Huella);

/// <summary>Comando idempotente para registrar un hallazgo con su criterio normativo y evidencia (<c>SCRUM-119 CA-1</c>).</summary>
public sealed record RegistrarHallazgoComando(
    Guid ComandoId,
    Guid AuditoriaId,
    string Titulo,
    string Condicion,
    string Criterio,
    Guid ArticuloId,
    string Riesgo,
    string Recomendacion,
    Guid? EvidenciaArchivoId = null);

/// <summary>Resultado confirmado del registro de un hallazgo y su evidencia (<c>SCRUM-119 CA-1</c>).</summary>
public sealed record HallazgoRegistradoDto(
    Guid HallazgoId,
    Guid AuditoriaId,
    string Titulo,
    string Condicion,
    string Criterio,
    Guid ArticuloId,
    string Riesgo,
    string Recomendacion,
    Guid EvidenciaId,
    Guid? EvidenciaArchivoId,
    string Huella);

/// <summary>Comando idempotente para emitir el informe final y opinión de una auditoría (<c>SCRUM-119</c>).</summary>
public sealed record EmitirInformeAuditoriaComando(
    Guid ComandoId,
    Guid AuditoriaId,
    DateOnly PeriodoHasta,
    string Opinion,
    Guid? ArchivoInformeId = null);

/// <summary>Resultado confirmado de la emisión del informe de auditoría (<c>SCRUM-119</c>).</summary>
public sealed record InformeAuditoriaEmitidoDto(
    Guid AuditoriaId,
    DateOnly PeriodoDesde,
    DateOnly PeriodoHasta,
    string Opinion,
    Guid? ArchivoInformeId,
    string Huella);

/// <summary>Resumen de solo lectura de un hallazgo con sus evidencias (<c>SCRUM-119</c>).</summary>
public sealed record HallazgoDetalleDto(
    Guid HallazgoId,
    string Titulo,
    string Condicion,
    string Criterio,
    Guid ArticuloId,
    string Riesgo,
    string Recomendacion,
    IReadOnlyList<EvidenciaDetalleDto> Evidencias);

/// <summary>Resumen de solo lectura de una evidencia documental (<c>SCRUM-119</c>).</summary>
public sealed record EvidenciaDetalleDto(
    Guid EvidenciaId,
    Guid? ArchivoId);

/// <summary>Proyección completa de solo lectura de una auditoría con plan, hallazgos y verificación PLA.</summary>
public sealed record AuditoriaDetalleDto(
    Guid AuditoriaId,
    Guid AuditorId,
    Guid? PlanControlId,
    int? PlanAnio,
    string? PlanActividades,
    Guid? ResolucionId,
    string TipoAuditoria,
    DateOnly PeriodoDesde,
    DateOnly? PeriodoHasta,
    string? Opinion,
    Guid? ArchivoInformeId,
    Guid? VerificacionPlaId,
    int? VerificacionPlaAnio,
    string? VerificacionPlaConclusion,
    IReadOnlyList<HallazgoDetalleDto> Hallazgos);

/// <summary>
/// Caso de uso <c>CU-D14.1 Planificar y ejecutar auditoría</c> (<c>SD-D14.1</c>, <c>SCRUM-119</c>):
/// registra o actualiza auditores calificados, crea planes de trabajo, abre auditorías (incluyendo
/// verificación independiente PLA), registra hallazgos con evidencias y emite el informe final,
/// preservando la independencia estricta del auditor (<c>DEC-89</c>, <c>DEC-103</c>, <c>SEPS-2025-0148</c>).
/// </summary>
public sealed class ServicioPlanificarYEjecutarAuditoria(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAuditoriaInternaRepositorio repositorio,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolAuditor = Auditor.RolAuditor;
    public const string PermisoPlanificarYEjecutarAuditoria = "d14.planificar_y_ejecutar_auditoria";

    public const string OperacionRegistrarAuditor = "D14.RegistrarOActualizarAuditor";
    public const string OperacionAbrirAuditoria = "D14.AbrirAuditoria";
    public const string OperacionRegistrarHallazgo = "D14.RegistrarHallazgo";
    public const string OperacionEmitirInforme = "D14.EmitirInformeAuditoria";

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorPersonaNoEncontrada = "E-AUD-PERSONA-NO-ENCONTRADA";
    public const string CodigoErrorAuditorNoEncontrado = "E-AUD-AUDITOR-NO-ENCONTRADO";
    public const string CodigoErrorPlanNoEncontrado = "E-AUD-PLAN-NO-ENCONTRADO";
    public const string CodigoErrorAuditoriaNoEncontrada = "E-AUD-AUDITORIA-NO-ENCONTRADA";
    public const string CodigoErrorArticuloNoEncontrado = "E-AUD-ARTICULO-NO-ENCONTRADO";
    public const string CodigoErrorArchivoNoEncontrado = "E-AUD-ARCHIVO-NO-ENCONTRADO";

    private const string TablaAuditor = "aud_auditor";
    private const string TablaAuditoria = "aud_auditoria";
    private const string TablaHallazgo = "aud_hallazgo";

    /// <summary>Registra un auditor nuevo o actualiza su calificación SEPS (flujo 1a, <c>CA-2</c>).</summary>
    public Task<Resultado<AuditorRegistradoDto>> RegistrarOActualizarAuditor(
        RegistrarOActualizarAuditorComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarAuditor(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<AuditorRegistradoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<AuditorRegistradoDto>> RegistrarOActualizarAuditorParaServicio(
        RegistrarOActualizarAuditorComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarAuditor(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<AuditorRegistradoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Planifica el trabajo de control y abre la auditoría del período (<c>CA-1</c>, <c>CA-2</c>, <c>CA-3</c>).</summary>
    public Task<Resultado<AuditoriaAbiertaDto>> AbrirAuditoria(
        AbrirAuditoriaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaAbrirAuditoria(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<AuditoriaAbiertaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<AuditoriaAbiertaDto>> AbrirAuditoriaParaServicio(
        AbrirAuditoriaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaAbrirAuditoria(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<AuditoriaAbiertaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra un hallazgo con su criterio normativo y evidencia asociada (<c>CA-1</c>).</summary>
    public Task<Resultado<HallazgoRegistradoDto>> RegistrarHallazgo(
        RegistrarHallazgoComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarHallazgo(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<HallazgoRegistradoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<HallazgoRegistradoDto>> RegistrarHallazgoParaServicio(
        RegistrarHallazgoComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarHallazgo(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<HallazgoRegistradoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Emite el informe final de la auditoría con su opinión y archivo digital de respaldo.</summary>
    public Task<Resultado<InformeAuditoriaEmitidoDto>> EmitirInformeAuditoria(
        EmitirInformeAuditoriaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaEmitirInforme(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<InformeAuditoriaEmitidoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<InformeAuditoriaEmitidoDto>> EmitirInformeAuditoriaParaServicio(
        EmitirInformeAuditoriaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaEmitirInforme(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<InformeAuditoriaEmitidoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Consulta de solo lectura de una auditoría con su plan, hallazgos, evidencias y verificación PLA.</summary>
    public async Task<Resultado<AuditoriaDetalleDto>> ConsultarAuditoria(
        Guid auditoriaId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (auditoriaId == Guid.Empty)
        {
            return Error.Funcional(Auditoria.CodigoErrorDatos, "El identificador de la auditoría es obligatorio.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarAuditor(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var auditoria = await _repositorio.ObtenerAuditoriaPorId(tx, auditoriaId, ct).ConfigureAwait(false);
            if (auditoria is null)
            {
                return Error.Funcional(
                    CodigoErrorAuditoriaNoEncontrada,
                    "No se encontró la auditoría solicitada.");
            }

            PlanTrabajoControl? plan = null;
            if (auditoria.PlanControlId.HasValue)
            {
                plan = await _repositorio.ObtenerPlanTrabajoPorId(tx, auditoria.PlanControlId.Value, ct)
                    .ConfigureAwait(false);
            }

            var hallazgos = await _repositorio.ListarHallazgosPorAuditoria(tx, auditoriaId, ct).ConfigureAwait(false);
            var evidencias = await _repositorio.ListarEvidenciasPorAuditoria(tx, auditoriaId, ct).ConfigureAwait(false);
            var verificacionPla = await _repositorio.ObtenerVerificacionPlaPorAuditoria(tx, auditoriaId, ct)
                .ConfigureAwait(false);

            var evidenciasPorHallazgo = evidencias
                .GroupBy(e => e.HallazgoId)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<EvidenciaDetalleDto>)g
                        .Select(e => new EvidenciaDetalleDto(e.EvidenciaId, e.ArchivoId))
                        .ToArray());

            var hallazgosDto = hallazgos
                .Select(h => new HallazgoDetalleDto(
                    h.HallazgoId,
                    h.Titulo,
                    h.Condicion,
                    h.Criterio,
                    h.ArticuloId,
                    h.Riesgo,
                    h.Recomendacion,
                    evidenciasPorHallazgo.TryGetValue(h.HallazgoId, out var lista) ? lista : []))
                .ToArray();

            return new AuditoriaDetalleDto(
                auditoria.AuditoriaId,
                auditoria.AuditorId,
                auditoria.PlanControlId,
                plan?.Anio,
                plan?.Actividades,
                auditoria.ResolucionId,
                auditoria.Tipo,
                auditoria.PeriodoDesde,
                auditoria.PeriodoHasta,
                auditoria.Opinion,
                auditoria.ArchivoInformeId,
                verificacionPla?.VerificacionPlaId,
                verificacionPla?.Anio,
                verificacionPla?.Conclusion,
                hallazgosDto);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<AuditoriaDetalleDto>> ConsultarAuditoriaParaServicio(
        Guid auditoriaId,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarAuditoria(auditoriaId, ct).ConfigureAwait(false));

    private Resultado<EstrategiaRegistrarAuditor> PrepararEstrategiaRegistrarAuditor(
        RegistrarOActualizarAuditorComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional(Auditor.CodigoErrorDatos, "La persona del auditor es obligatoria.");
        }

        var huella = CalcularHuella(new
        {
            comando.AuditorId,
            comando.PersonaId,
            Tipo = comando.Tipo?.Trim().ToUpperInvariant(),
            Registro = comando.RegistroCalificacionSeps?.Trim(),
        });

        return new EstrategiaRegistrarAuditor(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaAbrirAuditoria> PrepararEstrategiaAbrirAuditoria(AbrirAuditoriaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (!comando.AuditorId.HasValue && !comando.PersonaAuditorId.HasValue)
        {
            return Error.Funcional(
                Auditor.CodigoErrorDatos,
                "Debe indicar un auditor existente o los datos de la persona auditora.");
        }

        var huella = CalcularHuella(new
        {
            comando.AuditorId,
            comando.PersonaAuditorId,
            TipoAuditor = comando.TipoAuditor?.Trim().ToUpperInvariant(),
            Registro = comando.RegistroCalificacionSeps?.Trim(),
            TipoAuditoria = comando.TipoAuditoria?.Trim().ToUpperInvariant(),
            comando.PeriodoDesde,
            comando.PeriodoHasta,
            comando.PlanControlId,
            comando.PlanAnio,
            PlanActividades = comando.PlanActividades?.Trim(),
            comando.ResolucionId,
            comando.EsVerificacionIndependientePla,
            comando.VerificacionPlaAnio,
            VerificacionPlaConclusion = comando.VerificacionPlaConclusion?.Trim(),
        });

        return new EstrategiaAbrirAuditoria(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaRegistrarHallazgo> PrepararEstrategiaRegistrarHallazgo(
        RegistrarHallazgoComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.AuditoriaId == Guid.Empty)
        {
            return Error.Funcional(Auditoria.CodigoErrorDatos, "La auditoría del hallazgo es obligatoria.");
        }

        var huella = CalcularHuella(new
        {
            comando.AuditoriaId,
            Titulo = comando.Titulo?.Trim(),
            Condicion = comando.Condicion?.Trim(),
            Criterio = comando.Criterio?.Trim(),
            comando.ArticuloId,
            Riesgo = comando.Riesgo?.Trim().ToUpperInvariant(),
            Recomendacion = comando.Recomendacion?.Trim(),
            comando.EvidenciaArchivoId,
        });

        return new EstrategiaRegistrarHallazgo(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaEmitirInforme> PrepararEstrategiaEmitirInforme(
        EmitirInformeAuditoriaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.AuditoriaId == Guid.Empty)
        {
            return Error.Funcional(Auditoria.CodigoErrorDatos, "El identificador de la auditoría es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.AuditoriaId,
            comando.PeriodoHasta,
            Opinion = comando.Opinion?.Trim().ToUpperInvariant(),
            comando.ArchivoInformeId,
        });

        return new EstrategiaEmitirInforme(this, comando, actor.Valor, huella);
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

    private async Task<Resultado> AutorizarAuditor(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Auditor para planificar y ejecutar auditorías.");
        }

        return Auditor.ValidarIndependencia(rolesYPermisos.Roles);
    }

    private async Task<Resultado<Auditor>> ResolverORegistrarAuditorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? auditorId,
        Guid? personaId,
        string? tipoAuditor,
        string? registroCalificacionSeps,
        CancellationToken ct)
    {
        if (auditorId.HasValue)
        {
            var existentePorId = await _repositorio.ObtenerAuditorPorId(tx, auditorId.Value, ct).ConfigureAwait(false);
            if (existentePorId is null)
            {
                return Error.Funcional(CodigoErrorAuditorNoEncontrado, "No se encontró el auditor especificado.");
            }

            if (await _repositorio.PersonaTieneRolOperativoIncompatible(tx, existentePorId.PersonaId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    Auditor.CodigoErrorIndependencia,
                    "La persona del auditor posee un rol operativo incompatible con la función de auditoría.");
            }

            if (!string.IsNullOrWhiteSpace(registroCalificacionSeps)
                && !string.Equals(existentePorId.RegistroCalificacionSeps, registroCalificacionSeps.Trim(), StringComparison.Ordinal))
            {
                var actualizado = existentePorId.ActualizarCalificacion(registroCalificacionSeps, tipoAuditor);
                if (actualizado.EsFallo)
                {
                    return actualizado.Error;
                }

                await _repositorio.ActualizarAuditor(tx, actualizado.Valor, ct).ConfigureAwait(false);
                return actualizado.Valor;
            }

            return existentePorId;
        }

        if (!personaId.HasValue || personaId.Value == Guid.Empty)
        {
            return Error.Funcional(Auditor.CodigoErrorDatos, "Debe especificar la persona del auditor.");
        }

        if (!await _repositorio.ExistePersona(tx, personaId.Value, ct).ConfigureAwait(false))
        {
            return Error.Funcional(CodigoErrorPersonaNoEncontrada, "La persona indicada para el auditor no existe.");
        }

        if (await _repositorio.PersonaTieneRolOperativoIncompatible(tx, personaId.Value, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                Auditor.CodigoErrorIndependencia,
                "La persona del auditor posee un rol operativo incompatible con la función de auditoría.");
        }

        var existentePorPersona = await _repositorio.ObtenerAuditorPorPersona(tx, personaId.Value, ct)
            .ConfigureAwait(false);

        if (existentePorPersona is not null)
        {
            if (!string.IsNullOrWhiteSpace(registroCalificacionSeps))
            {
                var actualizado = existentePorPersona.ActualizarCalificacion(registroCalificacionSeps, tipoAuditor);
                if (actualizado.EsFallo)
                {
                    return actualizado.Error;
                }

                await _repositorio.ActualizarAuditor(tx, actualizado.Valor, ct).ConfigureAwait(false);
                return actualizado.Valor;
            }

            return existentePorPersona;
        }

        var nuevo = Auditor.Crear(
            personaId.Value,
            string.IsNullOrWhiteSpace(tipoAuditor) ? Auditor.TipoExterno : tipoAuditor,
            registroCalificacionSeps);
        if (nuevo.EsFallo)
        {
            return nuevo.Error;
        }

        await _repositorio.InsertarAuditor(tx, nuevo.Valor, ct).ConfigureAwait(false);
        return nuevo.Valor;
    }

    private static string CalcularHuella<T>(T carga)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(carga);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static Resultado<T> ValidarHuellaIdempotencia<T>(
        ComandoProcesado existente,
        string huellaEsperada,
        Func<T, string> obtenerHuella)
    {
        var dto = existente.Como<T>();
        return string.Equals(obtenerHuella(dto), huellaEsperada, StringComparison.Ordinal)
            ? dto
            : Error.Funcional(
                CodigoErrorIdempotenciaConflicto,
                "El identificador del comando ya fue procesado con parámetros distintos.");
    }

    private sealed class EstrategiaRegistrarAuditor(
        ServicioPlanificarYEjecutarAuditoria servicio,
        RegistrarOActualizarAuditorComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<AuditorRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarAuditor;

        public string EntidadTabla => TablaAuditor;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAuditor(tx, actorId, ct);

        public Resultado<AuditorRegistradoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<AuditorRegistradoDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<AuditorRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            if (!await servicio._repositorio.ExistePersona(tx, comando.PersonaId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorPersonaNoEncontrada, "La persona indicada para el auditor no existe.");
            }

            if (await servicio._repositorio.PersonaTieneRolOperativoIncompatible(tx, comando.PersonaId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    Auditor.CodigoErrorIndependencia,
                    "La persona del auditor posee un rol operativo incompatible con la función de auditoría.");
            }

            Auditor? existente = null;
            if (comando.AuditorId.HasValue)
            {
                existente = await servicio._repositorio.ObtenerAuditorPorId(tx, comando.AuditorId.Value, ct)
                    .ConfigureAwait(false);
                if (existente is null)
                {
                    return Error.Funcional(CodigoErrorAuditorNoEncontrado, "No se encontró el auditor a actualizar.");
                }
            }
            else
            {
                existente = await servicio._repositorio.ObtenerAuditorPorPersona(tx, comando.PersonaId, ct)
                    .ConfigureAwait(false);
            }

            if (existente is not null)
            {
                var actualizado = existente.ActualizarCalificacion(comando.RegistroCalificacionSeps, comando.Tipo);
                if (actualizado.EsFallo)
                {
                    return actualizado.Error;
                }

                await servicio._repositorio.ActualizarAuditor(tx, actualizado.Valor, ct).ConfigureAwait(false);

                var dtoAct = new AuditorRegistradoDto(
                    actualizado.Valor.AuditorId,
                    actualizado.Valor.PersonaId,
                    actualizado.Valor.Tipo,
                    actualizado.Valor.RegistroCalificacionSeps,
                    FueActualizado: true,
                    huella);

                return new SalidaComando<AuditorRegistradoDto>(actualizado.Valor.AuditorId.ToString("D"), dtoAct);
            }

            var creado = Auditor.Crear(comando.PersonaId, comando.Tipo, comando.RegistroCalificacionSeps);
            if (creado.EsFallo)
            {
                return creado.Error;
            }

            await servicio._repositorio.InsertarAuditor(tx, creado.Valor, ct).ConfigureAwait(false);

            var dtoNuevo = new AuditorRegistradoDto(
                creado.Valor.AuditorId,
                creado.Valor.PersonaId,
                creado.Valor.Tipo,
                creado.Valor.RegistroCalificacionSeps,
                FueActualizado: false,
                huella);

            return new SalidaComando<AuditorRegistradoDto>(creado.Valor.AuditorId.ToString("D"), dtoNuevo);
        }
    }

    private sealed class EstrategiaAbrirAuditoria(
        ServicioPlanificarYEjecutarAuditoria servicio,
        AbrirAuditoriaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<AuditoriaAbiertaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAbrirAuditoria;

        public string EntidadTabla => TablaAuditoria;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAuditor(tx, actorId, ct);

        public Resultado<AuditoriaAbiertaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<AuditoriaAbiertaDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<AuditoriaAbiertaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var auditorRes = await servicio.ResolverORegistrarAuditorAsync(
                tx,
                comando.AuditorId,
                comando.PersonaAuditorId,
                comando.TipoAuditor,
                comando.RegistroCalificacionSeps,
                ct).ConfigureAwait(false);

            if (auditorRes.EsFallo)
            {
                return auditorRes.Error;
            }

            Guid? planControlId = comando.PlanControlId;
            if (planControlId.HasValue)
            {
                var planExistente = await servicio._repositorio.ObtenerPlanTrabajoPorId(tx, planControlId.Value, ct)
                    .ConfigureAwait(false);
                if (planExistente is null)
                {
                    return Error.Funcional(CodigoErrorPlanNoEncontrado, "No se encontró el plan de trabajo indicado.");
                }
            }
            else if (comando.PlanAnio.HasValue || !string.IsNullOrWhiteSpace(comando.PlanActividades))
            {
                var planRes = PlanTrabajoControl.Crear(
                    comando.PlanAnio ?? comando.PeriodoDesde.Year,
                    comando.PlanActividades,
                    comando.ResolucionId);
                if (planRes.EsFallo)
                {
                    return planRes.Error;
                }

                await servicio._repositorio.InsertarPlanTrabajo(tx, planRes.Valor, ct).ConfigureAwait(false);
                planControlId = planRes.Valor.PlanControlId;
            }

            var auditoriaRes = Auditoria.Crear(
                auditorRes.Valor.AuditorId,
                comando.TipoAuditoria,
                comando.PeriodoDesde,
                comando.PeriodoHasta,
                planControlId,
                comando.ResolucionId);
            if (auditoriaRes.EsFallo)
            {
                return auditoriaRes.Error;
            }

            await servicio._repositorio.InsertarAuditoria(tx, auditoriaRes.Valor, ct).ConfigureAwait(false);

            VerificacionIndependientePla? verificacionPla = null;
            if (comando.EsVerificacionIndependientePla)
            {
                var verifRes = VerificacionIndependientePla.Crear(
                    auditoriaRes.Valor.AuditoriaId,
                    comando.VerificacionPlaAnio ?? comando.PeriodoDesde.Year,
                    comando.VerificacionPlaConclusion);
                if (verifRes.EsFallo)
                {
                    return verifRes.Error;
                }

                await servicio._repositorio.InsertarVerificacionPla(tx, verifRes.Valor, ct).ConfigureAwait(false);
                verificacionPla = verifRes.Valor;
            }

            var dto = new AuditoriaAbiertaDto(
                auditoriaRes.Valor.AuditoriaId,
                auditoriaRes.Valor.AuditorId,
                auditoriaRes.Valor.PlanControlId,
                auditoriaRes.Valor.ResolucionId,
                auditoriaRes.Valor.Tipo,
                auditoriaRes.Valor.PeriodoDesde,
                auditoriaRes.Valor.PeriodoHasta,
                verificacionPla?.VerificacionPlaId,
                verificacionPla?.Anio,
                verificacionPla?.Conclusion,
                huella);

            return new SalidaComando<AuditoriaAbiertaDto>(auditoriaRes.Valor.AuditoriaId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarHallazgo(
        ServicioPlanificarYEjecutarAuditoria servicio,
        RegistrarHallazgoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<HallazgoRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarHallazgo;

        public string EntidadTabla => TablaHallazgo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAuditor(tx, actorId, ct);

        public Resultado<HallazgoRegistradoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<HallazgoRegistradoDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<HallazgoRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var auditoria = await servicio._repositorio.ObtenerAuditoriaPorId(tx, comando.AuditoriaId, ct)
                .ConfigureAwait(false);
            if (auditoria is null)
            {
                return Error.Funcional(CodigoErrorAuditoriaNoEncontrada, "No se encontró la auditoría indicada.");
            }

            if (!await servicio._repositorio.ExisteArticuloNorma(tx, comando.ArticuloId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorArticuloNoEncontrado,
                    "El artículo normativo de criterio indicado no existe en el catálogo normativo.");
            }

            if (comando.EvidenciaArchivoId.HasValue
                && !await servicio._repositorio.ExisteArchivoDigital(tx, comando.EvidenciaArchivoId.Value, ct)
                    .ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorArchivoNoEncontrado,
                    "El archivo digital de evidencia indicado no existe.");
            }

            var hallazgoRes = auditoria.RegistrarHallazgo(
                comando.Titulo,
                comando.Condicion,
                comando.Criterio,
                comando.ArticuloId,
                comando.Riesgo,
                comando.Recomendacion);
            if (hallazgoRes.EsFallo)
            {
                return hallazgoRes.Error;
            }

            var evidenciaRes = EvidenciaAuditoria.Crear(hallazgoRes.Valor.HallazgoId, comando.EvidenciaArchivoId);
            if (evidenciaRes.EsFallo)
            {
                return evidenciaRes.Error;
            }

            await servicio._repositorio.InsertarHallazgo(tx, hallazgoRes.Valor, ct).ConfigureAwait(false);
            await servicio._repositorio.InsertarEvidencia(tx, evidenciaRes.Valor, ct).ConfigureAwait(false);

            var dto = new HallazgoRegistradoDto(
                hallazgoRes.Valor.HallazgoId,
                hallazgoRes.Valor.AuditoriaId,
                hallazgoRes.Valor.Titulo,
                hallazgoRes.Valor.Condicion,
                hallazgoRes.Valor.Criterio,
                hallazgoRes.Valor.ArticuloId,
                hallazgoRes.Valor.Riesgo,
                hallazgoRes.Valor.Recomendacion,
                evidenciaRes.Valor.EvidenciaId,
                evidenciaRes.Valor.ArchivoId,
                huella);

            return new SalidaComando<HallazgoRegistradoDto>(hallazgoRes.Valor.HallazgoId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaEmitirInforme(
        ServicioPlanificarYEjecutarAuditoria servicio,
        EmitirInformeAuditoriaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<InformeAuditoriaEmitidoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionEmitirInforme;

        public string EntidadTabla => TablaAuditoria;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAuditor(tx, actorId, ct);

        public Resultado<InformeAuditoriaEmitidoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<InformeAuditoriaEmitidoDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<InformeAuditoriaEmitidoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var auditoria = await servicio._repositorio.ObtenerAuditoriaPorId(tx, comando.AuditoriaId, ct)
                .ConfigureAwait(false);
            if (auditoria is null)
            {
                return Error.Funcional(CodigoErrorAuditoriaNoEncontrada, "No se encontró la auditoría indicada.");
            }

            if (comando.ArchivoInformeId.HasValue
                && !await servicio._repositorio.ExisteArchivoDigital(tx, comando.ArchivoInformeId.Value, ct)
                    .ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorArchivoNoEncontrado,
                    "El archivo digital del informe indicado no existe.");
            }

            var emitidaRes = auditoria.EmitirInforme(comando.PeriodoHasta, comando.Opinion, comando.ArchivoInformeId);
            if (emitidaRes.EsFallo)
            {
                return emitidaRes.Error;
            }

            await servicio._repositorio.ActualizarInformeAuditoria(tx, emitidaRes.Valor, ct).ConfigureAwait(false);

            var dto = new InformeAuditoriaEmitidoDto(
                emitidaRes.Valor.AuditoriaId,
                emitidaRes.Valor.PeriodoDesde,
                emitidaRes.Valor.PeriodoHasta!.Value,
                emitidaRes.Valor.Opinion!,
                emitidaRes.Valor.ArchivoInformeId,
                huella);

            return new SalidaComando<InformeAuditoriaEmitidoDto>(emitidaRes.Valor.AuditoriaId.ToString("D"), dto);
        }
    }

    private readonly IAuditoriaInternaRepositorio _repositorio = repositorio;
}
