using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Identidad;


namespace SICAFIN.Aplicacion.D5;

/// <summary>
/// Resultado opcional de buró ingresado manualmente por el oficial con respaldo del consentimiento
/// del socio (<c>SCRUM-69 / CU-D5.3 CA-3</c>). El sistema nunca se conecta a burós externos.
/// </summary>
public sealed record ConsultaBuroEntrada(
    string Buro,
    DateTimeOffset FechaUtc,
    int Puntaje,
    long DeudaSistemaCentavos,
    int MaxDiasMora,
    Guid? ConsentimientoId = null,
    Guid? ArchivoId = null);

/// <summary>Comando idempotente para analizar la capacidad de pago de una solicitud (<c>SCRUM-69 / CU-D5.3</c>).</summary>
public sealed record AnalizarCapacidadPagoComando(
    Guid ComandoId,
    Guid SolicitudId,
    long IngresosCentavos,
    long GastosCentavos,
    long DeudasMensualesCentavos,
    int PuntajeCaracter,
    int PuntajeCapacidad,
    int PuntajeCapital,
    int PuntajeColateral,
    int PuntajeCondiciones,
    ConsultaBuroEntrada? ConsultaBuro = null);

/// <summary>Proyección persistida de la consulta manual de buró (<c>cre_consulta_buro</c>).</summary>
public sealed record ConsultaBuroRegistradaDto(
    Guid ConsultaBuroId,
    string Buro,
    DateTimeOffset FechaUtc,
    int Puntaje,
    long DeudaSistemaCentavos,
    int MaxDiasMora,
    Guid ConsentimientoId,
    Guid? ArchivoId);

/// <summary>Resultado del análisis de capacidad de pago para fronteras de transporte (<c>CU-D5.3</c>).</summary>
public sealed record AnalisisCapacidadPagoDto(
    Guid AnalisisId,
    Guid SolicitudId,
    long IngresosCentavos,
    long GastosCentavos,
    long DeudasMensualesCentavos,
    long CapacidadPagoCentavos,
    long CuotaPropuestaCentavos,
    long RatioEndeudamientoMillonesimas,
    bool Sobreendeudado,
    int PuntajeCaracter,
    int PuntajeCapacidad,
    int PuntajeCapital,
    int PuntajeColateral,
    int PuntajeCondiciones,
    string Recomendacion,
    bool SocioVinculado,
    bool RequiereAprobacionVinculados,
    string EstadoSolicitud,
    Guid AnalistaId,
    ConsultaBuroRegistradaDto? ConsultaBuro);

/// <summary>Comando idempotente para registrar el desistimiento del socio sobre una solicitud (<c>CU-D5.3 CA-4</c>).</summary>
public sealed record DesistirSolicitudComando(
    Guid ComandoId,
    Guid SolicitudId,
    string Motivo);

/// <summary>Resultado persistido tras desistir una solicitud de crédito (<c>CU-D5.3 CA-4</c>).</summary>
public sealed record SolicitudDesistidaDto(
    Guid SolicitudId,
    string EstadoSolicitud,
    string Motivo);

