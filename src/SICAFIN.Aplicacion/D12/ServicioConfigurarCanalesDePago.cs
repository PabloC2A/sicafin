using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Aplicacion.D12;

/// <summary>Entrada para una posición dentro del orden de imputación de un canal de pago.</summary>
public sealed record PosicionImputacionEntrada(string Componente, int Orden);

/// <summary>Comando idempotente para configurar un canal de pago y su orden de imputación (<c>CU-D12.3</c>).</summary>
public sealed record ConfigurarCanalPagoComando(
    Guid ComandoId,
    string CodigoCanal,
    Guid ProductoId,
    IReadOnlyList<PosicionImputacionEntrada> OrdenImputacion,
    Guid ResolucionId);

/// <summary>Comando idempotente para validar la autorización escrita y tope de descuento por rol de pagos (<c>SCRUM-65/CA-2</c>).</summary>
public sealed record ValidarDescuentoRolPagosComando(
    Guid ComandoId,
    Guid SocioId,
    Guid? AutorizacionEscritaArchivoId,
    long RemuneracionInformadaCentavos,
    long DescuentoSolicitadoCentavos);

/// <summary>Proyección libre de dominio de una posición de imputación vigente.</summary>
public sealed record PosicionImputacionDto(
    Guid ProductoId,
    Guid CanalId,
    string Componente,
    int Orden);

/// <summary>Proyección libre de dominio del canal configurado para un producto de crédito.</summary>
public sealed record CanalPagoDto(
    Guid CanalId,
    string Codigo,
    Guid ProductoId,
    Guid ResolucionId,
    IReadOnlyList<PosicionImputacionDto> OrdenImputacion);

/// <summary>Proyección libre de dominio de un canal publicado con sus órdenes vigentes por producto.</summary>
public sealed record CanalPagoPublicacionDto(
    Guid CanalId,
    string Codigo,
    IReadOnlyList<PosicionImputacionDto> OrdenImputacion);

/// <summary>Resultado de la validación normativa de descuento por rol de pagos (<c>LOEPS Disp. Gen. Tercera</c>, <c>DEC-66</c>).</summary>
public sealed record ValidacionDescuentoRolPagosDto(
    Guid CanalId,
    Guid SocioId,
    Guid AutorizacionEscritaArchivoId,
    long RemuneracionInformadaCentavos,
    long DescuentoSolicitadoCentavos,
    long DescuentoMaximoPermitidoCentavos,
    long PorcentajeMaximoMillonesimas,
    DateOnly FechaEvaluacion);

