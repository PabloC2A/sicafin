using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.D14;

/// <summary>Comando idempotente para comprometer una acción correctiva sobre un hallazgo (<c>SCRUM-120 CA-1</c>).</summary>
public sealed record ComprometerPlanAccionComando(
    Guid ComandoId,
    Guid HallazgoId,
    string Accion,
    Guid ResponsableId,
    DateOnly? FechaCompromiso = null);

/// <summary>Resultado confirmado de un plan de acción comprometido (<c>SCRUM-120 CA-1</c>).</summary>
public sealed record PlanAccionComprometidoDto(
    Guid PlanAccionId,
    Guid HallazgoId,
    string Accion,
    Guid ResponsableId,
    DateOnly? FechaCompromiso,
    string Estado,
    string Huella);

/// <summary>Comando idempotente para registrar un seguimiento y actualizar el estado del plan (<c>SCRUM-120 CA-1</c>).</summary>
public sealed record RegistrarSeguimientoPlanAccionComando(
    Guid ComandoId,
    Guid PlanAccionId,
    DateOnly Fecha,
    string Avance,
    Guid? EvidenciaArchivoId = null);

/// <summary>Resultado confirmado del seguimiento de un plan de acción (<c>SCRUM-120 CA-1</c>).</summary>
public sealed record SeguimientoPlanAccionRegistradoDto(
    Guid SeguimientoId,
    Guid PlanAccionId,
    Guid HallazgoId,
    DateOnly Fecha,
    string Avance,
    Guid? VerificadoPor,
    string EstadoPlan,
    Guid? EvidenciaId,
    Guid? EvidenciaArchivoId,
    string Huella);

/// <summary>Resumen de solo lectura de un seguimiento registrado (<c>SCRUM-120</c>).</summary>
public sealed record PlanAccionSeguimientoDto(
    Guid SeguimientoId,
    DateOnly Fecha,
    string Avance,
    Guid? VerificadoPor);

/// <summary>Proyección completa de solo lectura de un plan de acción con sus seguimientos y evidencias.</summary>
public sealed record PlanAccionDetalleDto(
    Guid PlanAccionId,
    Guid HallazgoId,
    string Accion,
    Guid ResponsableId,
    DateOnly? FechaCompromiso,
    string Estado,
    IReadOnlyList<PlanAccionSeguimientoDto> Seguimientos,
    IReadOnlyList<EvidenciaDetalleDto> Evidencias);

