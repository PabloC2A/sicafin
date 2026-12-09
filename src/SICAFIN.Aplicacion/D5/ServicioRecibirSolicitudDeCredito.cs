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
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.D5;

/// <summary>Comando idempotente para recibir una solicitud de crédito y abrir su expediente (<c>SCRUM-67 / CU-D5.1</c>).</summary>
public sealed record PresentarSolicitudComando(
    Guid ComandoId,
    Guid SocioId,
    Guid ProductoId,
    long MontoCentavos,
    int PlazoMeses,
    string Destino,
    long CapacidadPagoCentavos,
    string? UbicacionFisicaExpediente = null,
    int CantidadGarantes = 0,
    int? AntiguedadMinimaMeses = null,
    int? MaxCreditosSimultaneos = null);

/// <summary>Proyección de la solicitud de crédito ingresada junto con su expediente y documentos por entregar (<c>CU-D5.1</c>).</summary>
public sealed record SolicitudCreditoRecibidaDto(
    Guid SolicitudId,
    Guid ExpedienteCreditoId,
    Guid SocioId,
    Guid ProductoId,
    Guid VersionManualId,
    long MontoCentavos,
    int PlazoMeses,
    string Destino,
    long CapacidadPagoCentavos,
    long PctSobreActivosMillonesimas,
    bool SocioEsDignatario,
    string EstadoSolicitud,
    string UbicacionFisicaExpediente,
    string EstadoExpediente,
    bool AlertaConcentracionNoventaPorCiento,
    string? MensajeAlertaConcentracion,
    IReadOnlyList<RequisitoDocumentalDto> DocumentosPorEntregar);