/// <summary>
/// Orquestador de <c>CU-D12.3 Configurar canales de pago</c> (<c>SCRUM-65</c>): registra canales de pago
/// y su orden de imputación aprobados por el órgano directivo (<c>DEC-27</c>), publica el orden para los
/// socios y valida autorización escrita y tope <c>PCT_MAX_DESCUENTO_ROL</c> (<c>DEC-66</c>).
/// </summary>
public sealed class ServicioConfigurarCanalesDePago(
    EjecutorComandoIdempotente ejecutor,
    ICanalPagoRepositorio canales,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    ITraductorErrores traductorErrores,
    ISesion sesion)
{
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoConfigurarCanales = "d12.configurar_canales_de_pago";
    public const string CodigoCanalRolPagos = "ROL_PAGOS";
    public const string CodigoParametroMaxDescuentoRol = "PCT_MAX_DESCUENTO_ROL";

    private const string TablaCanalPago = "cre_canal_pago";
    private const string OperacionConfigurarCanal = "D12.ConfigurarCanalPago";
    private const string OperacionValidarDescuentoRol = "D12.ValidarDescuentoRolPagos";

    /// <summary>Configura o actualiza un canal de pago y su orden de imputación por producto (<c>CA-1</c>, <c>CA-3</c>, <c>CA-4</c>).</summary>
    public Task<RespuestaAplicacion<CanalPagoDto>> ConfigurarCanal(
        ConfigurarCanalPagoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<CanalPagoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaConfigurarCanal(this, comando, actorId),
            ct);
    }

    /// <summary>
    /// Valida la autorización escrita del socio y que el descuento por rol de pagos no supere
    /// <c>PCT_MAX_DESCUENTO_ROL</c> sobre la remuneración informada (<c>CA-2</c>, <c>CA-3</c>, <c>CA-4</c>).
    /// </summary>
    public Task<RespuestaAplicacion<ValidacionDescuentoRolPagosDto>> ValidarDescuentoRolPagos(
        ValidarDescuentoRolPagosComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ValidacionDescuentoRolPagosDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaValidarDescuentoRol(this, comando, actorId),
            ct);
    }

    /// <summary>Publica los canales de pago y su orden de imputación vigente para consulta de los socios.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<CanalPagoPublicacionDto>>> ConsultarCanalesPago(
        Guid? productoId = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<CanalPagoPublicacionDto>>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar los canales de pago y su orden de imputación.");
        }

        try
        {
            if (!await canales.ExisteUsuarioActivo(actorId, ct).ConfigureAwait(false))
            {
                return RespuestaAplicacion.Fallo<IReadOnlyList<CanalPagoPublicacionDto>>(
                    "E-SEG-PERMISO-DENEGADO",
                    "Su usuario no se encuentra activo para consultar los canales de pago.");
            }

            var registros = await canales.ListarCanalesConOrden(productoId, ct).ConfigureAwait(false);
            IReadOnlyList<CanalPagoPublicacionDto> resultado =
            [
                .. registros.Select(c => new CanalPagoPublicacionDto(
                    c.CanalId,
                    c.Codigo,
                    [.. c.Ordenes.Select(o => new PosicionImputacionDto(
                        o.ProductoId,
                        o.CanalId,
                        ComponenteATexto(o.Componente),
                        o.Orden))]))
            ];

            return RespuestaAplicacion.Exito(resultado);
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<IReadOnlyList<CanalPagoPublicacionDto>>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    private RespuestaAplicacion<T>? ValidarSesionYComando<T>(Guid comandoId, out Guid actorId)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-SEG-SESION",
                "Debe iniciar sesión para configurar o validar canales de pago.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-COM-COMANDO-ID",
                "Ingrese un identificador de comando UUIDv7 válido.");
        }

        actorId = usuarioId;
        return null;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var permisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!permisos.Roles.Contains(RolPermitido, StringComparer.Ordinal) ||
            !permisos.Permisos.Contains(PermisoConfigurarCanales, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para configurar canales de pago.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CanalPagoDto>>> PersistirConfiguracionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ConfigurarCanalPagoComando comando,
        CancellationToken ct)
    {
        var codigoNormalizado = NormalizarCodigo(comando.CodigoCanal);
        var validacionCanal = CanalPago.Crear(Guid.CreateVersion7(), codigoNormalizado);
        if (validacionCanal.EsFallo)
        {
            return validacionCanal.Error;
        }

        if (comando.ResolucionId == Guid.Empty ||
            !await canales.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La configuración del canal de pago requiere una resolución aprobada con cuórum y materia CREDITO o REGLAMENTO del Órgano directivo en sesión no informativa.");
        }

        if (comando.ProductoId == Guid.Empty ||
            !await canales.ExisteProductoCredito(tx, comando.ProductoId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ENCONTRADO",
                "El producto de crédito indicado no existe.");
        }

        var normalizacionOrden = NormalizarYValidarOrden(comando.OrdenImputacion);
        if (normalizacionOrden.EsFallo)
        {
            return normalizacionOrden.Error;
        }

        if (string.Equals(codigoNormalizado, CodigoCanalRolPagos, StringComparison.Ordinal))
        {
            var vigenciaTope = await ObtenerTasaMaximaDescuentoRolAsync(tx, ct).ConfigureAwait(false);
            if (vigenciaTope.EsFallo)
            {
                return vigenciaTope.Error;
            }
        }

        var canal = await canales.ObtenerPorCodigo(tx, codigoNormalizado, ct).ConfigureAwait(false);
        if (canal is null)
        {
            canal = CanalPago.Crear(Guid.CreateVersion7(), codigoNormalizado).Valor;
            await canales.InsertarCanal(tx, canal, ct).ConfigureAwait(false);
        }

        var ordenesDominio = new List<OrdenImputacion>(normalizacionOrden.Valor.Count);
        foreach (var (componente, orden) in normalizacionOrden.Valor)
        {
            var creacion = OrdenImputacion.Crear(comando.ProductoId, canal.CanalId, componente, orden);
            if (creacion.EsFallo)
            {
                return creacion.Error;
            }

            ordenesDominio.Add(creacion.Valor);
        }

        await canales.GuardarOrdenImputacion(tx, ordenesDominio, ct).ConfigureAwait(false);

        var dto = new CanalPagoDto(
            canal.CanalId,
            canal.Codigo,
            comando.ProductoId,
            comando.ResolucionId,
            [.. ordenesDominio
                .OrderBy(static o => o.Orden)
                .Select(o => new PosicionImputacionDto(
                    o.ProductoId,
                    o.CanalId,
                    ComponenteATexto(o.Componente),
                    o.Orden))]);

        return new SalidaComando<CanalPagoDto>(canal.CanalId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<ValidacionDescuentoRolPagosDto>>> PersistirValidacionDescuentoRolAsync(
        ITransaccionUnidadDeTrabajo tx,
        ValidarDescuentoRolPagosComando comando,
        CancellationToken ct)
    {
        if (comando.AutorizacionEscritaArchivoId is not { } archivoId || archivoId == Guid.Empty ||
            !await canales.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-ROL-AUTORIZACION-REQUERIDA",
                "El cobro por rol de pagos exige la autorización escrita vigente del socio registrada en el archivo digital.");
        }

        if (comando.SocioId == Guid.Empty ||
            !await canales.ExisteSocioActivo(tx, comando.SocioId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "El socio indicado no existe o no se encuentra activo.");
        }

        if (comando.RemuneracionInformadaCentavos <= 0 || comando.DescuentoSolicitadoCentavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-ROL-MONTO-INVALIDO",
                "La remuneración informada y el descuento solicitado deben ser mayores a cero.");
        }

        var canal = await canales.ObtenerPorCodigo(tx, CodigoCanalRolPagos, ct).ConfigureAwait(false);
        if (canal is null)
        {
            return Error.Funcional(
                "E-CRE-CANAL-NO-CONFIGURADO",
                "El canal de pago ROL_PAGOS debe estar configurado antes de validar descuentos por rol de pagos.");
        }

        var parametroVigente = await ObtenerTasaMaximaDescuentoRolAsync(tx, ct).ConfigureAwait(false);
        if (parametroVigente.EsFallo)
        {
            return parametroVigente.Error;
        }

        var (tasaMaxima, fechaEvaluacion) = parametroVigente.Valor;
        var remuneracion = Dinero.DeCentavos(comando.RemuneracionInformadaCentavos);
        var descuentoMaximo = remuneracion.AplicarTasa(tasaMaxima);

        if (comando.DescuentoSolicitadoCentavos > descuentoMaximo.Centavos)
        {
            return Error.Funcional(
                "E-CRE-ROL-TOPE-DESCUENTO",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"El descuento solicitado supera el tope normativo vigente de {tasaMaxima} sobre la remuneración informada (máximo permitido: USD {descuentoMaximo})."));
        }

        var dto = new ValidacionDescuentoRolPagosDto(
            canal.CanalId,
            comando.SocioId,
            archivoId,
            comando.RemuneracionInformadaCentavos,
            comando.DescuentoSolicitadoCentavos,
            descuentoMaximo.Centavos,
            tasaMaxima.Millonesimas,
            fechaEvaluacion);

        return new SalidaComando<ValidacionDescuentoRolPagosDto>(canal.CanalId.ToString("D"), dto);
    }

    private async Task<Resultado<(Tasa TasaMaxima, DateOnly Fecha)>> ObtenerTasaMaximaDescuentoRolAsync(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct)
    {
        var fechaOperativa = await canales.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para consultar el parámetro PCT_MAX_DESCUENTO_ROL.");
        }

        var vigente = await parametros.ObtenerVigente(CodigoParametroMaxDescuentoRol, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (vigente is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe un parámetro normativo vigente para PCT_MAX_DESCUENTO_ROL en la fecha operativa.");
        }

        return vigente.Unidad switch
        {
            "PORCENTAJE_CENTESIMAS" => (Tasa.DeCentesimasDePorcentaje(vigente.Valor), fechaOperativa.Value),
            "MILLONESIMAS" => (Tasa.DeMillonesimas(vigente.Valor), fechaOperativa.Value),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"La unidad '{vigente.Unidad}' de PCT_MAX_DESCUENTO_ROL no es compatible con un porcentaje."),
        };
    }

    private static Resultado<IReadOnlyList<(ComponentePago Componente, int Orden)>> NormalizarYValidarOrden(
        IReadOnlyList<PosicionImputacionEntrada>? entradas)
    {
        if (entradas is null || entradas.Count != 3)
        {
            return Error.Funcional(
                "E-CRE-IMPUTACION-INVALIDA",
                "El orden de imputación debe definir exactamente las tres posiciones: MORA, INTERES y CAPITAL.");
        }

        var mapa = new Dictionary<ComponentePago, int>();
        var ordenesUsados = new HashSet<int>();
        foreach (var entrada in entradas)
        {
            if (entrada is null || !TryParsearComponente(entrada.Componente, out var componente))
            {
                return Error.Funcional(
                    "E-CRE-IMPUTACION-INVALIDA",
                    "Solo se admiten los componentes MORA, INTERES y CAPITAL en el orden de imputación.");
            }

            if (entrada.Orden < 0)
            {
                return Error.Funcional(
                    "E-CRE-CANAL-002",
                    "La posición de imputación no puede ser negativa.");
            }

            if (!mapa.TryAdd(componente, entrada.Orden))
            {
                return Error.Funcional(
                    "E-CRE-IMPUTACION-INVALIDA",
                    "No se permite repetir un componente dentro del orden de imputación.");
            }

            if (!ordenesUsados.Add(entrada.Orden))
            {
                return Error.Funcional(
                    "E-CRE-IMPUTACION-INVALIDA",
                    "Cada componente del orden de imputación debe tener una posición distinta.");
            }
        }

        if (mapa.Count != 3)
        {
            return Error.Funcional(
                "E-CRE-IMPUTACION-INVALIDA",
                "El orden de imputación debe incluir MORA, INTERES y CAPITAL.");
        }

        var ordenCapital = mapa[ComponentePago.Capital];
        if (ordenCapital <= mapa[ComponentePago.Mora] || ordenCapital <= mapa[ComponentePago.Interes])
        {
            return Error.Funcional(
                "E-CRE-IMPUTACION-PRELACION",
                "Conforme al Art. 1611 del Código Civil (DEC-27), los intereses (MORA e INTERES) deben imputarse antes que el CAPITAL.");
        }

        IReadOnlyList<(ComponentePago Componente, int Orden)> ordenado =
        [
            .. mapa.OrderBy(static kv => kv.Value).Select(static kv => (kv.Key, kv.Value))
        ];
        return Resultado<IReadOnlyList<(ComponentePago Componente, int Orden)>>.Exito(ordenado);
    }

    private static string NormalizarCodigo(string? codigo) =>
        (codigo ?? string.Empty).Trim().ToUpperInvariant();

    private static bool TryParsearComponente(string? texto, out ComponentePago componente)
    {
        switch ((texto ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "MORA":
                componente = ComponentePago.Mora;
                return true;
            case "INTERES":
                componente = ComponentePago.Interes;
                return true;
            case "CAPITAL":
                componente = ComponentePago.Capital;
                return true;
            default:
                componente = default;
                return false;
        }
    }

    private static string ComponenteATexto(ComponentePago componente) => componente switch
    {
        ComponentePago.Mora => "MORA",
        ComponentePago.Interes => "INTERES",
        ComponentePago.Capital => "CAPITAL",
        _ => throw new ArgumentOutOfRangeException(nameof(componente), componente, "Componente de pago no soportado."),
    };

    private sealed class EstrategiaConfigurarCanal(
        ServicioConfigurarCanalesDePago servicio,
        ConfigurarCanalPagoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CanalPagoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionConfigurarCanal;

        public string EntidadTabla => TablaCanalPago;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CanalPagoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirConfiguracionAsync(transaccion, comando, ct);

        public Resultado<CanalPagoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<CanalPagoDto>();
            var codigoEsperado = NormalizarCodigo(comando.CodigoCanal);

            if (!string.Equals(guardado.Codigo, codigoEsperado, StringComparison.Ordinal) ||
                guardado.ProductoId != comando.ProductoId ||
                guardado.ResolucionId != comando.ResolucionId ||
                !OrdenesCoinciden(guardado.OrdenImputacion, comando.OrdenImputacion))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }

        private static bool OrdenesCoinciden(
            IReadOnlyList<PosicionImputacionDto> guardadas,
            IReadOnlyList<PosicionImputacionEntrada>? entrantes)
        {
            if (entrantes is null || guardadas.Count != entrantes.Count)
            {
                return false;
            }

            var mapaGuardadas = guardadas.ToDictionary(
                static p => p.Componente,
                static p => p.Orden,
                StringComparer.Ordinal);

            foreach (var entrada in entrantes)
            {
                if (entrada is null || !TryParsearComponente(entrada.Componente, out var comp))
                {
                    return false;
                }

                var texto = ComponenteATexto(comp);
                if (!mapaGuardadas.TryGetValue(texto, out var ordenGuardado) || ordenGuardado != entrada.Orden)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private sealed class EstrategiaValidarDescuentoRol(
        ServicioConfigurarCanalesDePago servicio,
        ValidarDescuentoRolPagosComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ValidacionDescuentoRolPagosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionValidarDescuentoRol;

        public string EntidadTabla => TablaCanalPago;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ValidacionDescuentoRolPagosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirValidacionDescuentoRolAsync(transaccion, comando, ct);

        public Resultado<ValidacionDescuentoRolPagosDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ValidacionDescuentoRolPagosDto>();

            if (guardado.SocioId != comando.SocioId ||
                guardado.AutorizacionEscritaArchivoId != comando.AutorizacionEscritaArchivoId ||
                guardado.RemuneracionInformadaCentavos != comando.RemuneracionInformadaCentavos ||
                guardado.DescuentoSolicitadoCentavos != comando.DescuentoSolicitadoCentavos)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }
}
