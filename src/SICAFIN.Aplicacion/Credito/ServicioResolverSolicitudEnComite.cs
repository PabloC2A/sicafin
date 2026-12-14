using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Aplicacion.Credito;

/// <summary>Proyección del nivel de aprobación y firmas requeridas al presentar la solicitud al comité.</summary>
public sealed record PresentacionComiteDto(
    Guid SolicitudId,
    Guid NivelId,
    Guid OrganoId,
    string TipoOrgano,
    int FirmasRequeridas,
    string RiesgoEvaluado,
    long MontoCentavos,
    bool SocioVinculado,
    bool Sobreendeudado,
    string RecomendacionAnalisis,
    bool ExpedienteCompleto);

/// <summary>Voto individual emitido por un vocal del comité de crédito.</summary>
public sealed record VotoComiteEntrada(
    Guid DignatarioId,
    string Decision,
    bool ConflictoInteres = false);

/// <summary>Excepción justificada por sobreendeudamiento aceptada por el comité.</summary>
public sealed record ExcepcionSobreendeudamientoEntrada(
    string Justificacion,
    string? PoliticaExceptuada = null);

/// <summary>Comando idempotente para resolver una solicitud de crédito en sesión de comité.</summary>
public sealed record ResolverSolicitudEnComiteComando(
    Guid ComandoId,
    Guid SolicitudId,
    Guid SesionId,
    string NumeroResolucion,
    string TextoResolucion,
    IReadOnlyList<VotoComiteEntrada> Votos,
    int Abstenciones = 0,
    bool VotoSecreto = false,
    Guid? ArchivoActaId = null,
    string? MotivoNegacion = null,
    ExcepcionSobreendeudamientoEntrada? ExcepcionSobreendeudamiento = null);

/// <summary>Voto persistido en <c>cre_aprobacion_credito</c>.</summary>
public sealed record VotoComiteRegistradoDto(
    Guid AprobacionCreditoId,
    Guid DignatarioId,
    string Decision,
    DateTimeOffset FechaUtc,
    bool ConflictoInteres);

/// <summary>Excepción justificada persistida en <c>cre_excepcion_credito</c>.</summary>
public sealed record ExcepcionCreditoRegistradaDto(
    Guid ExcepcionId,
    string PoliticaExceptuada,
    string Justificacion,
    Guid AprobadoPor,
    Guid ResolucionId);

/// <summary>Resultado consolidado tras resolver la solicitud de crédito en comité.</summary>
public sealed record ResolucionSolicitudComiteDto(
    Guid SolicitudId,
    Guid ResolucionId,
    Guid SesionId,
    Guid NivelId,
    Guid OrganoId,
    string NumeroResolucion,
    string EstadoSolicitud,
    int FirmasRequeridas,
    int VotosFavor,
    int VotosContra,
    int Abstenciones,
    string? MotivoNegacion,
    string NotificacionSocio,
    IReadOnlyList<VotoComiteRegistradoDto> VotosRegistrados,
    ExcepcionCreditoRegistradaDto? ExcepcionRegistrada);

/// <summary>Comando idempotente para aprobar o negar una solicitud de crédito con referencia de autorización externa sin <c>gob_*</c>.</summary>
public sealed record ResolverSolicitudConAutorizacionExternaComando(
    Guid ComandoId,
    Guid SolicitudId,
    Guid AutorizacionExternaId,
    bool Aprobada,
    string? Observacion = null);

/// <summary>Proyección de salida para una solicitud resuelta con autorización institucional externa.</summary>
public sealed record SolicitudResueltaConAutorizacionDto(
    Guid SolicitudId,
    Guid AutorizacionExternaId,
    string EstadoSolicitud,
    string ReferenciaAutorizacion,
    string? Observacion = null,
    string? HuellaSolicitud = null);