/// <summary>
/// Caso de uso <c>CU-D5.3 Analizar capacidad de pago</c> (<c>SCRUM-69</c>):
/// exige expediente <c>COMPLETO</c>, verifica vinculación con dignatarios/empleados vía
/// <see cref="Persona.EsVinculadaA(Guid, IReadOnlySet{Guid}, IReadOnlyCollection{VinculoPersonaEvaluacion})"/>,
/// registra opcionalmente el resultado manual de buró respaldado por consentimiento vigente del socio,
/// calcula cuota propuesta, capacidad de pago, endeudamiento y recomendación sin usar el género
/// (<c>DEC-61</c>), pasa la solicitud a <c>EN_ANALISIS</c> y soporta desistimiento (<c>DESISTIDA</c>).
/// </summary>
public sealed class ServicioAnalizarCapacidadDePago(
    EjecutorComandoIdempotente ejecutor,
    ISolicitudCreditoRepositorio solicitudes,
    IExpedienteCreditoRepositorio expedientes,
    IAnalisisCreditoRepositorio analisisRepositorio,
    IProductoCreditoRepositorio productos,
    IParametrosVigentes parametrosVigentes,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D5.3</c>.</summary>
    public const string PermisoAnalizarCapacidadDePago = "d5.analizar_capacidad_de_pago";

    private const string OperacionAnalizar = "D5.AnalizarCapacidadDePago";
    private const string OperacionDesistir = "D5.DesistirSolicitudCredito";
    private const string TablaAnalisisCredito = "cre_analisis_credito";
    private const string TablaSolicitudCredito = "cre_solicitud_credito";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";
    private const string CodigoParametroRatioMaxEndeudamiento = "RATIO_MAX_ENDEUDAMIENTO";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));

    private readonly ISolicitudCreditoRepositorio _solicitudes =
        solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));

    private readonly IExpedienteCreditoRepositorio _expedientes =
        expedientes ?? throw new ArgumentNullException(nameof(expedientes));

    private readonly IAnalisisCreditoRepositorio _analisisRepositorio =
        analisisRepositorio ?? throw new ArgumentNullException(nameof(analisisRepositorio));

    private readonly IProductoCreditoRepositorio _productos =
        productos ?? throw new ArgumentNullException(nameof(productos));

    private readonly IParametrosVigentes _parametrosVigentes =
        parametrosVigentes ?? throw new ArgumentNullException(nameof(parametrosVigentes));

    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));

    private readonly ISesionUsuarioRepositorio _sesiones =
        sesiones ?? throw new ArgumentNullException(nameof(sesiones));

    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));

    /// <summary>
    /// Analiza la capacidad de pago de una solicitud con expediente completo y devuelve
    /// <see cref="RespuestaAplicacion{T}"/> para la frontera gRPC (<c>CU-D5.3</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<AnalisisCapacidadPagoDto>> AnalizarParaServicio(
        AnalizarCapacidadPagoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<AnalisisCapacidadPagoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaAnalizarCapacidadPago(this, comando, actor.Valor);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Analiza la capacidad de pago devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioAnalizarCapacidadDePago.analizar</c>; <c>SCRUM-69</c>).
    /// </summary>
    public async Task<Resultado<AnalisisCapacidadPagoDto>> Analizar(
        AnalizarCapacidadPagoComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await AnalizarParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    /// <summary>
    /// Registra el desistimiento del socio y pasa la solicitud a <c>DESISTIDA</c> devolviendo
    /// <see cref="RespuestaAplicacion{T}"/> para la frontera gRPC (<c>CU-D5.3 CA-4</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<SolicitudDesistidaDto>> DesistirParaServicio(
        DesistirSolicitudComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<SolicitudDesistidaDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaDesistirSolicitud(this, comando, actor.Valor);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Registra el desistimiento del socio devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioAnalizarCapacidadDePago.desistir</c>; <c>SCRUM-69 CA-4</c>).
    /// </summary>
    public async Task<Resultado<SolicitudDesistidaDto>> Desistir(
        DesistirSolicitudComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await DesistirParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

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
                "Debe iniciar sesión con un usuario válido para analizar capacidad de pago.");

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
                "El usuario de la sesión no se encuentra activo para analizar solicitudes de crédito.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede analizar ni desistir solicitudes.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoAnalizarCapacidadDePago, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d5.analizar_capacidad_de_pago puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<AnalisisCapacidadPagoDto>>> PersistirAnalisisAsync(
        ITransaccionUnidadDeTrabajo tx,
        AnalizarCapacidadPagoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para registrar el análisis de capacidad de pago.");
        }

        var solicitud = await _solicitudes.ObtenerPorId(tx, comando.SolicitudId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de crédito indicada no existe.");
        }

        var analisisExistente = await _analisisRepositorio.ObtenerPorSolicitudId(tx, solicitud.SolicitudId, ct)
            .ConfigureAwait(false);
        if (analisisExistente is not null)
        {
            return Error.Funcional(
                "E-CRE-ANALISIS-DUPLICADO",
                "La solicitud de crédito ya cuenta con un análisis de capacidad de pago registrado.");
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

        var datosVinculacion = await _analisisRepositorio
            .ObtenerDatosVinculacionSocio(tx, solicitud.SocioId, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (datosVinculacion is null)
        {
            return Error.Funcional(
                "E-CRE-SOCIO-NO-ENCONTRADO",
                "No se encontró el socio titular de la solicitud de crédito.");
        }

        var socioVinculado = solicitud.SocioEsDignatario
            || Persona.EsVinculadaA(
                datosVinculacion.PersonaId,
                datosVinculacion.PersonasDignatariosOEmpleadosVigentes,
                datosVinculacion.RelacionesVigentes);

        var baseDiasRes = await _parametrosVigentes.BaseDiasAnio(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (baseDiasRes.EsFallo)
        {
            return baseDiasRes.Error;
        }

        var baseDiasAnio = baseDiasRes.Valor ?? AnalisisCredito.BaseDiasAnioDefecto;
        var ratioMaxRes = await ObtenerRatioMaximoEndeudamientoAsync(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (ratioMaxRes.EsFallo)
        {
            return ratioMaxRes.Error;
        }

        var analisisId = Guid.CreateVersion7();
        ConsultaBuroManual? consultaBuro = null;
        if (comando.ConsultaBuro is { } buroEntrada)
        {
            var consentimientoId = await _analisisRepositorio.ObtenerConsentimientoBuroVigente(
                tx,
                datosVinculacion.PersonaId,
                buroEntrada.ConsentimientoId,
                ct).ConfigureAwait(false);

            if (!consentimientoId.HasValue)
            {
                return Error.Funcional(
                    "E-CRE-BURO-SIN-CONSENTIMIENTO",
                    "No existe un consentimiento vigente del socio para registrar el resultado de buró.");
            }

            var buroRes = ConsultaBuroManual.Crear(
                Guid.CreateVersion7(),
                analisisId,
                buroEntrada.Buro,
                buroEntrada.FechaUtc,
                buroEntrada.Puntaje,
                Dinero.DeCentavos(buroEntrada.DeudaSistemaCentavos),
                buroEntrada.MaxDiasMora,
                consentimientoId.Value,
                buroEntrada.ArchivoId);

            if (buroRes.EsFallo)
            {
                return buroRes.Error;
            }

            consultaBuro = buroRes.Valor;
        }

        var analisisRes = solicitud.Analizar(
            analisisId,
            producto.TasaNominalAnual,
            producto.Metodo,
            Dinero.DeCentavos(comando.IngresosCentavos),
            Dinero.DeCentavos(comando.GastosCentavos),
            Dinero.DeCentavos(comando.DeudasMensualesCentavos),
            comando.PuntajeCaracter,
            comando.PuntajeCapacidad,
            comando.PuntajeCapital,
            comando.PuntajeColateral,
            comando.PuntajeCondiciones,
            actorId,
            socioVinculado,
            ratioMaxRes.Valor,
            baseDiasAnio,
            consultaBuro);

        if (analisisRes.EsFallo)
        {
            return analisisRes.Error;
        }

        var analisis = analisisRes.Valor;
        await _analisisRepositorio.Insertar(tx, analisis, ct).ConfigureAwait(false);
        if (consultaBuro is not null)
        {
            await _analisisRepositorio.InsertarConsultaBuro(tx, consultaBuro, ct).ConfigureAwait(false);
        }

        await _solicitudes.ActualizarEstado(tx, solicitud.SolicitudId, solicitud.Estado, ct).ConfigureAwait(false);

        var dto = new AnalisisCapacidadPagoDto(
            analisis.AnalisisId,
            analisis.SolicitudId,
            analisis.Ingresos.Centavos,
            analisis.Gastos.Centavos,
            analisis.DeudasMensuales.Centavos,
            analisis.CapacidadPago.Centavos,
            analisis.CuotaPropuesta.Centavos,
            analisis.RatioEndeudamiento.Millonesimas,
            analisis.Sobreendeudado,
            analisis.PuntajeCaracter,
            analisis.PuntajeCapacidad,
            analisis.PuntajeCapital,
            analisis.PuntajeColateral,
            analisis.PuntajeCondiciones,
            analisis.RecomendacionComoTexto(),
            analisis.SocioVinculado,
            analisis.RequiereAprobacionVinculados,
            solicitud.EstadoComoTexto(),
            analisis.AnalistaId,
            consultaBuro is null
                ? null
                : new ConsultaBuroRegistradaDto(
                    consultaBuro.ConsultaBuroId,
                    consultaBuro.Buro,
                    consultaBuro.FechaUtc,
                    consultaBuro.Puntaje,
                    consultaBuro.DeudaSistema.Centavos,
                    consultaBuro.MaxDiasMora,
                    consultaBuro.ConsentimientoId,
                    consultaBuro.ArchivoId));

        return new SalidaComando<AnalisisCapacidadPagoDto>(analisis.AnalisisId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<SolicitudDesistidaDto>>> PersistirDesistimientoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesistirSolicitudComando comando,
        CancellationToken ct)
    {
        if (comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        var solicitud = await _solicitudes.ObtenerPorId(tx, comando.SolicitudId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de crédito indicada no existe.");
        }

        var desistimiento = solicitud.Desistir(comando.Motivo);
        if (desistimiento.EsFallo)
        {
            return desistimiento.Error;
        }

        await _solicitudes.ActualizarEstado(tx, solicitud.SolicitudId, solicitud.Estado, ct).ConfigureAwait(false);

        var dto = new SolicitudDesistidaDto(
            solicitud.SolicitudId,
            solicitud.EstadoComoTexto(),
            desistimiento.Valor);

        return new SalidaComando<SolicitudDesistidaDto>(solicitud.SolicitudId.ToString("D"), dto);
    }

    private async Task<Resultado<Tasa>> ObtenerRatioMaximoEndeudamientoAsync(
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var parametro = await _parametrosVigentes
            .ObtenerVigente(CodigoParametroRatioMaxEndeudamiento, fechaOperativa, ct)
            .ConfigureAwait(false);

        if (parametro is null)
        {
            return AnalisisCredito.RatioMaximoEndeudamientoDefecto;
        }

        return parametro.Unidad.Trim().ToUpperInvariant() switch
        {
            "PORCENTAJE_CENTESIMAS" => Tasa.DeCentesimasDePorcentaje(parametro.Valor),
            "TASA_MILLONESIMAS" => Tasa.DeMillonesimas(parametro.Valor),
            _ => Error.Tecnico(
                "E-REG-PARAMETRO-UNIDAD",
                $"El parámetro normativo {CodigoParametroRatioMaxEndeudamiento} tiene una unidad incompatible."),
        };
    }

    private static Resultado<AnalisisCapacidadPagoDto> ResolverIdempotenciaAnalisis(
        ComandoProcesado existente,
        AnalizarCapacidadPagoComando comando)
    {
        var previo = existente.Como<AnalisisCapacidadPagoDto>();
        if (previo.SolicitudId != comando.SolicitudId
            || previo.IngresosCentavos != comando.IngresosCentavos
            || previo.GastosCentavos != comando.GastosCentavos
            || previo.DeudasMensualesCentavos != comando.DeudasMensualesCentavos
            || previo.PuntajeCaracter != comando.PuntajeCaracter
            || previo.PuntajeCapacidad != comando.PuntajeCapacidad
            || previo.PuntajeCapital != comando.PuntajeCapital
            || previo.PuntajeColateral != comando.PuntajeColateral
            || previo.PuntajeCondiciones != comando.PuntajeCondiciones
            || !CoincideBuro(previo.ConsultaBuro, comando.ConsultaBuro))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de análisis distintos.");
        }

        return previo;
    }

    private static bool CoincideBuro(ConsultaBuroRegistradaDto? previo, ConsultaBuroEntrada? actual)
    {
        if (previo is null && actual is null)
        {
            return true;
        }

        if (previo is null || actual is null)
        {
            return false;
        }

        return string.Equals(previo.Buro, actual.Buro?.Trim(), StringComparison.Ordinal)
            && previo.FechaUtc == actual.FechaUtc.ToUniversalTime()
            && previo.Puntaje == actual.Puntaje
            && previo.DeudaSistemaCentavos == actual.DeudaSistemaCentavos
            && previo.MaxDiasMora == actual.MaxDiasMora
            && previo.ArchivoId == actual.ArchivoId
            && (!actual.ConsentimientoId.HasValue || previo.ConsentimientoId == actual.ConsentimientoId.Value);
    }

    private static Resultado<SolicitudDesistidaDto> ResolverIdempotenciaDesistimiento(
        ComandoProcesado existente,
        DesistirSolicitudComando comando)
    {
        var previo = existente.Como<SolicitudDesistidaDto>();
        var motivoActual = comando.Motivo?.Trim() ?? string.Empty;
        if (previo.SolicitudId != comando.SolicitudId
            || !string.Equals(previo.Motivo, motivoActual, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de desistimiento distintos.");
        }

        return previo;
    }

    private sealed class EstrategiaAnalizarCapacidadPago(
        ServicioAnalizarCapacidadDePago servicio,
        AnalizarCapacidadPagoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AnalisisCapacidadPagoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAnalizar;

        public string EntidadTabla => TablaAnalisisCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AnalisisCapacidadPagoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirAnalisisAsync(transaccion, comando, actorId, ct);

        public Resultado<AnalisisCapacidadPagoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ResolverIdempotenciaAnalisis(existente, comando);
    }

    private sealed class EstrategiaDesistirSolicitud(
        ServicioAnalizarCapacidadDePago servicio,
        DesistirSolicitudComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<SolicitudDesistidaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionDesistir;

        public string EntidadTabla => TablaSolicitudCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SolicitudDesistidaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirDesistimientoAsync(transaccion, comando, ct);

        public Resultado<SolicitudDesistidaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ResolverIdempotenciaDesistimiento(existente, comando);
    }
}