/// <summary>
/// Caso de uso <c>CU-D14.2 Seguir plan de acción</c> (<c>SD-D14.2</c>, <c>SCRUM-120</c>):
/// compromete acciones correctivas sobre hallazgos registrados y registra seguimientos periódicos
/// con evidencia de descargo hasta su cierre verificado por un auditor independiente (<c>DEC-103</c>).
/// </summary>
public sealed class ServicioSeguirPlanDeAccion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IPlanAccionAuditoriaRepositorio planesRepositorio,
    IAuditoriaInternaRepositorio auditoriaRepositorio,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolAuditor = Auditor.RolAuditor;
    public const string PermisoSeguirPlanDeAccion = "d14.seguir_plan_de_accion";

    public const string OperacionComprometerAccion = "D14.ComprometerPlanAccion";
    public const string OperacionSeguirPlanAccion = "D14.RegistrarSeguimientoPlanAccion";

    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorHallazgoNoEncontrado = "E-AUD-HALLAZGO-NO-ENCONTRADO";
    public const string CodigoErrorResponsableNoEncontrado = "E-AUD-RESPONSABLE-NO-ENCONTRADO";
    public const string CodigoErrorPlanAccionNoEncontrado = "E-AUD-PLAN-ACCION-NO-ENCONTRADO";
    public const string CodigoErrorArchivoNoEncontrado = "E-AUD-ARCHIVO-NO-ENCONTRADO";

    private const string TablaPlanAccion = "aud_plan_accion";
    private const string TablaSeguimiento = "aud_seguimiento";

    /// <summary>Registra el plan de acción comprometido para un hallazgo (<c>Hallazgo.comprometerAccion</c>, <c>CA-1</c>).</summary>
    public Task<Resultado<PlanAccionComprometidoDto>> ComprometerAccion(
        ComprometerPlanAccionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaComprometerAccion(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<PlanAccionComprometidoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<PlanAccionComprometidoDto>> ComprometerAccionParaServicio(
        ComprometerPlanAccionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaComprometerAccion(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<PlanAccionComprometidoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra un seguimiento de avance y actualiza el estado del plan (<c>PlanAccion.seguir</c>, <c>CA-1</c>).</summary>
    public Task<Resultado<SeguimientoPlanAccionRegistradoDto>> Seguir(
        RegistrarSeguimientoPlanAccionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaSeguir(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<SeguimientoPlanAccionRegistradoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<SeguimientoPlanAccionRegistradoDto>> SeguirParaServicio(
        RegistrarSeguimientoPlanAccionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaSeguir(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<SeguimientoPlanAccionRegistradoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Consulta de solo lectura de un plan de acción con sus seguimientos y evidencias.</summary>
    public async Task<Resultado<PlanAccionDetalleDto>> ConsultarPlanAccion(
        Guid planAccionId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (planAccionId == Guid.Empty)
        {
            return Error.Funcional(PlanAccion.CodigoErrorDatos, "El identificador del plan de acción es obligatorio.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizacion = await AutorizarAuditor(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var plan = await _planesRepositorio.ObtenerPlanAccionPorId(tx, planAccionId, ct).ConfigureAwait(false);
            if (plan is null)
            {
                return Error.Funcional(
                    CodigoErrorPlanAccionNoEncontrado,
                    "No se encontró el plan de acción solicitado.");
            }

            var seguimientos = await _planesRepositorio.ListarSeguimientosPorPlan(tx, planAccionId, ct)
                .ConfigureAwait(false);
            var evidencias = await _planesRepositorio.ListarEvidenciasPorHallazgo(tx, plan.HallazgoId, ct)
                .ConfigureAwait(false);

            return new PlanAccionDetalleDto(
                plan.PlanAccionId,
                plan.HallazgoId,
                plan.Accion,
                plan.ResponsableId,
                plan.FechaCompromiso,
                plan.Estado,
                seguimientos
                    .Select(s => new PlanAccionSeguimientoDto(s.SeguimientoId, s.Fecha, s.Avance, s.VerificadoPor))
                    .ToArray(),
                evidencias
                    .Select(e => new EvidenciaDetalleDto(e.EvidenciaId, e.ArchivoId))
                    .ToArray());
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<PlanAccionDetalleDto>> ConsultarPlanAccionParaServicio(
        Guid planAccionId,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarPlanAccion(planAccionId, ct).ConfigureAwait(false));

    private Resultado<EstrategiaComprometerPlanAccion> PrepararEstrategiaComprometerAccion(
        ComprometerPlanAccionComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.HallazgoId == Guid.Empty)
        {
            return Error.Funcional(PlanAccion.CodigoErrorDatos, "El hallazgo asociado al plan de acción es obligatorio.");
        }

        if (comando.ResponsableId == Guid.Empty)
        {
            return Error.Funcional(PlanAccion.CodigoErrorDatos, "El responsable del plan de acción es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.HallazgoId,
            Accion = comando.Accion?.Trim(),
            comando.ResponsableId,
            comando.FechaCompromiso,
        });

        return new EstrategiaComprometerPlanAccion(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaRegistrarSeguimiento> PrepararEstrategiaSeguir(
        RegistrarSeguimientoPlanAccionComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.PlanAccionId == Guid.Empty)
        {
            return Error.Funcional(PlanAccion.CodigoErrorDatos, "El identificador del plan de acción es obligatorio.");
        }

        var huella = CalcularHuella(new
        {
            comando.PlanAccionId,
            comando.Fecha,
            Avance = comando.Avance?.Trim().ToUpperInvariant(),
            comando.EvidenciaArchivoId,
        });

        return new EstrategiaRegistrarSeguimiento(this, comando, actor.Valor, huella);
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

    private async Task<Resultado<IReadOnlyList<string>>> AutorizarAuditor(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Auditor para seguir planes de acción.");
        }

        var independencia = Auditor.ValidarIndependencia(rolesYPermisos.Roles);
        if (independencia.EsFallo)
        {
            return independencia.Error;
        }

        if (!rolesYPermisos.Permisos.Contains(PermisoSeguirPlanDeAccion, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorPermiso,
                "El usuario no posee el permiso requerido para seguir planes de acción.");
        }

        return ResultarRoles(rolesYPermisos.Roles);
    }

    private static Resultado<IReadOnlyList<string>> ResultarRoles(IReadOnlyList<string> roles) =>
        roles.ToArray();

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

    private sealed class EstrategiaComprometerPlanAccion(
        ServicioSeguirPlanDeAccion servicio,
        ComprometerPlanAccionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<PlanAccionComprometidoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionComprometerAccion;

        public string EntidadTabla => TablaPlanAccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            async (tx, ct) =>
            {
                var res = await servicio.AutorizarAuditor(tx, actorId, ct).ConfigureAwait(false);
                return res.EsFallo ? res.Error : Resultado.Exito();
            };

        public Resultado<PlanAccionComprometidoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<PlanAccionComprometidoDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<PlanAccionComprometidoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var hallazgo = await servicio._planesRepositorio.ObtenerHallazgoPorId(tx, comando.HallazgoId, ct)
                .ConfigureAwait(false);
            if (hallazgo is null)
            {
                return Error.Funcional(
                    CodigoErrorHallazgoNoEncontrado,
                    "No se encontró el hallazgo indicado para comprometer el plan de acción.");
            }

            if (!await servicio._planesRepositorio.ExisteUsuarioActivo(tx, comando.ResponsableId, ct)
                .ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorResponsableNoEncontrado,
                    "El usuario responsable indicado no existe o no se encuentra activo.");
            }

            var planRes = hallazgo.ComprometerAccion(
                comando.Accion,
                comando.ResponsableId,
                comando.FechaCompromiso);
            if (planRes.EsFallo)
            {
                return planRes.Error;
            }

            await servicio._planesRepositorio.InsertarPlanAccion(tx, planRes.Valor, ct).ConfigureAwait(false);

            var dto = new PlanAccionComprometidoDto(
                planRes.Valor.PlanAccionId,
                planRes.Valor.HallazgoId,
                planRes.Valor.Accion,
                planRes.Valor.ResponsableId,
                planRes.Valor.FechaCompromiso,
                planRes.Valor.Estado,
                huella);

            return new SalidaComando<PlanAccionComprometidoDto>(planRes.Valor.PlanAccionId.ToString("D"), dto);
        }
    }

    private sealed class EstrategiaRegistrarSeguimiento(
        ServicioSeguirPlanDeAccion servicio,
        RegistrarSeguimientoPlanAccionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<SeguimientoPlanAccionRegistradoDto>
    {
        private IReadOnlyList<string> _rolesActor = [];

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionSeguirPlanAccion;

        public string EntidadTabla => TablaSeguimiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            async (tx, ct) =>
            {
                var res = await servicio.AutorizarAuditor(tx, actorId, ct).ConfigureAwait(false);
                if (res.EsFallo)
                {
                    return res.Error;
                }

                _rolesActor = res.Valor;
                return Resultado.Exito();
            };

        public Resultado<SeguimientoPlanAccionRegistradoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ValidarHuellaIdempotencia<SeguimientoPlanAccionRegistradoDto>(existente, huella, d => d.Huella);

        public async Task<Resultado<SalidaComando<SeguimientoPlanAccionRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var plan = await servicio._planesRepositorio.ObtenerPlanAccionPorId(tx, comando.PlanAccionId, ct)
                .ConfigureAwait(false);
            if (plan is null)
            {
                return Error.Funcional(
                    CodigoErrorPlanAccionNoEncontrado,
                    "No se encontró el plan de acción indicado.");
            }

            if (comando.EvidenciaArchivoId.HasValue
                && !await servicio._auditoriaRepositorio.ExisteArchivoDigital(tx, comando.EvidenciaArchivoId.Value, ct)
                    .ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorArchivoNoEncontrado,
                    "El archivo digital de evidencia de descargo indicado no existe.");
            }

            var seguimientoRes = plan.Seguir(
                comando.Fecha,
                comando.Avance,
                actorId,
                _rolesActor);
            if (seguimientoRes.EsFallo)
            {
                return seguimientoRes.Error;
            }

            var planActualizado = seguimientoRes.Valor.PlanActualizado;
            var seguimiento = seguimientoRes.Valor.Seguimiento;

            EvidenciaAuditoria? evidencia = null;
            if (comando.EvidenciaArchivoId.HasValue)
            {
                var evidenciaRes = EvidenciaAuditoria.Crear(plan.HallazgoId, comando.EvidenciaArchivoId);
                if (evidenciaRes.EsFallo)
                {
                    return evidenciaRes.Error;
                }

                evidencia = evidenciaRes.Valor;
                await servicio._auditoriaRepositorio.InsertarEvidencia(tx, evidencia, ct).ConfigureAwait(false);
            }

            await servicio._planesRepositorio.InsertarSeguimiento(tx, seguimiento, ct).ConfigureAwait(false);

            if (!string.Equals(planActualizado.Estado, plan.Estado, StringComparison.Ordinal))
            {
                await servicio._planesRepositorio.ActualizarEstadoPlanAccion(tx, planActualizado, ct)
                    .ConfigureAwait(false);
            }

            var dto = new SeguimientoPlanAccionRegistradoDto(
                seguimiento.SeguimientoId,
                planActualizado.PlanAccionId,
                planActualizado.HallazgoId,
                seguimiento.Fecha,
                seguimiento.Avance,
                seguimiento.VerificadoPor,
                planActualizado.Estado,
                evidencia?.EvidenciaId,
                evidencia?.ArchivoId,
                huella);

            return new SalidaComando<SeguimientoPlanAccionRegistradoDto>(seguimiento.SeguimientoId.ToString("D"), dto);
        }
    }

    private readonly IPlanAccionAuditoriaRepositorio _planesRepositorio = planesRepositorio;
    private readonly IAuditoriaInternaRepositorio _auditoriaRepositorio = auditoriaRepositorio;
}