/// <summary>
/// Caso de uso Resolver solicitud en comité:
/// consulta el nivel de aprobación del manual de crédito según monto y riesgo, verifica expediente completo
/// impide votos con conflicto de interés, registra votos y resolución en sesión con quórum,
/// exige excepción justificada si el socio está sobreendeudado, transiciona la solicitud a
/// <c>APROBADA</c> o <c>NEGADA</c> con idempotencia y bitácora encadenada.
/// </summary>
public sealed class ServicioResolverSolicitudEnComite(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISolicitudCreditoRepositorio solicitudes,
    IExpedienteCreditoRepositorio expedientes,
    IAnalisisCreditoRepositorio analisisRepositorio,
    IProductoCreditoRepositorio productos,
    IManualCreditoRepositorio manualesCredito,
    ISesionRepositorio sesionesOrgano,
    IResolucionComiteRepositorio resolucionesComite,
    IParametrosVigentes parametrosVigentes,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesionesUsuario,
    ISesion sesion,
    TimeProvider? reloj = null,
    IReferenciaAutorizacionRepositorio? autorizacionesExternas = null,
    IEventoOperacionRepositorio? historialAuditoria = null)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar.</summary>
    public const string PermisoResolverSolicitudEnComite = "d5.resolver_solicitud_en_comite";

    private const string OperacionResolver = "D5.ResolverSolicitudEnComite";
    private const string TablaSolicitudCredito = "cre_solicitud_credito";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));

    private readonly IUnidadDeTrabajo _unidadDeTrabajo =
        unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));

    private readonly ISolicitudCreditoRepositorio _solicitudes =
        solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));

    private readonly IExpedienteCreditoRepositorio _expedientes =
        expedientes ?? throw new ArgumentNullException(nameof(expedientes));

    private readonly IAnalisisCreditoRepositorio _analisisRepositorio =
        analisisRepositorio ?? throw new ArgumentNullException(nameof(analisisRepositorio));

    private readonly IProductoCreditoRepositorio _productos =
        productos ?? throw new ArgumentNullException(nameof(productos));

    private readonly IManualCreditoRepositorio _manualesCredito =
        manualesCredito ?? throw new ArgumentNullException(nameof(manualesCredito));

    private readonly ISesionRepositorio _sesionesOrgano =
        sesionesOrgano ?? throw new ArgumentNullException(nameof(sesionesOrgano));

    private readonly IResolucionComiteRepositorio _resolucionesComite =
        resolucionesComite ?? throw new ArgumentNullException(nameof(resolucionesComite));

    private readonly IParametrosVigentes _parametrosVigentes =
        parametrosVigentes ?? throw new ArgumentNullException(nameof(parametrosVigentes));

    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));

    private readonly ISesionUsuarioRepositorio _sesionesUsuario =
        sesionesUsuario ?? throw new ArgumentNullException(nameof(sesionesUsuario));

    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <summary>
    /// Presenta la solicitud analizada al comité consultando nivel de aprobación, firmas requeridas y
    /// completitud documental para la frontera gRPC (<c>ServicioResolverSolicitudEnComite.presentarAComite</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<PresentacionComiteDto>> PresentarAComiteParaServicio(
        Guid solicitudId,
        CancellationToken ct = default)
    {
        var resultado = await PresentarAComite(solicitudId, ct).ConfigureAwait(false);
        return ConvertirARespuesta(resultado);
    }

    /// <summary>
    /// Presenta la solicitud analizada al comité devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioResolverSolicitudEnComite.presentarAComite</c>).
    /// </summary>
    public async Task<Resultado<PresentacionComiteDto>> PresentarAComite(
        Guid solicitudId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var autorizacion = await AutorizarActorEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            var preparacion = await CargarContextoComiteAsync(tx, solicitudId, ct).ConfigureAwait(false);
            if (preparacion.EsFallo)
            {
                return preparacion.Error;
            }

            var ctx = preparacion.Valor;
            var organo = await _resolucionesComite.ObtenerDatosOrgano(tx, ctx.Nivel.OrganoId, ct).ConfigureAwait(false);
            if (organo is null)
            {
                return Error.Funcional(
                    "E-GOB-ORGANO-NO-ENCONTRADO",
                    "El órgano de aprobación definido en el manual de crédito no existe.");
            }

            return new PresentacionComiteDto(
                ctx.Solicitud.SolicitudId,
                ctx.Nivel.NivelId,
                ctx.Nivel.OrganoId,
                organo.TipoOrgano,
                ctx.Nivel.FirmasRequeridas,
                ctx.Nivel.RiesgoComoTexto(),
                ctx.Solicitud.Monto.Centavos,
                ctx.Analisis.SocioVinculado,
                ctx.Analisis.Sobreendeudado,
                ctx.Analisis.RecomendacionComoTexto(),
                ctx.Solicitud.ExpedienteCompleto());
        }
        finally
        {
            await tx.Deshacer(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Resuelve la solicitud de crédito en comité devolviendo <see cref="RespuestaAplicacion{T}"/>
    /// para la frontera gRPC (<c>ServicioResolverSolicitudEnComite.resolver</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<ResolucionSolicitudComiteDto>> ResolverParaServicio(
        ResolverSolicitudEnComiteComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<ResolucionSolicitudComiteDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaResolverSolicitudEnComite(this, comando, actor.Valor);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Resuelve la solicitud de crédito en comité devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioResolverSolicitudEnComite.resolver</c>).
    /// </summary>
    public async Task<Resultado<ResolucionSolicitudComiteDto>> Resolver(
        ResolverSolicitudEnComiteComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await ResolverParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    private static RespuestaAplicacion<T> ConvertirARespuesta<T>(Resultado<T> resultado) =>
        resultado.EsExito
            ? RespuestaAplicacion.Exito(resultado.Valor)
            : RespuestaAplicacion.Fallo<T>(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);

    private static Resultado<T> ConvertirAResultado<T>(RespuestaAplicacion<T> respuesta)
    {
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    /// <summary>
    /// Resuelve una solicitud de crédito (<c>APROBADA</c> o <c>NEGADA</c>) respaldada en una referencia
    /// de autorización externa (<c>aut_referencia_autorizacion</c>), sin exigir sesiones, quórum ni órganos
    /// internos en <c>gob_*</c>.
    /// </summary>
    public async Task<Resultado<SolicitudResueltaConAutorizacionDto>> ResolverConAutorizacionExterna(
        ResolverSolicitudConAutorizacionExternaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-INVALIDO", "El identificador del comando es obligatorio.");
        }

        if (comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOLICITUD-ID", "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (comando.AutorizacionExternaId == Guid.Empty)
        {
            return Error.Funcional("E-AUT-ID", "El identificador de autorización externa es obligatorio.");
        }

        if (autorizacionesExternas is null)
        {
            return Error.Tecnico("E-AUT-NO-CONFIGURADO", "El repositorio de autorizaciones externas no está configurado.");
        }

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var sesionId = _sesion.SesionId!.Value;
        var huellaSolicitud = HuellaCanonicaComando.Calcular(comando);
        var estrategia = new EstrategiaResolverAutorizacionExterna(
            this,
            comando,
            actor.Valor,
            sesionId,
            huellaSolicitud,
            autorizacionesExternas,
            historialAuditoria,
            reloj ?? TimeProvider.System);

        return await _ejecutor.Ejecutar(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Resuelve una solicitud con autorización externa devolviendo <see cref="RespuestaAplicacion{T}"/>
    /// para la frontera gRPC.
    /// </summary>
    public async Task<RespuestaAplicacion<SolicitudResueltaConAutorizacionDto>> ResolverConAutorizacionExternaParaServicio(
        ResolverSolicitudConAutorizacionExternaComando comando,
        CancellationToken ct = default)
    {
        var resultado = await ResolverConAutorizacionExterna(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? RespuestaAplicacion.Exito(resultado.Valor)
            : RespuestaAplicacion.Fallo<SolicitudResueltaConAutorizacionDto>(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    private sealed class EstrategiaResolverAutorizacionExterna(
        ServicioResolverSolicitudEnComite servicio,
        ResolverSolicitudConAutorizacionExternaComando comando,
        Guid actorId,
        Guid sesionId,
        string huellaSolicitud,
        IReferenciaAutorizacionRepositorio autorizaciones,
        IEventoOperacionRepositorio? historial,
        TimeProvider reloj) : IEstrategiaComandoIdempotente<SolicitudResueltaConAutorizacionDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "creditos.resolver_con_autorizacion_externa";
        public string EntidadTabla => TablaSolicitudCredito;

        public Resultado<SolicitudResueltaConAutorizacionDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<SolicitudResueltaConAutorizacionDto>();
            if (!string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El comando ya fue procesado con una decisión, autorización u observación diferente.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<SolicitudResueltaConAutorizacionDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken token = default)
        {
            var auth = await servicio.AutorizarActorEnTransaccionAsync(tx, actorId, token).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                return auth.Error;
            }

            var aut = await autorizaciones.ObtenerPorId(tx, comando.AutorizacionExternaId, token)
                .ConfigureAwait(false);
            if (aut is null)
            {
                return Error.Funcional("E-AUT-NO-ENCONTRADA", "La referencia de autorización externa indicada no existe.");
            }

            var solicitud = await servicio._solicitudes.ObtenerPorId(tx, comando.SolicitudId, token).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Error.Funcional("E-CRE-SOLICITUD-NO-ENCONTRADA", "La solicitud de crédito indicada no existe.");
            }

            var producto = await servicio._productos.ObtenerPorId(tx, solicitud.ProductoId, token)
                .ConfigureAwait(false);
            if (producto is null)
            {
                return Error.Funcional(
                    "E-CRE-PRODUCTO-NO-ENCONTRADO",
                    "El producto de crédito asociado a la solicitud no existe.");
            }

            var expediente = await servicio._expedientes.ObtenerPorSolicitudId(
                tx,
                solicitud.SolicitudId,
                producto.RequisitosDocumentales,
                producto.GarantesRequeridos > 0,
                token).ConfigureAwait(false);
            if (expediente is not null)
            {
                var asociacion = solicitud.AsociarExpediente(expediente);
                if (asociacion.EsFallo)
                {
                    return asociacion.Error;
                }
            }

            var analisis = await servicio._analisisRepositorio.ObtenerPorSolicitudId(tx, solicitud.SolicitudId, token)
                .ConfigureAwait(false);
            if (analisis is null)
            {
                return Error.Funcional(
                    "E-CRE-ANALISIS-NO-ENCONTRADO",
                    "La solicitud debe contar con análisis de capacidad de pago previo para resolverse.");
            }

            var observacionLimpia = string.IsNullOrWhiteSpace(comando.Observacion)
                ? null
                : comando.Observacion.Trim();

            Resultado transicion;
            if (comando.Aprobada)
            {
                transicion = solicitud.AprobarConAutorizacionExterna(
                    aut.AutorizacionId,
                    analisis.Sobreendeudado,
                    observacionLimpia);
            }
            else
            {
                var negacion = solicitud.NegarConAutorizacionExterna(aut.AutorizacionId, observacionLimpia);
                transicion = negacion.EsExito ? Resultado.Exito() : negacion.Error;
                if (negacion.EsExito)
                {
                    observacionLimpia = negacion.Valor;
                }
            }

            if (transicion.EsFallo)
            {
                return transicion.Error;
            }

            var estadoTexto = solicitud.EstadoComoTexto();
            await servicio._solicitudes.ActualizarAutorizacionExternaYEstado(
                tx,
                solicitud.SolicitudId,
                aut.AutorizacionId,
                solicitud.Estado,
                token).ConfigureAwait(false);

            var resumenEvento = string.IsNullOrWhiteSpace(observacionLimpia)
                ? $"Solicitud {solicitud.SolicitudId:D} marcada como {estadoTexto} con {aut.Referencia}"
                : $"Solicitud {solicitud.SolicitudId:D} marcada como {estadoTexto} con {aut.Referencia}. Observación: {observacionLimpia}";

            if (historial is not null)
            {
                var ahora = reloj.GetUtcNow();
                var evento = SICAFIN.Dominio.Bitacora.EventoOperacionAuditoria.Crear(
                    Guid.CreateVersion7(),
                    sesionId,
                    actorId,
                    comando.ComandoId,
                    ahora,
                    "CREDITO",
                    Operacion,
                    TablaSolicitudCredito,
                    solicitud.SolicitudId.ToString("D"),
                    SICAFIN.Dominio.Bitacora.ResultadoEventoOperacion.Exito,
                    motivo: observacionLimpia,
                    autorizacionId: aut.AutorizacionId,
                    detalleResumen: resumenEvento);
                if (evento.EsFallo)
                {
                    return evento.Error;
                }

                await historial.Insertar(tx, evento.Valor, token).ConfigureAwait(false);
            }

            var dto = new SolicitudResueltaConAutorizacionDto(
                solicitud.SolicitudId,
                aut.AutorizacionId,
                estadoTexto,
                aut.Referencia,
                observacionLimpia,
                huellaSolicitud);
            return new SalidaComando<SolicitudResueltaConAutorizacionDto>(solicitud.SolicitudId.ToString("D"), dto);
        }
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        _sesion.Autenticada
        && !_sesion.EsSistema
        && _sesion.UsuarioId is { } actorId
        && actorId != Guid.Empty
        && _sesion.SesionId is { } sesionId
        && sesionId != Guid.Empty
            ? actorId
            : Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para resolver solicitudes de crédito en comité.");

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para resolver solicitudes en comité.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoResolverSolicitudEnComite,
                "Se requiere el permiso vigente para resolver solicitudes de crédito.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<ContextoComite>> CargarContextoComiteAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudId,
        CancellationToken ct)
    {
        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para presentar o resolver la solicitud en comité.");
        }

        // Verifica disponibilidad del motor de parámetros normativos para la fecha operativa vigente.
        var baseDiasRes = await _parametrosVigentes.BaseDiasAnio(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (baseDiasRes.EsFallo)
        {
            return baseDiasRes.Error;
        }

        var solicitud = await _solicitudes.ObtenerPorId(tx, solicitudId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de crédito indicada no existe.");
        }

        if (solicitud.Estado != EstadoSolicitudCredito.EnAnalisis)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede presentar o resolver en comité una solicitud en estado EN_ANALISIS.");
        }

        var producto = await _productos.ObtenerPorId(tx, solicitud.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ENCONTRADO",
                "El producto de crédito asociado a la solicitud no existe.");
        }

        var expediente = await _expedientes.ObtenerPorSolicitudId(
            tx,
            solicitud.SolicitudId,
            producto.RequisitosDocumentales,
            producto.GarantesRequeridos > 0,
            ct).ConfigureAwait(false);

        if (expediente is null)
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-NO-ENCONTRADO",
                "La solicitud de crédito no tiene un expediente documental asociado.");
        }

        var asociacion = solicitud.AsociarExpediente(expediente);
        if (asociacion.EsFallo)
        {
            return asociacion.Error;
        }

        // Flujo 3a: si falta un documento, no presenta la solicitud y termina.
        if (!solicitud.ExpedienteCompleto())
        {
            return Error.Funcional(
                "E-CRE-EXPEDIENTE-INCOMPLETO",
                "Falta al menos un documento habilitante en el expediente; complete el expediente antes de presentar la solicitud al comité.");
        }

        var analisis = await _analisisRepositorio.ObtenerPorSolicitudId(tx, solicitud.SolicitudId, ct)
            .ConfigureAwait(false);
        if (analisis is null)
        {
            return Error.Funcional(
                "E-CRE-ANALISIS-NO-ENCONTRADO",
                "La solicitud debe contar con análisis de capacidad de pago previo para resolverse en comité.");
        }

        var manual = await _manualesCredito.ObtenerManualCredito(tx, ct).ConfigureAwait(false);
        if (manual is null)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NO-VIGENTE",
                "No existe un manual de crédito aprobado para consultar el nivel de aprobación.");
        }

        var riesgo = SolicitudCredito.DeterminarNivelRiesgo(analisis);
        var nivelRes = manual.NivelPara(solicitud.Monto, riesgo, fechaOperativa.Value, solicitud.VersionManualId);
        if (nivelRes.EsFallo)
        {
            return nivelRes.Error;
        }

        return new ContextoComite(fechaOperativa.Value, solicitud, analisis, nivelRes.Valor);
    }

    private async Task<Resultado<SalidaComando<ResolucionSolicitudComiteDto>>> PersistirResolucionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ResolverSolicitudEnComiteComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        if (comando.SesionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-SESION-ID",
                "El identificador de la sesión del comité es obligatorio.");
        }

        if (comando.Votos is null || comando.Votos.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-VOTOS-REQUERIDOS",
                "Debe registrar al menos el voto de un vocal del órgano competente.");
        }

        if (comando.Abstenciones < 0)
        {
            return Error.Funcional(
                "E-GOB-VOTOS-NEGATIVOS",
                "La cantidad de abstenciones no puede ser negativa.");
        }

        var preparacion = await CargarContextoComiteAsync(tx, comando.SolicitudId, ct).ConfigureAwait(false);
        if (preparacion.EsFallo)
        {
            return preparacion.Error;
        }

        var ctx = preparacion.Valor;
        var sesionOrgano = await _sesionesOrgano.ObtenerSesionPorId(tx, comando.SesionId, ct).ConfigureAwait(false);
        if (sesionOrgano is null)
        {
            return Error.Funcional(
                "E-GOB-SESION-NO-ENCONTRADA",
                "La sesión de órgano indicada no existe.");
        }

        if (sesionOrgano.OrganoId != ctx.Nivel.OrganoId)
        {
            return Error.Funcional(
                "E-CRE-ORGANO-NO-COMPETENTE",
                "La sesión indicada no corresponde al órgano competente definido en el manual de crédito.");
        }

        var numeroLimpio = comando.NumeroResolucion?.Trim() ?? string.Empty;
        if (await _sesionesOrgano.ExisteNumeroResolucionEnSesion(tx, sesionOrgano.SesionId, numeroLimpio, ct)
            .ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-DUPLICADA",
                "Ya existe una resolución con ese número dentro de la sesión indicada.");
        }

        var duplicados = comando.Votos
            .GroupBy(static v => v.DignatarioId)
            .Any(static g => g.Key == Guid.Empty || g.Count() > 1);
        if (duplicados)
        {
            return Error.Funcional(
                "E-CRE-VOTO-DUPLICADO",
                "Cada dignatario puede emitir un único voto válido por solicitud de crédito.");
        }

        var dignatarios = await _resolucionesComite
            .ObtenerDignatariosPorIds(
                tx,
                comando.Votos.Select(static v => v.DignatarioId).ToArray(),
                ctx.FechaOperativa,
                ct)
            .ConfigureAwait(false);

        var datosVinculacion = await _analisisRepositorio
            .ObtenerDatosVinculacionSocio(tx, ctx.Solicitud.SocioId, ctx.FechaOperativa, ct)
            .ConfigureAwait(false);

        var resolucionId = Guid.CreateVersion7();
        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var aprobaciones = new List<AprobacionCredito>(comando.Votos.Count);
        var votosFavor = 0;
        var votosContra = 0;

        foreach (var votoEntrada in comando.Votos)
        {
            if (!dignatarios.TryGetValue(votoEntrada.DignatarioId, out var dignatario)
                || !dignatario.Vigente
                || dignatario.OrganoId != ctx.Nivel.OrganoId)
            {
                return Error.Funcional(
                    "E-CRE-DIGNATARIO-NO-COMPETENTE",
                    "Todos los votantes deben ser dignatarios vigentes del órgano competente.");
            }

            var tieneConflicto = votoEntrada.ConflictoInteres
                || dignatario.SocioId == ctx.Solicitud.SocioId
                || (datosVinculacion is not null
                    && Persona.EsVinculadaA(
                        dignatario.PersonaId,
                        new HashSet<Guid> { datosVinculacion.PersonaId },
                        datosVinculacion.RelacionesVigentes));

            var decisionRes = AprobacionCredito.ParsearDecision(votoEntrada.Decision);
            if (decisionRes.EsFallo)
            {
                return decisionRes.Error;
            }

            var votoRes = ctx.Solicitud.Votar(
                Guid.CreateVersion7(),
                ctx.Nivel.NivelId,
                dignatario.DignatarioId,
                decisionRes.Valor,
                ahoraUtc,
                tieneConflicto,
                resolucionId);

            if (votoRes.EsFallo)
            {
                return votoRes.Error;
            }

            var voto = votoRes.Valor;
            aprobaciones.Add(voto);
            if (voto.EsFavorable)
            {
                votosFavor++;
            }
            else
            {
                votosContra++;
            }
        }

        var resolucionRes = sesionOrgano.AdoptarResolucionCredito(
            resolucionId,
            comando.NumeroResolucion ?? string.Empty,
            comando.TextoResolucion ?? string.Empty,
            votosFavor,
            votosContra,
            comando.Abstenciones,
            comando.VotoSecreto,
            comando.ArchivoActaId);

        if (resolucionRes.EsFallo)
        {
            return resolucionRes.Error;
        }

        var resolucion = resolucionRes.Valor;
        var aprobada = votosFavor >= ctx.Nivel.FirmasRequeridas;
        ExcepcionCredito? excepcion = null;
        string? motivoNegacionFinal = null;

        if (aprobada)
        {
            if (ctx.Analisis.Sobreendeudado)
            {
                if (comando.ExcepcionSobreendeudamiento is null)
                {
                    return Error.Funcional(
                        "E-CRE-EXCEPCION-REQUERIDA",
                        "El socio está sobreendeudado; para aprobar la solicitud el comité debe registrar una excepción con su justificación.");
                }

                var politica = string.IsNullOrWhiteSpace(comando.ExcepcionSobreendeudamiento.PoliticaExceptuada)
                    ? ExcepcionCredito.PoliticaSobreendeudamiento
                    : comando.ExcepcionSobreendeudamiento.PoliticaExceptuada;

                var excepcionRes = ExcepcionCredito.Crear(
                    Guid.CreateVersion7(),
                    ctx.Solicitud.SolicitudId,
                    politica,
                    comando.ExcepcionSobreendeudamiento.Justificacion,
                    actorId,
                    resolucion.ResolucionId);

                if (excepcionRes.EsFallo)
                {
                    return excepcionRes.Error;
                }

                excepcion = excepcionRes.Valor;
            }

            var aprobarRes = ctx.Solicitud.Aprobar(
                resolucion.ResolucionId,
                votosFavor,
                ctx.Nivel.FirmasRequeridas,
                ctx.Analisis.Sobreendeudado,
                excepcion);

            if (aprobarRes.EsFallo)
            {
                return aprobarRes.Error;
            }
        }
        else
        {
            var negarRes = ctx.Solicitud.Negar(resolucion.ResolucionId, comando.MotivoNegacion ?? string.Empty);
            if (negarRes.EsFallo)
            {
                return negarRes.Error;
            }

            motivoNegacionFinal = negarRes.Valor;
        }

        await _resolucionesComite.InsertarResolucionOrgano(tx, resolucion, ct).ConfigureAwait(false);
        foreach (var aprobacion in aprobaciones)
        {
            await _resolucionesComite.InsertarAprobacionCredito(tx, aprobacion, ct).ConfigureAwait(false);
        }

        if (excepcion is not null)
        {
            await _resolucionesComite.InsertarExcepcionCredito(tx, excepcion, ct).ConfigureAwait(false);
        }

        await _solicitudes
            .ActualizarResolucionYEstado(tx, ctx.Solicitud.SolicitudId, resolucion.ResolucionId, ctx.Solicitud.Estado, ct)
            .ConfigureAwait(false);

        var estadoTexto = ctx.Solicitud.EstadoComoTexto();
        var notificacion = aprobada
            ? $"Solicitud {ctx.Solicitud.SolicitudId:D} APROBADA mediante resolución {resolucion.Numero}."
            : $"Solicitud {ctx.Solicitud.SolicitudId:D} NEGADA mediante resolución {resolucion.Numero}: {motivoNegacionFinal}";

        var dto = new ResolucionSolicitudComiteDto(
            ctx.Solicitud.SolicitudId,
            resolucion.ResolucionId,
            resolucion.SesionId,
            ctx.Nivel.NivelId,
            ctx.Nivel.OrganoId,
            resolucion.Numero,
            estadoTexto,
            ctx.Nivel.FirmasRequeridas,
            votosFavor,
            votosContra,
            resolucion.Abstenciones,
            motivoNegacionFinal,
            notificacion,
            aprobaciones.Select(static a => new VotoComiteRegistradoDto(
                a.AprobacionCreditoId,
                a.DignatarioId,
                a.DecisionComoTexto(),
                a.FechaUtc,
                a.ConflictoInteres)).ToArray(),
            excepcion is null
                ? null
                : new ExcepcionCreditoRegistradaDto(
                    excepcion.ExcepcionId,
                    excepcion.PoliticaExceptuada,
                    excepcion.Justificacion,
                    excepcion.AprobadoPor,
                    excepcion.ResolucionId ?? resolucion.ResolucionId));

        return new SalidaComando<ResolucionSolicitudComiteDto>(ctx.Solicitud.SolicitudId.ToString("D"), dto);
    }

    private static Resultado<ResolucionSolicitudComiteDto> ResolverIdempotencia(
        ComandoProcesado existente,
        ResolverSolicitudEnComiteComando comando)
    {
        var previo = existente.Como<ResolucionSolicitudComiteDto>();
        var numeroActual = comando.NumeroResolucion?.Trim() ?? string.Empty;
        var votosActuales = comando.Votos ?? [];

        if (previo.SolicitudId != comando.SolicitudId
            || previo.SesionId != comando.SesionId
            || !string.Equals(previo.NumeroResolucion, numeroActual, StringComparison.Ordinal)
            || previo.Abstenciones != comando.Abstenciones
            || previo.VotosRegistrados.Count != votosActuales.Count)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de resolución distintos.");
        }

        for (var i = 0; i < votosActuales.Count; i++)
        {
            var p = previo.VotosRegistrados[i];
            var a = votosActuales[i];
            if (p.DignatarioId != a.DignatarioId
                || !string.Equals(p.Decision, a.Decision?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con votos distintos.");
            }
        }

        return previo;
    }

    private sealed record ContextoComite(
        DateOnly FechaOperativa,
        SolicitudCredito Solicitud,
        AnalisisCredito Analisis,
        NivelAprobacion Nivel);

    private sealed class EstrategiaResolverSolicitudEnComite(
        ServicioResolverSolicitudEnComite servicio,
        ResolverSolicitudEnComiteComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ResolucionSolicitudComiteDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionResolver;

        public string EntidadTabla => TablaSolicitudCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ResolucionSolicitudComiteDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirResolucionAsync(transaccion, comando, actorId, ct);

        public Resultado<ResolucionSolicitudComiteDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ServicioResolverSolicitudEnComite.ResolverIdempotencia(existente, comando);
    }
}
