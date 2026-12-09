using System.Globalization;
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


namespace SICAFIN.Aplicacion.D5;

/// <summary>Garante solidario propuesto al conceder un crédito (<c>SCRUM-72 / CU-D5.5</c>).</summary>
public sealed record GaranteCreditoEntrada(
    Guid SocioGaranteId,
    long PctBloqueoMillonesimas);

/// <summary>Garante persistido en <c>cre_garante_credito</c> (<c>SCRUM-72 / CU-D5.5</c>).</summary>
public sealed record GaranteCreditoDto(
    Guid GaranteId,
    Guid SocioGaranteId,
    long PctBloqueoMillonesimas);

/// <summary>Cuota individual proyectada en la tabla de amortización (<c>cre_cuota_credito</c>).</summary>
public sealed record CuotaCreditoDto(
    Guid CuotaId,
    int Numero,
    DateOnly Vencimiento,
    int DiasPeriodo,
    long CapitalCentavos,
    long InteresCentavos,
    long TotalCuotaCentavos,
    long SaldoCapitalDespuesCentavos,
    string Estado);

/// <summary>Comando idempotente para formalizar y conceder un crédito aprobado (<c>SCRUM-72 / CU-D5.5</c>).</summary>
public sealed record ConcederCreditoComando(
    Guid ComandoId,
    Guid SolicitudId,
    string MetodoAmortizacion,
    string NumeroPagare,
    string CustodioPagare,
    string ParroquiaDestinoId,
    string? NumeroOperacion = null,
    string? TipoTitulo = null,
    Guid? ArchivoPagareId = null,
    DateOnly? FechaPrimerVencimiento = null,
    long CargosInicialesCentavos = 0,
    string? DestinoFinanciero = null,
    string? ActividadDestino = null,
    string? PeriodicidadPago = null,
    string? TipoOrigen = null,
    string? OrigenOperacion = null,
    string? TipoOperacion = null,
    string? CondicionMujerEmprendedora = null,
    string? ClaseGarantia = null,
    string? CausalVinculacion = null,
    IReadOnlyList<GaranteCreditoEntrada>? Garantes = null);

/// <summary>Proyección consolidada del crédito concedido, su tabla y su pagaré en custodia (<c>SCRUM-72 / CU-D5.5</c>).</summary>
public sealed record CreditoConcedidoDto(
    Guid CreditoId,
    Guid SolicitudId,
    Guid SocioId,
    Guid ProductoId,
    string NumeroOperacion,
    long MontoCentavos,
    long RetencionEncajeCentavos,
    long CargosInicialesCentavos,
    long FlujoNetoEntregadoCentavos,
    int NumeroCuotas,
    string MetodoAmortizacion,
    int BaseDiasAnio,
    long TasaNominalAnualMillonesimas,
    long TasaEfectivaAnualMillonesimas,
    long TasaMaximaSegmentoVigenteMillonesimas,
    DateOnly FechaConcesion,
    DateOnly FechaVencimiento,
    string Estado,
    string EstadoCartera,
    Guid TituloId,
    string TipoTitulo,
    string NumeroPagare,
    string CustodioPagare,
    DateOnly FechaSuscripcionPagare,
    Guid? ArchivoPagareId,
    IReadOnlyList<CuotaCreditoDto> TablaAmortizacion,
    IReadOnlyList<GaranteCreditoDto> Garantes,
    string CondicionesSocio);