/// <summary>
/// Caso de uso <c>CU-D5.1 Recibir solicitud de crédito</c> (<c>SCRUM-67</c>):
/// verifica que el socio esté ACTIVO, valida las condiciones del producto (monto, plazo, garantes,
/// perfil, antigüedad mínima y créditos simultáneos), verifica el límite <c>PCT_CRED_SOCIO</c>
/// vigente sobre los activos del último balance, crea la solicitud <c>INGRESADA</c> junto con su
/// expediente <c>INCOMPLETO</c> y devuelve los documentos que el socio debe entregar.
/// </summary>
public sealed class ServicioRecibirSolicitudDeCredito(
    EjecutorComandoIdempotente ejecutor,
    ISolicitudCreditoRepositorio solicitudes,
    IExpedienteCreditoRepositorio expedientes,
    IProductoCreditoRepositorio productos,
    IParametrosVigentes parametrosVigentes,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D5.1</c>.</summary>
    public const string PermisoRecibirSolicitudDeCredito = "d5.recibir_solicitud_de_credito";

    private const string OperacionPresentarSolicitud = "D5.PresentarSolicitudCredito";
    private const string TablaSolicitudCredito = "cre_solicitud_credito";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";
    private const string CodigoParametroAntiguedadMinima = "ANTIGUEDAD_MINIMA_CREDITO_MESES";
    private const string CodigoParametroMaxCreditosSimultaneos = "MAX_CREDITOS_SIMULTANEOS";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));

    private readonly ISolicitudCreditoRepositorio _solicitudes =
        solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));

    private readonly IExpedienteCreditoRepositorio _expedientes =
        expedientes ?? throw new ArgumentNullException(nameof(expedientes));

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
    /// Presenta una solicitud de crédito y abre su expediente devolviendo
    /// <see cref="RespuestaAplicacion{T}"/> para la frontera gRPC (<c>CU-D5.1</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<SolicitudCreditoRecibidaDto>> PresentarSolicitudParaServicio(
        PresentarSolicitudComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<SolicitudCreditoRecibidaDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaPresentarSolicitud(this, comando, actor.Valor);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Presenta una solicitud de crédito devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioRecibirSolicitudDeCredito.presentarSolicitud</c>; <c>SCRUM-67</c>).
    /// </summary>
    public async Task<Resultado<SolicitudCreditoRecibidaDto>> PresentarSolicitud(
        PresentarSolicitudComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await PresentarSolicitudParaServicio(comando, ct).ConfigureAwait(false);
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
                "Debe iniciar sesión con un usuario válido para recibir solicitudes de crédito.");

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
                "El usuario de la sesión no se encuentra activo para recibir solicitudes de crédito.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede recibir solicitudes de crédito.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRecibirSolicitudDeCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d5.recibir_solicitud_de_credito puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<SolicitudCreditoRecibidaDto>>> PersistirSolicitudAsync(
        ITransaccionUnidadDeTrabajo tx,
        PresentarSolicitudComando comando,
        CancellationToken ct)
    {
        if (comando.SocioId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SOCIO-ID", "El identificador del socio solicitante es obligatorio.");
        }

        if (comando.ProductoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-PRODUCTO-ID", "El identificador del producto de crédito es obligatorio.");
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para recibir solicitudes de crédito.");
        }

        var datosSocio = await _solicitudes.ObtenerDatosSocioParaSolicitud(tx, comando.SocioId, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (datosSocio is null)
        {
            return Error.Funcional("E-CRE-SOCIO-NO-ENCONTRADO", "El socio solicitante indicado no existe.");
        }

        var producto = await _productos.ObtenerPorId(tx, comando.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito indicado no existe.");
        }

        var versionManualId = await _solicitudes.ObtenerVersionManualCreditoVigente(tx, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (!versionManualId.HasValue)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NO-VIGENTE",
                "No existe una versión vigente del manual de crédito para registrar la solicitud.");
        }

        var pctCreditoSocioRes = await _parametrosVigentes.PctMaxCreditoSocio(fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (pctCreditoSocioRes.EsFallo)
        {
            return pctCreditoSocioRes.Error;
        }

        if (pctCreditoSocioRes.Valor is not { } pctMaxCreditoSocio)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorParametroNoVigente,
                "No existe un parámetro PCT_CRED_SOCIO vigente para evaluar el límite de concentración de crédito.");
        }

        var activosTotales = await _solicitudes.ObtenerActivosUltimoBalance(tx, ct).ConfigureAwait(false);
        if (!activosTotales.HasValue || activosTotales.Value.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-ACTIVOS-SIN-BALANCE",
                "No existe un balance contable con activos positivos para evaluar el límite PCT_CRED_SOCIO.");
        }

        var antiguedadMinimaMeses = await ResolverParametroEnteroOpcionalAsync(
            comando.AntiguedadMinimaMeses,
            CodigoParametroAntiguedadMinima,
            fechaOperativa.Value,
            ProductoCredito.AntiguedadMinimaMesesDefecto,
            ct).ConfigureAwait(false);

        var maxCreditosSimultaneos = await ResolverParametroEnteroOpcionalAsync(
            comando.MaxCreditosSimultaneos,
            CodigoParametroMaxCreditosSimultaneos,
            fechaOperativa.Value,
            ProductoCredito.MaxCreditosSimultaneosDefecto,
            ct).ConfigureAwait(false);

        var carteraSocio = await _solicitudes.ObtenerResumenCarteraVigenteSocio(tx, comando.SocioId, ct)
            .ConfigureAwait(false);

        var solicitudId = Guid.CreateVersion7();
        var expedienteId = Guid.CreateVersion7();
        var ubicacionFisica = string.IsNullOrWhiteSpace(comando.UbicacionFisicaExpediente)
            ? $"Expediente solicitud {solicitudId:D}"
            : comando.UbicacionFisicaExpediente.Trim();

        var presentadaRes = SolicitudCredito.Presentar(
            solicitudId,
            expedienteId,
            comando.SocioId,
            datosSocio.EstadoSocio,
            datosSocio.FechaIngreso,
            datosSocio.FechaNacimiento,
            datosSocio.Genero,
            datosSocio.IngresoMensual,
            datosSocio.EsDignatarioVigente,
            producto,
            versionManualId.Value,
            Dinero.DeCentavos(comando.MontoCentavos),
            comando.PlazoMeses,
            comando.Destino,
            Dinero.DeCentavos(comando.CapacidadPagoCentavos),
            ubicacionFisica,
            comando.CantidadGarantes,
            carteraSocio.SaldoCapitalVigente,
            carteraSocio.CantidadCreditosVigentes,
            activosTotales.Value,
            pctMaxCreditoSocio,
            fechaOperativa.Value,
            antiguedadMinimaMeses,
            maxCreditosSimultaneos);

        if (presentadaRes.EsFallo)
        {
            return presentadaRes.Error;
        }

        var presentada = presentadaRes.Valor;
        var solicitud = presentada.Solicitud;
        var expediente = solicitud.Expediente!;

        await _solicitudes.Insertar(tx, solicitud, ct).ConfigureAwait(false);
        await _expedientes.Insertar(tx, expediente, ct).ConfigureAwait(false);

        var documentosPorEntregar = expediente.RequisitosAplicables()
            .Select(static r => new RequisitoDocumentalDto(
                r.RequisitoDocumentalId,
                r.ProductoId,
                r.Documento,
                r.Obligatorio,
                r.AplicaGarante))
            .ToArray();

        var dto = new SolicitudCreditoRecibidaDto(
            solicitud.SolicitudId,
            expediente.ExpedienteCreditoId,
            solicitud.SocioId,
            solicitud.ProductoId,
            solicitud.VersionManualId,
            solicitud.Monto.Centavos,
            solicitud.PlazoMeses,
            solicitud.Destino,
            solicitud.CapacidadPago.Centavos,
            solicitud.PctSobreActivos.Millonesimas,
            solicitud.SocioEsDignatario,
            solicitud.EstadoComoTexto(),
            expediente.UbicacionFisica,
            expediente.EstadoComoTexto(),
            presentada.AlertaConcentracionNoventaPorCiento,
            presentada.MensajeAlertaConcentracion,
            documentosPorEntregar);

        return new SalidaComando<SolicitudCreditoRecibidaDto>(solicitud.SolicitudId.ToString("D"), dto);
    }

    private async Task<int> ResolverParametroEnteroOpcionalAsync(
        int? valorComando,
        string codigoParametro,
        DateOnly fechaOperativa,
        int valorPorDefecto,
        CancellationToken ct)
    {
        if (valorComando.HasValue)
        {
            return valorComando.Value;
        }

        var parametro = await _parametrosVigentes.ObtenerVigente(codigoParametro, fechaOperativa, ct)
            .ConfigureAwait(false);
        if (parametro is not null && parametro.Valor is >= int.MinValue and <= int.MaxValue)
        {
            return (int)parametro.Valor;
        }

        return valorPorDefecto;
    }

    private static Resultado<SolicitudCreditoRecibidaDto> ResolverIdempotenciaSolicitud(
        ComandoProcesado existente,
        PresentarSolicitudComando comando)
    {
        var previo = existente.Como<SolicitudCreditoRecibidaDto>();
        var destinoSolicitado = comando.Destino?.Trim() ?? string.Empty;

        if (previo.SocioId != comando.SocioId
            || previo.ProductoId != comando.ProductoId
            || previo.MontoCentavos != comando.MontoCentavos
            || previo.PlazoMeses != comando.PlazoMeses
            || !string.Equals(previo.Destino, destinoSolicitado, StringComparison.Ordinal)
            || previo.CapacidadPagoCentavos != comando.CapacidadPagoCentavos)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de solicitud de crédito distintos.");
        }

        return previo;
    }

    private sealed class EstrategiaPresentarSolicitud(
        ServicioRecibirSolicitudDeCredito servicio,
        PresentarSolicitudComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<SolicitudCreditoRecibidaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionPresentarSolicitud;

        public string EntidadTabla => TablaSolicitudCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SolicitudCreditoRecibidaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirSolicitudAsync(transaccion, comando, ct);

        public Resultado<SolicitudCreditoRecibidaDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ResolverIdempotenciaSolicitud(existente, comando);
    }
}