/// <summary>
/// Caso de uso <c>CU-D5.5 Conceder crédito</c> (<c>SCRUM-72</c>):
/// formaliza una solicitud <c>APROBADA</c> tomando la tasa del manual aprobado dentro de la máxima del
/// segmento, lee <c>BASE_DIAS_ANIO</c> vigente vía <see cref="IParametrosVigentes.BaseDiasAnio"/>,
/// genera la tabla de amortización (<c>FRANCES</c> o <c>ALEMAN</c>; nunca flat) cerrando el saldo en cero,
/// calcula la TIE anualizada descontando encaje y cargos iniciales, registra el crédito en estado
/// <c>CONCEDIDO</c> sin desembolsar y deja su pagaré en custodia con idempotencia y bitácora encadenada.
/// </summary>
public sealed class ServicioConcederCredito(
    EjecutorComandoIdempotente ejecutor,
    ISolicitudCreditoRepositorio solicitudes,
    ICreditoRepositorio creditos,
    IProductoCreditoRepositorio productos,
    ISegmentoCreditoRepositorio segmentos,
    IManualCreditoRepositorio manualesCredito,
    IParametrosVigentes parametrosVigentes,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesionesUsuario,
    ISesion sesion)
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D5.5</c>.</summary>
    public const string PermisoConcederCredito = "d5.conceder_credito";

    private const string OperacionConceder = "D5.ConcederCredito";
    private const string TablaCredito = "cre_credito";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolAuditor = "AUDITOR";

    private readonly EjecutorComandoIdempotente _ejecutor =
        ejecutor ?? throw new ArgumentNullException(nameof(ejecutor));

    private readonly ISolicitudCreditoRepositorio _solicitudes =
        solicitudes ?? throw new ArgumentNullException(nameof(solicitudes));

    private readonly ICreditoRepositorio _creditos =
        creditos ?? throw new ArgumentNullException(nameof(creditos));

    private readonly IProductoCreditoRepositorio _productos =
        productos ?? throw new ArgumentNullException(nameof(productos));

    private readonly ISegmentoCreditoRepositorio _segmentos =
        segmentos ?? throw new ArgumentNullException(nameof(segmentos));

    private readonly IManualCreditoRepositorio _manualesCredito =
        manualesCredito ?? throw new ArgumentNullException(nameof(manualesCredito));

    private readonly IParametrosVigentes _parametrosVigentes =
        parametrosVigentes ?? throw new ArgumentNullException(nameof(parametrosVigentes));

    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));

    private readonly ISesionUsuarioRepositorio _sesionesUsuario =
        sesionesUsuario ?? throw new ArgumentNullException(nameof(sesionesUsuario));

    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));

    /// <summary>
    /// Concede el crédito aprobado devolviendo <see cref="RespuestaAplicacion{T}"/> para la frontera gRPC
    /// (<c>ServicioConcederCredito.conceder</c>; <c>SCRUM-72 / CU-D5.5</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<CreditoConcedidoDto>> ConcederParaServicio(
        ConcederCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CreditoConcedidoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var estrategia = new EstrategiaConcederCredito(this, comando, actor.Valor);
        return await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Concede el crédito aprobado devolviendo <see cref="Resultado{T}"/>
    /// (<c>ServicioConcederCredito.conceder</c>; <c>SCRUM-72 / CU-D5.5</c>).
    /// </summary>
    public async Task<Resultado<CreditoConcedidoDto>> Conceder(
        ConcederCreditoComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await ConcederParaServicio(comando, ct).ConfigureAwait(false);
        return respuesta.Exito
            ? respuesta.Datos!
            : respuesta.Error.EsTecnico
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
                "Debe iniciar sesión con un usuario válido para conceder créditos.");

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
                "El usuario de la sesión no se encuentra activo para conceder créditos.");
        }

        var rolesYPermisos = await _sesionesUsuario.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede conceder créditos.");
        }

        if (!rolesYPermisos.Roles.Contains(RolOficialCredito, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoConcederCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Oficial de crédito vigente con el permiso d5.conceder_credito puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CreditoConcedidoDto>>> PersistirConcesionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ConcederCreditoComando comando,
        CancellationToken ct)
    {
        if (comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ID",
                "El identificador de la solicitud de crédito es obligatorio.");
        }

        var metodoRes = FabricaMetodoAmortizacion.ParsearMetodo(comando.MetodoAmortizacion);
        if (metodoRes.EsFallo)
        {
            return metodoRes.Error;
        }

        var metodoImplRes = FabricaMetodoAmortizacion.Crear(metodoRes.Valor);
        if (metodoImplRes.EsFallo)
        {
            return metodoImplRes.Error;
        }

        var tipoTituloRes = TituloCredito.ParsearTipo(comando.TipoTitulo);
        if (tipoTituloRes.EsFallo)
        {
            return tipoTituloRes.Error;
        }

        var tipoOrigenRes = Dominio.Credito.Credito.ParsearTipoOrigen(comando.TipoOrigen);
        if (tipoOrigenRes.EsFallo)
        {
            return tipoOrigenRes.Error;
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para conceder el crédito.");
        }

        var baseDiasRes = await _parametrosVigentes.BaseDiasAnio(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (baseDiasRes.EsFallo)
        {
            return baseDiasRes.Error;
        }

        if (baseDiasRes.Valor is not { } baseDiasAnio || baseDiasAnio <= 0)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe el parámetro normativo BASE_DIAS_ANIO vigente para la fecha operativa.");
        }

        var solicitud = await _solicitudes.ObtenerPorId(tx, comando.SolicitudId, ct).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de crédito indicada no existe.");
        }

        if (await _creditos.ExisteCreditoParaSolicitud(tx, solicitud.SolicitudId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-CREDITO-YA-CONCEDIDO",
                "La solicitud de crédito ya cuenta con una operación concedida.");
        }

        var producto = await _productos.ObtenerPorId(tx, solicitud.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ENCONTRADO",
                "El producto de crédito asociado a la solicitud no existe.");
        }

        var segmento = await _segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
        if (segmento is null)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-NO-ENCONTRADO",
                "El segmento regulatorio del producto de crédito no existe.");
        }

        var tasaMaximaSegmento = segmento.TasaMaximaVigente(fechaOperativa.Value);
        if (tasaMaximaSegmento is null)
        {
            return Error.Funcional(
                "E-CRE-TASA-MAXIMA-NO-VIGENTE",
                $"El segmento de crédito '{segmento.Codigo}' no registra una tasa efectiva máxima vigente en la fecha {fechaOperativa.Value:yyyy-MM-dd}.");
        }

        var manual = await _manualesCredito.ObtenerManualCredito(tx, ct).ConfigureAwait(false);
        if (manual is null)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NO-VIGENTE",
                "No existe un manual de crédito aprobado para obtener la tasa aplicable.");
        }

        var parroquiaLimpia = (comando.ParroquiaDestinoId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(parroquiaLimpia)
            || !await _creditos.ExisteParroquia(tx, parroquiaLimpia, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-PARROQUIA-DESTINO",
                "La parroquia de destino indicada no existe en el catálogo territorial.");
        }

        if (comando.ArchivoPagareId is { } archivoId
            && (archivoId == Guid.Empty
                || !await _creditos.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false)))
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-NO-ENCONTRADO",
                "El archivo digital del pagaré indicado no existe.");
        }

        var garantesEntrada = comando.Garantes ?? [];
        if (garantesEntrada.Count > 0)
        {
            var idsGarantes = garantesEntrada.Select(static g => g.SocioGaranteId).ToArray();
            if (idsGarantes.Any(static id => id == Guid.Empty)
                || !await _creditos.ExistenSociosActivos(tx, idsGarantes, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CRE-GARANTE-INACTIVO",
                    "Todos los garantes solidarios deben corresponder a socios activos registrados.");
            }
        }

        var creditoId = Guid.CreateVersion7();
        var numeroOperacion = string.IsNullOrWhiteSpace(comando.NumeroOperacion)
            ? $"OP-{fechaOperativa.Value:yyyyMMdd}-{creditoId.ToString("N")[..12].ToUpperInvariant()}"
            : comando.NumeroOperacion.Trim();

        if (await _creditos.ExisteNumeroOperacion(tx, numeroOperacion, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-NUMERO-OPERACION-DUPLICADO",
                "Ya existe un crédito registrado con ese número de operación.");
        }

        var datosGarantes = garantesEntrada
            .Select(static g => new DatosGaranteConcesion(g.SocioGaranteId, Tasa.DeMillonesimas(g.PctBloqueoMillonesimas)))
            .ToArray();

        var creditoRes = Dominio.Credito.Credito.Conceder(
            creditoId,
            numeroOperacion,
            solicitud,
            producto,
            segmento,
            manual,
            metodoImplRes.Valor,
            baseDiasAnio,
            fechaOperativa.Value,
            tipoTituloRes.Valor,
            comando.NumeroPagare,
            comando.CustodioPagare,
            parroquiaLimpia,
            comando.ArchivoPagareId,
            comando.FechaPrimerVencimiento,
            Dinero.DeCentavos(comando.CargosInicialesCentavos),
            comando.PeriodicidadPago ?? "MENSUAL",
            tipoOrigenRes.Valor,
            financiamientoId: null,
            comando.OrigenOperacion ?? "PROPIO",
            comando.TipoOperacion ?? "CREDITO",
            comando.CondicionMujerEmprendedora ?? "NA",
            comando.DestinoFinanciero,
            comando.ActividadDestino,
            comando.ClaseGarantia ?? "GQ",
            comando.CausalVinculacion,
            datosGarantes);

        if (creditoRes.EsFallo)
        {
            return creditoRes.Error;
        }

        var credito = creditoRes.Valor;
        await _creditos.Insertar(tx, credito, ct).ConfigureAwait(false);

        var retencionEncajeCentavos = credito.Monto.AplicarTasa(producto.PctEncaje).Centavos;
        var flujoNetoCentavos = credito.Monto.Centavos - retencionEncajeCentavos - comando.CargosInicialesCentavos;
        var metodoTexto = FabricaMetodoAmortizacion.MetodoComoTexto(metodoRes.Valor);
        var condiciones = string.Create(
            CultureInfo.InvariantCulture,
            $"Crédito {credito.NumeroOperacion} CONCEDIDO ({metodoTexto}) por USD {credito.Monto.ADolares():N2} a {credito.NumeroCuotas} cuotas; tasa nominal {credito.TasaNominalAnual}, tasa efectiva anual (TIE) {credito.TasaEfectivaAnual}, base {baseDiasAnio} días; pagaré {credito.TituloEnCustodia.Numero} en custodia de {credito.TituloEnCustodia.Custodio}; sin desembolsar.");

        var dto = new CreditoConcedidoDto(
            credito.CreditoId,
            credito.SolicitudId,
            credito.SocioId,
            credito.ProductoId,
            credito.NumeroOperacion,
            credito.Monto.Centavos,
            retencionEncajeCentavos,
            comando.CargosInicialesCentavos,
            flujoNetoCentavos,
            credito.NumeroCuotas,
            metodoTexto,
            baseDiasAnio,
            credito.TasaNominalAnual.Millonesimas,
            credito.TasaEfectivaAnual.Millonesimas,
            tasaMaximaSegmento.Value.Millonesimas,
            credito.FechaConcesion,
            credito.FechaVencimiento,
            credito.EstadoComoTexto(),
            credito.EstadoCarteraComoTexto(),
            credito.TituloEnCustodia.TituloId,
            credito.TituloEnCustodia.TipoComoTexto(),
            credito.TituloEnCustodia.Numero,
            credito.TituloEnCustodia.Custodio,
            credito.TituloEnCustodia.FechaSuscripcion,
            credito.TituloEnCustodia.ArchivoId,
            credito.Cuotas.Select(static c => new CuotaCreditoDto(
                c.CuotaId,
                c.Numero,
                c.Vencimiento,
                c.DiasPeriodo,
                c.Capital.Centavos,
                c.Interes.Centavos,
                c.TotalCuota.Centavos,
                c.SaldoCapitalDespues.Centavos,
                c.EstadoComoTexto())).ToArray(),
            credito.Garantes.Select(static g => new GaranteCreditoDto(
                g.GaranteId,
                g.SocioGaranteId,
                g.PctBloqueo.Millonesimas)).ToArray(),
            condiciones);

        return new SalidaComando<CreditoConcedidoDto>(credito.CreditoId.ToString("D"), dto);
    }

    private static Resultado<CreditoConcedidoDto> ResolverIdempotencia(
        ComandoProcesado existente,
        ConcederCreditoComando comando)
    {
        var previo = existente.Como<CreditoConcedidoDto>();
        var metodoActual = comando.MetodoAmortizacion?.Trim() ?? string.Empty;
        var pagareActual = comando.NumeroPagare?.Trim() ?? string.Empty;

        if (previo.SolicitudId != comando.SolicitudId
            || !string.Equals(previo.MetodoAmortizacion, metodoActual, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(previo.NumeroPagare, pagareActual, StringComparison.Ordinal)
            || previo.CargosInicialesCentavos != comando.CargosInicialesCentavos)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de concesión distintos.");
        }

        return previo;
    }

    private sealed class EstrategiaConcederCredito(
        ServicioConcederCredito servicio,
        ConcederCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CreditoConcedidoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionConceder;

        public string EntidadTabla => TablaCredito;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CreditoConcedidoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirConcesionAsync(transaccion, comando, ct);

        public Resultado<CreditoConcedidoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            ServicioConcederCredito.ResolverIdempotencia(existente, comando);
    }
}
