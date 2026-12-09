using System.Globalization;
using SICAFIN.Dominio.Ahorro;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Credito;

/// <summary>Canales permitidos para ejecutar el desembolso de un crédito (<c>SCRUM-73 / CU-D5.6</c>).</summary>
public enum CanalDesembolsoCredito
{
    /// <summary>Acreditación directa del neto en la cuenta de ahorro a la vista del socio.</summary>
    CuentaAhorro,

    /// <summary>Orden de pago no en efectivo desde cuenta institucional ante umbral RESU (<c>DEC-76</c>).</summary>
    OrdenPagoNoEfectivo,

    /// <summary>Entrega en efectivo por caja con turno abierto (<c>R-01</c>) y control PLA (<c>EFECTIVO_MAXIMO</c>).</summary>
    Efectivo,
}

/// <summary>
/// Registro de desembolso vinculado a un crédito vigente (<c>cre_desembolso</c>; <c>SCRUM-73 / CU-D5.6</c>).
/// </summary>
public sealed class DesembolsoCredito
{
    private DesembolsoCredito(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero valorRetenidoReserva,
        Dinero montoAdicionalNovacion,
        Dinero otrosDescuentos,
        Dinero valorNeto,
        DateOnly fecha)
    {
        DesembolsoId = desembolsoId;
        CreditoId = creditoId;
        TransaccionId = transaccionId;
        CuentaAhorroId = cuentaAhorroId;
        ValorBruto = valorBruto;
        PctRetencionReserva = pctRetencionReserva;
        ValorRetenidoReserva = valorRetenidoReserva;
        MontoAdicionalNovacion = montoAdicionalNovacion;
        OtrosDescuentos = otrosDescuentos;
        ValorNeto = valorNeto;
        Fecha = fecha;
    }

    public Guid DesembolsoId { get; }
    public Guid CreditoId { get; }
    public Guid TransaccionId { get; }
    public Guid CuentaAhorroId { get; }
    public Dinero ValorBruto { get; }
    public Tasa PctRetencionReserva { get; }
    public Dinero ValorRetenidoReserva { get; }
    public Dinero MontoAdicionalNovacion { get; }
    public Dinero OtrosDescuentos { get; }
    public Dinero ValorNeto { get; }
    public DateOnly Fecha { get; }

    /// <summary>Crea y valida un registro de desembolso para <c>cre_desembolso</c>.</summary>
    public static Resultado<DesembolsoCredito> Crear(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero otrosDescuentos,
        Dinero montoAdicionalNovacion,
        DateOnly fecha)
    {
        if (desembolsoId == Guid.Empty || creditoId == Guid.Empty || transaccionId == Guid.Empty || cuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-DESEMBOLSO-ID",
                "El desembolso requiere identificadores válidos de desembolso, crédito, transacción y cuenta.");
        }

        if (valorBruto.Centavos <= 0)
        {
            return Error.Funcional("E-CRE-MONTO-INVALIDO", "El valor bruto del desembolso debe ser mayor que cero.");
        }

        if (pctRetencionReserva.Millonesimas < 0 || pctRetencionReserva.Millonesimas > 1_000_000L)
        {
            return Error.Funcional("E-CRE-ENCAJE-INVALIDO", "El porcentaje de retención de encaje debe estar entre 0 % y 100 %.");
        }

        if (otrosDescuentos.Centavos < 0 || montoAdicionalNovacion.Centavos < 0)
        {
            return Error.Funcional("E-CRE-DESCUENTOS-INVALIDOS", "Los descuentos y montos adicionales no pueden ser negativos.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-CRE-FECHA-DESEMBOLSO", "La fecha operativa del desembolso es obligatoria.");
        }

        var valorRetenido = valorBruto.AplicarTasa(pctRetencionReserva);
        var netoCentavos = valorBruto.Centavos - valorRetenido.Centavos - otrosDescuentos.Centavos + montoAdicionalNovacion.Centavos;
        if (netoCentavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-NETO-INVALIDO",
                "El valor neto a desembolsar debe ser mayor que cero después de retenciones y descuentos.");
        }

        return new DesembolsoCredito(
            desembolsoId,
            creditoId,
            transaccionId,
            cuentaAhorroId,
            valorBruto,
            pctRetencionReserva,
            valorRetenido,
            montoAdicionalNovacion,
            otrosDescuentos,
            Dinero.DeCentavos(netoCentavos),
            fecha);
    }

    /// <summary>Reconstruye un desembolso desde persistencia confiable.</summary>
    public static DesembolsoCredito Reconstruir(
        Guid desembolsoId,
        Guid creditoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        Dinero valorBruto,
        Tasa pctRetencionReserva,
        Dinero valorRetenidoReserva,
        Dinero montoAdicionalNovacion,
        Dinero otrosDescuentos,
        Dinero valorNeto,
        DateOnly fecha) =>
        new(
            desembolsoId,
            creditoId,
            transaccionId,
            cuentaAhorroId,
            valorBruto,
            pctRetencionReserva,
            valorRetenidoReserva,
            montoAdicionalNovacion,
            otrosDescuentos,
            valorNeto,
            fecha);
}

/// <summary>Estados permitidos por <c>cre_credito.estado</c> (<c>ES-05</c>).</summary>
public enum EstadoCredito
{
    Concedido,
    Vigente,
    Cancelado,
    Castigado,
}

/// <summary>Estados de cartera permitidos por <c>cre_credito.estado_cartera</c>.</summary>
public enum EstadoCarteraCredito
{
    PorVencer,
    NoDevenga,
    Vencida,
    Castigada,
}

/// <summary>Tipos de origen permitidos por <c>cre_credito.tipo_origen</c>.</summary>
public enum TipoOrigenCredito
{
    Nueva,
    Novacion,
    Refinanciamiento,
    Reestructuracion,
}

/// <summary>Tipos de título valor permitidos por <c>cre_titulo_credito.tipo</c>.</summary>
public enum TipoTituloCredito
{
    Pagare,
    Letra,
}

/// <summary>
/// Título valor en custodia vinculado al crédito concedido (<c>cre_titulo_credito</c>; <c>SCRUM-72 / CU-D5.5</c>).
/// </summary>
public sealed class TituloCredito
{
    public const int LongitudMaximaTexto = 200;

    private TituloCredito(
        Guid tituloId,
        Guid creditoId,
        TipoTituloCredito tipo,
        string numero,
        DateOnly fechaSuscripcion,
        string custodio,
        Guid? archivoId,
        DateOnly? fechaDevolucion)
    {
        TituloId = tituloId;
        CreditoId = creditoId;
        Tipo = tipo;
        Numero = numero;
        FechaSuscripcion = fechaSuscripcion;
        Custodio = custodio;
        ArchivoId = archivoId;
        FechaDevolucion = fechaDevolucion;
    }

    public Guid TituloId { get; }
    public Guid CreditoId { get; }
    public TipoTituloCredito Tipo { get; }
    public string Numero { get; }
    public DateOnly FechaSuscripcion { get; }
    public string Custodio { get; }
    public Guid? ArchivoId { get; }
    public DateOnly? FechaDevolucion { get; }

    /// <summary>Crea y valida un título valor en custodia sin fecha de devolución.</summary>
    public static Resultado<TituloCredito> Crear(
        Guid tituloId,
        Guid creditoId,
        TipoTituloCredito tipo,
        string numero,
        DateOnly fechaSuscripcion,
        string custodio,
        Guid? archivoId = null)
    {
        if (tituloId == Guid.Empty || creditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-TITULO-ID", "El título de crédito requiere identificadores válidos.");
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional("E-CRE-TITULO-TIPO", "El tipo de título de crédito debe ser PAGARE o LETRA.");
        }

        var numeroLimpio = (numero ?? string.Empty).Trim();
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-PAGARE-NUMERO",
                $"El número del pagaré es obligatorio y no debe superar {LongitudMaximaTexto} caracteres.");
        }

        if (fechaSuscripcion == default)
        {
            return Error.Funcional("E-CRE-PAGARE-FECHA", "La fecha de suscripción del pagaré es obligatoria.");
        }

        var custodioLimpio = (custodio ?? string.Empty).Trim();
        if (custodioLimpio.Length == 0 || custodioLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-PAGARE-CUSTODIO",
                $"El custodio del pagaré es obligatorio y no debe superar {LongitudMaximaTexto} caracteres.");
        }

        if (archivoId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del archivo del pagaré no es válido.");
        }

        return new TituloCredito(
            tituloId,
            creditoId,
            tipo,
            numeroLimpio,
            fechaSuscripcion,
            custodioLimpio,
            archivoId,
            fechaDevolucion: null);
    }

    /// <summary>Reconstruye un título valor desde persistencia confiable.</summary>
    public static TituloCredito Reconstruir(
        Guid tituloId,
        Guid creditoId,
        TipoTituloCredito tipo,
        string numero,
        DateOnly fechaSuscripcion,
        string custodio,
        Guid? archivoId,
        DateOnly? fechaDevolucion) =>
        new(tituloId, creditoId, tipo, numero, fechaSuscripcion, custodio, archivoId, fechaDevolucion);

    /// <summary>Devuelve el literal canónico persistido en <c>cre_titulo_credito.tipo</c>.</summary>
    public string TipoComoTexto() => Tipo switch
    {
        TipoTituloCredito.Pagare => "PAGARE",
        TipoTituloCredito.Letra => "LETRA",
        _ => throw new InvalidOperationException("Tipo de título de crédito no soportado."),
    };

    /// <summary>Convierte un literal textual en <see cref="TipoTituloCredito"/>.</summary>
    public static Resultado<TipoTituloCredito> ParsearTipo(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? TipoTituloCredito.Pagare
            : (valor.Trim().ToUpperInvariant()) switch
            {
                "PAGARE" or "PAGARÉ" => TipoTituloCredito.Pagare,
                "LETRA" => TipoTituloCredito.Letra,
                _ => Error.Funcional("E-CRE-TITULO-TIPO", "El tipo de título de crédito debe ser PAGARE o LETRA."),
            };
}

/// <summary>Datos del título valor en custodia al conceder un crédito.</summary>
public sealed record DatosTituloConcesion(
    TipoTituloCredito TipoTitulo,
    string NumeroPagare,
    string CustodioPagare,
    Guid? ArchivoPagareId = null);

/// <summary>Metadatos operativos y regulatorios de la operación de crédito concedida.</summary>
public sealed record MetadatosOperacionCredito(
    string ParroquiaDestinoId,
    string PeriodicidadPago = "MENSUAL",
    TipoOrigenCredito TipoOrigen = TipoOrigenCredito.Nueva,
    Guid? FinanciamientoId = null,
    string OrigenOperacion = "PROPIO",
    string TipoOperacion = "CREDITO",
    string CondicionMujerEmprendedora = "NA",
    string? DestinoFinanciero = null,
    string? ActividadDestino = null,
    string ClaseGarantia = "GQ",
    string? CausalVinculacion = null);

/// <summary>Solicitud tipada con todos los insumos de negocio para conceder un crédito.</summary>
public sealed record SolicitudConcesionCredito(
    Guid CreditoId,
    string NumeroOperacion,
    SolicitudCredito Solicitud,
    ProductoCredito Producto,
    SegmentoCredito Segmento,
    ManualCredito Manual,
    IMetodoAmortizacion MetodoAmortizacion,
    int BaseDiasAnio,
    DateOnly FechaConcesion,
    DatosTituloConcesion Titulo,
    MetadatosOperacionCredito Metadatos,
    DateOnly? FechaPrimerVencimiento = null,
    Dinero? CargosIniciales = null,
    IReadOnlyList<DatosGaranteConcesion>? Garantes = null);

/// <summary>
/// Garante solidario vinculado al crédito concedido (<c>cre_garante_credito</c>; <c>SCRUM-72 / CU-D5.5</c>).
/// </summary>
public sealed class GaranteCredito
{
    private const long PorcentajeMaximoMillonesimas = 1_000_000L;

    private GaranteCredito(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Tasa pctBloqueo)
    {
        GaranteId = garanteId;
        CreditoId = creditoId;
        SocioGaranteId = socioGaranteId;
        PctBloqueo = pctBloqueo;
    }

    public Guid GaranteId { get; }
    public Guid CreditoId { get; }
    public Guid SocioGaranteId { get; }
    public Tasa PctBloqueo { get; }

    /// <summary>Crea y valida la vinculación de un socio garante al crédito.</summary>
    public static Resultado<GaranteCredito> Crear(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Guid socioDeudorId,
        Tasa pctBloqueo)
    {
        if (garanteId == Guid.Empty || creditoId == Guid.Empty || socioGaranteId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-GARANTE-ID", "Los identificadores del garante y crédito son obligatorios.");
        }

        if (socioGaranteId == socioDeudorId)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-PROPIO",
                "El socio solicitante no puede ser garante de su propia operación de crédito.");
        }

        if (pctBloqueo.Millonesimas < 0 || pctBloqueo.Millonesimas > PorcentajeMaximoMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-BLOQUEO",
                "El porcentaje de bloqueo del garante debe estar entre 0 % y 100 %.");
        }

        return new GaranteCredito(garanteId, creditoId, socioGaranteId, pctBloqueo);
    }

    /// <summary>Reconstruye un garante desde almacenamiento confiable.</summary>
    public static GaranteCredito Reconstruir(
        Guid garanteId,
        Guid creditoId,
        Guid socioGaranteId,
        Tasa pctBloqueo) =>
        new(garanteId, creditoId, socioGaranteId, pctBloqueo);
}

/// <summary>Datos de entrada de dominio para asociar un garante al conceder crédito.</summary>
public sealed record DatosGaranteConcesion(Guid SocioGaranteId, Tasa PctBloqueo);

/// <summary>
/// Raíz de agregado de crédito (<c>cre_credito</c>, <c>cre_cuota_credito</c>, <c>cre_titulo_credito</c>
/// y <c>cre_garante_credito</c>; <c>SCRUM-72 / CU-D5.5</c>).
/// </summary>
public sealed class Credito
{
    public const int LongitudMaximaNumeroOperacion = 32;
    public const int LongitudMaximaCampoCorto = 30;

    private readonly List<CuotaCredito> _cuotas;
    private readonly List<GaranteCredito> _garantes;

    private Credito(
        Guid creditoId,
        string numeroOperacion,
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Dinero monto,
        int numeroCuotas,
        string periodicidadPago,
        TipoOrigenCredito tipoOrigen,
        Guid? financiamientoId,
        string origenOperacion,
        string tipoOperacion,
        string condicionMujerEmprendedora,
        string destinoFinanciero,
        string actividadDestino,
        string parroquiaDestinoId,
        string? causalVinculacion,
        string claseGarantia,
        DateOnly fechaConcesion,
        DateOnly fechaVencimiento,
        Tasa tasaNominalAnual,
        Tasa tasaEfectivaAnual,
        DateOnly? fechaDesembolso,
        Tasa? tasaMaximaAplicada,
        Dinero interesDevengado,
        Dinero interesEnSuspenso,
        Dinero saldoCapital,
        Dinero capitalVencido,
        int diasMora,
        EstadoCarteraCredito estadoCartera,
        EstadoCredito estado,
        TituloCredito tituloEnCustodia,
        List<CuotaCredito> cuotas,
        List<GaranteCredito> garantes)
    {
        CreditoId = creditoId;
        NumeroOperacion = numeroOperacion;
        SolicitudId = solicitudId;
        SocioId = socioId;
        ProductoId = productoId;
        Monto = monto;
        NumeroCuotas = numeroCuotas;
        PeriodicidadPago = periodicidadPago;
        TipoOrigen = tipoOrigen;
        FinanciamientoId = financiamientoId;
        OrigenOperacion = origenOperacion;
        TipoOperacion = tipoOperacion;
        CondicionMujerEmprendedora = condicionMujerEmprendedora;
        DestinoFinanciero = destinoFinanciero;
        ActividadDestino = actividadDestino;
        ParroquiaDestinoId = parroquiaDestinoId;
        CausalVinculacion = causalVinculacion;
        ClaseGarantia = claseGarantia;
        FechaConcesion = fechaConcesion;
        FechaVencimiento = fechaVencimiento;
        TasaNominalAnual = tasaNominalAnual;
        TasaEfectivaAnual = tasaEfectivaAnual;
        FechaDesembolso = fechaDesembolso;
        TasaMaximaAplicada = tasaMaximaAplicada;
        InteresDevengado = interesDevengado;
        InteresEnSuspenso = interesEnSuspenso;
        SaldoCapital = saldoCapital;
        CapitalVencido = capitalVencido;
        DiasMora = diasMora;
        EstadoCartera = estadoCartera;
        Estado = estado;
        TituloEnCustodia = tituloEnCustodia;
        _cuotas = cuotas;
        _garantes = garantes;
    }

    public Guid CreditoId { get; }
    public string NumeroOperacion { get; }
    public Guid SolicitudId { get; }
    public Guid SocioId { get; }
    public Guid ProductoId { get; }
    public Dinero Monto { get; }
    public int NumeroCuotas { get; }
    public string PeriodicidadPago { get; }
    public TipoOrigenCredito TipoOrigen { get; }
    public Guid? FinanciamientoId { get; }
    public string OrigenOperacion { get; }
    public string TipoOperacion { get; }
    public string CondicionMujerEmprendedora { get; }
    public string DestinoFinanciero { get; }
    public string ActividadDestino { get; }
    public string ParroquiaDestinoId { get; }
    public string? CausalVinculacion { get; }
    public string ClaseGarantia { get; }
    public DateOnly FechaConcesion { get; }
    public DateOnly FechaVencimiento { get; }
    public Tasa TasaNominalAnual { get; }
    public Tasa TasaEfectivaAnual { get; private set; }
    public DateOnly? FechaDesembolso { get; private set; }
    public Tasa? TasaMaximaAplicada { get; private set; }
    public Dinero InteresDevengado { get; private set; }
    public Dinero InteresEnSuspenso { get; }
    public Dinero SaldoCapital { get; private set; }
    public Dinero CapitalVencido { get; private set; }
    public int DiasMora { get; private set; }
    public EstadoCarteraCredito EstadoCartera { get; private set; }
    public EstadoCredito Estado { get; private set; }
    public DesembolsoCredito? Desembolso { get; private set; }
    public TituloCredito TituloEnCustodia { get; }
    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas.AsReadOnly();
    public IReadOnlyList<GaranteCredito> Garantes => _garantes.AsReadOnly();

    /// <summary>
    /// Formaliza y concede un crédito usando el registro de dominio <see cref="SolicitudConcesionCredito"/>.
    /// </summary>
    public static Resultado<Credito> Conceder(SolicitudConcesionCredito datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(datos.Solicitud);
        ArgumentNullException.ThrowIfNull(datos.Producto);
        ArgumentNullException.ThrowIfNull(datos.Segmento);
        ArgumentNullException.ThrowIfNull(datos.Manual);
        ArgumentNullException.ThrowIfNull(datos.MetodoAmortizacion);
        ArgumentNullException.ThrowIfNull(datos.Titulo);
        ArgumentNullException.ThrowIfNull(datos.Metadatos);

        var precondiciones = ValidarPrecondicionesConcesion(datos);
        if (precondiciones.EsFallo)
        {
            return precondiciones.Error;
        }

        var metadatosRes = NormalizarMetadatosConcesion(datos.NumeroOperacion, datos.Metadatos, datos.Segmento.Codigo);
        if (metadatosRes.EsFallo)
        {
            return metadatosRes.Error;
        }

        var meta = metadatosRes.Valor;
        var garantesRes = ConstruirGarantesConcesion(datos.CreditoId, datos.Solicitud.SocioId, datos.Producto.GarantesRequeridos, datos.Garantes);
        if (garantesRes.EsFallo)
        {
            return garantesRes.Error;
        }

        var tablaYTasaRes = ResolverTablaYTieConcesion(datos, meta.ClaseGarantia);
        if (tablaYTasaRes.EsFallo)
        {
            return tablaYTasaRes.Error;
        }

        var (tasaNominal, tabla) = tablaYTasaRes.Valor;
        var tituloRes = TituloCredito.Crear(
            Guid.CreateVersion7(),
            datos.CreditoId,
            datos.Titulo.TipoTitulo,
            datos.Titulo.NumeroPagare,
            datos.FechaConcesion,
            datos.Titulo.CustodioPagare,
            datos.Titulo.ArchivoPagareId);
        if (tituloRes.EsFallo)
        {
            return tituloRes.Error;
        }

        return new Credito(
            datos.CreditoId,
            meta.NumeroOperacion,
            datos.Solicitud.SolicitudId,
            datos.Solicitud.SocioId,
            datos.Producto.ProductoId,
            datos.Solicitud.Monto,
            datos.Solicitud.PlazoMeses,
            meta.PeriodicidadPago,
            datos.Metadatos.TipoOrigen,
            datos.Metadatos.FinanciamientoId,
            meta.OrigenOperacion,
            meta.TipoOperacion,
            meta.CondicionMujerEmprendedora,
            meta.DestinoFinanciero,
            meta.ActividadDestino,
            meta.ParroquiaDestinoId,
            meta.CausalVinculacion,
            meta.ClaseGarantia,
            datos.FechaConcesion,
            tabla.FechaVencimientoFinal,
            tasaNominal,
            tabla.TasaEfectivaAnual,
            fechaDesembolso: null,
            tasaMaximaAplicada: null,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            Dinero.Cero,
            diasMora: 0,
            EstadoCarteraCredito.PorVencer,
            EstadoCredito.Concedido,
            tituloRes.Valor,
            [.. tabla.Cuotas],
            garantesRes.Valor);
    }

    /// <summary>
    /// Formaliza y concede un crédito desde una solicitud <c>APROBADA</c> (<c>CU-D5.5</c>),
    /// generando la tabla de amortización con el método elegido y <c>BASE_DIAS_ANIO</c>,
    /// validando la TIE frente a la tasa máxima vigente del segmento (<c>CA-2, CA-7</c>) y
    /// dejando el pagaré en custodia sin desembolsar (<c>CA-1</c>).
    /// </summary>
    public static Resultado<Credito> Conceder(
        Guid creditoId,
        string numeroOperacion,
        SolicitudCredito solicitud,
        ProductoCredito producto,
        SegmentoCredito segmento,
        ManualCredito manual,
        IMetodoAmortizacion metodoAmortizacion,
        int baseDiasAnio,
        DateOnly fechaConcesion,
        TipoTituloCredito tipoTitulo,
        string numeroPagare,
        string custodioPagare,
        string parroquiaDestinoId,
        Guid? archivoPagareId = null,
        DateOnly? fechaPrimerVencimiento = null,
        Dinero? cargosIniciales = null,
        string periodicidadPago = "MENSUAL",
        TipoOrigenCredito tipoOrigen = TipoOrigenCredito.Nueva,
        Guid? financiamientoId = null,
        string origenOperacion = "PROPIO",
        string tipoOperacion = "CREDITO",
        string condicionMujerEmprendedora = "NA",
        string? destinoFinanciero = null,
        string? actividadDestino = null,
        string claseGarantia = "GQ",
        string? causalVinculacion = null,
        IReadOnlyList<DatosGaranteConcesion>? garantes = null) =>
        Conceder(new SolicitudConcesionCredito(
            creditoId,
            numeroOperacion,
            solicitud,
            producto,
            segmento,
            manual,
            metodoAmortizacion,
            baseDiasAnio,
            fechaConcesion,
            new DatosTituloConcesion(tipoTitulo, numeroPagare, custodioPagare, archivoPagareId),
            new MetadatosOperacionCredito(
                parroquiaDestinoId,
                periodicidadPago,
                tipoOrigen,
                financiamientoId,
                origenOperacion,
                tipoOperacion,
                condicionMujerEmprendedora,
                destinoFinanciero,
                actividadDestino,
                claseGarantia,
                causalVinculacion),
            fechaPrimerVencimiento,
            cargosIniciales,
            garantes));

    private static Resultado ValidarPrecondicionesConcesion(SolicitudConcesionCredito datos)
    {
        if (datos.CreditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
        }

        if (datos.Solicitud.Estado != EstadoSolicitudCredito.Aprobada)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede conceder un crédito a partir de una solicitud en estado APROBADA.");
        }

        if (datos.Solicitud.ResolucionId is null || datos.Solicitud.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SIN-RESOLUCION",
                "La solicitud aprobada requiere una resolución de comité para conceder el crédito.");
        }

        if (datos.Solicitud.ProductoId != datos.Producto.ProductoId)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-INCONSISTENTE",
                "El producto de crédito no corresponde a la solicitud aprobada.");
        }

        if (datos.Producto.Estado != EstadoProductoFinanciero.Activo)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ACTIVO",
                "El producto de crédito debe estar ACTIVO para formalizar la concesión.");
        }

        if (datos.Producto.SegmentoId != datos.Segmento.SegmentoId)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-MISMATCH",
                "El segmento de crédito no corresponde al producto configurado.");
        }

        if (datos.FechaConcesion == default)
        {
            return Error.Funcional("E-REG-013", "No existe fecha operativa abierta para conceder el crédito.");
        }

        return Resultado.Exito();
    }

    private sealed record MetadatosConcesionNormalizados(
        string NumeroOperacion,
        string ParroquiaDestinoId,
        string ClaseGarantia,
        string CondicionMujerEmprendedora,
        string PeriodicidadPago,
        string OrigenOperacion,
        string TipoOperacion,
        string DestinoFinanciero,
        string ActividadDestino,
        string? CausalVinculacion);

    private static Resultado<MetadatosConcesionNormalizados> NormalizarMetadatosConcesion(
        string numeroOperacion,
        MetadatosOperacionCredito metadatos,
        string codigoSegmento)
    {
        var numeroLimpio = (numeroOperacion ?? string.Empty).Trim();
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaNumeroOperacion)
        {
            return Error.Funcional(
                "E-CRE-NUMERO-OPERACION",
                $"El número de operación es obligatorio y no supera {LongitudMaximaNumeroOperacion} caracteres.");
        }

        var parroquiaLimpia = (metadatos.ParroquiaDestinoId ?? string.Empty).Trim();
        if (parroquiaLimpia.Length == 0 || parroquiaLimpia.Length > LongitudMaximaCampoCorto)
        {
            return Error.Funcional(
                "E-CRE-PARROQUIA-DESTINO",
                $"La parroquia de destino es obligatoria y no supera {LongitudMaximaCampoCorto} caracteres.");
        }

        var claseGarantiaLimpia = (metadatos.ClaseGarantia ?? "GQ").Trim().ToUpper(CultureInfo.InvariantCulture);
        if (claseGarantiaLimpia is not ("GQ" or "GR"))
        {
            return Error.Funcional("E-CRE-CLASE-GARANTIA", "La clase de garantía debe ser GQ o GR.");
        }

        var condicionLimpia = (metadatos.CondicionMujerEmprendedora ?? "NA").Trim().ToUpper(CultureInfo.InvariantCulture);
        if (condicionLimpia is not ("MEF" or "MEN" or "NA"))
        {
            return Error.Funcional(
                "E-CRE-CONDICION-MEF",
                "La condición de mujer emprendedora debe ser MEF, MEN o NA.");
        }

        var causalLimpia = string.IsNullOrWhiteSpace(metadatos.CausalVinculacion)
            ? null
            : NormalizarTextoCorto(metadatos.CausalVinculacion, string.Empty);

        return new MetadatosConcesionNormalizados(
            numeroLimpio,
            parroquiaLimpia,
            claseGarantiaLimpia,
            condicionLimpia,
            NormalizarTextoCorto(metadatos.PeriodicidadPago, "MENSUAL"),
            NormalizarTextoCorto(metadatos.OrigenOperacion, "PROPIO"),
            NormalizarTextoCorto(metadatos.TipoOperacion, "CREDITO"),
            NormalizarTextoCorto(metadatos.DestinoFinanciero, codigoSegmento),
            NormalizarTextoCorto(metadatos.ActividadDestino, "GENERAL"),
            causalLimpia);
    }

    private static Resultado<List<GaranteCredito>> ConstruirGarantesConcesion(
        Guid creditoId,
        Guid socioDeudorId,
        int garantesRequeridos,
        IReadOnlyList<DatosGaranteConcesion>? garantes)
    {
        var entradaGarantes = garantes ?? [];
        if (entradaGarantes.Count < garantesRequeridos)
        {
            return Error.Funcional(
                "E-CRE-GARANTES-INSUFICIENTES",
                $"El producto exige al menos {garantesRequeridos} garante(s) solidario(s) para conceder el crédito.");
        }

        var garantesCreados = new List<GaranteCredito>(entradaGarantes.Count);
        var sociosGarantes = new HashSet<Guid>();
        foreach (var item in entradaGarantes)
        {
            if (!sociosGarantes.Add(item.SocioGaranteId))
            {
                return Error.Funcional(
                    "E-CRE-GARANTE-DUPLICADO",
                    "Cada garante solidario puede registrarse una sola vez por crédito.");
            }

            var garanteRes = GaranteCredito.Crear(
                Guid.CreateVersion7(),
                creditoId,
                item.SocioGaranteId,
                socioDeudorId,
                item.PctBloqueo);
            if (garanteRes.EsFallo)
            {
                return garanteRes.Error;
            }

            garantesCreados.Add(garanteRes.Valor);
        }

        return garantesCreados;
    }

    private static Resultado<(Tasa TasaNominal, TablaAmortizacion Tabla)> ResolverTablaYTieConcesion(
        SolicitudConcesionCredito datos,
        string claseGarantiaLimpia)
    {
        var tasaNominalRes = datos.Manual.TasaPara(
            datos.Producto,
            datos.Solicitud.Monto,
            datos.Solicitud.PlazoMeses,
            claseGarantiaLimpia,
            datos.Solicitud.Destino,
            datos.FechaConcesion,
            datos.Solicitud.VersionManualId,
            datos.Segmento);
        if (tasaNominalRes.EsFallo)
        {
            return tasaNominalRes.Error;
        }

        var tasaNominal = tasaNominalRes.Valor;
        var encajeCentavos = datos.Solicitud.Monto.AplicarTasa(datos.Producto.PctEncaje);
        var cargos = datos.CargosIniciales ?? Dinero.Cero;
        if (cargos.Centavos < 0)
        {
            return Error.Funcional("E-CRE-CARGOS-INVALIDOS", "Los cargos iniciales no pueden ser negativos.");
        }

        var retencionesTotales = encajeCentavos + cargos;
        var tablaRes = datos.MetodoAmortizacion.GenerarTabla(
            datos.CreditoId,
            datos.Solicitud.Monto,
            datos.Solicitud.PlazoMeses,
            tasaNominal,
            datos.BaseDiasAnio,
            datos.FechaConcesion,
            datos.FechaPrimerVencimiento,
            retencionesTotales);
        if (tablaRes.EsFallo)
        {
            return tablaRes.Error;
        }

        var tabla = tablaRes.Valor;
        var validacionTie = datos.Segmento.VerificarTasaPermitida(tabla.TasaEfectivaAnual, datos.FechaConcesion);
        if (validacionTie.EsFallo)
        {
            return Error.Funcional(
                validacionTie.Error.Codigo,
                $"La tasa efectiva anual ({tabla.TasaEfectivaAnual}) supera la tasa máxima vigente del segmento '{datos.Segmento.Codigo}' ({validacionTie.Error.Mensaje}).");
        }

        return (tasaNominal, tabla);
    }

    /// <summary>
    /// Desembolsa el crédito concedido (<c>CONCEDIDO -> VIGENTE</c>; <c>CU-D5.6 / SCRUM-73</c>),
    /// verificando la tasa máxima vigente del segmento a la fecha de desembolso (<c>CA-5</c>),
    /// calculando retenciones/encaje y neto (<c>CA-1</c>) e inicializando <see cref="SaldoCapital"/>.
    /// </summary>
    public Resultado<DesembolsoCredito> Desembolsar(
        Guid desembolsoId,
        Guid transaccionId,
        Guid cuentaAhorroId,
        DateOnly fechaDesembolso,
        SegmentoCredito segmento,
        Tasa pctRetencionReserva,
        Dinero? otrosDescuentos = null,
        Dinero? montoAdicionalNovacion = null,
        int baseDiasAnio = 360)
    {
        ArgumentNullException.ThrowIfNull(segmento);

        if (Estado == EstadoCredito.Vigente || FechaDesembolso.HasValue)
        {
            return Error.Funcional(
                "E-CRE-YA-DESEMBOLSADO",
                "El crédito ya fue desembolsado y se encuentra VIGENTE.");
        }

        if (Estado != EstadoCredito.Concedido)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-DESEMBOLSO",
                "Solo se puede desembolsar un crédito en estado CONCEDIDO.");
        }

        if (fechaDesembolso == default || fechaDesembolso < FechaConcesion)
        {
            return Error.Funcional(
                "E-CRE-FECHA-DESEMBOLSO",
                "La fecha de desembolso debe ser válida y no puede preceder a la fecha de concesión.");
        }

        var desembolsoRes = DesembolsoCredito.Crear(
            desembolsoId,
            CreditoId,
            transaccionId,
            cuentaAhorroId,
            Monto,
            pctRetencionReserva,
            otrosDescuentos ?? Dinero.Cero,
            montoAdicionalNovacion ?? Dinero.Cero,
            fechaDesembolso);
        if (desembolsoRes.EsFallo)
        {
            return desembolsoRes.Error;
        }

        var tieAValidar = TasaEfectivaAnual;
        var tieneDescuentos = pctRetencionReserva.Millonesimas > 0 || (otrosDescuentos is { Centavos: > 0 });
        if (tieneDescuentos && _cuotas.Count > 0 && baseDiasAnio > 0)
        {
            var flujoNeto = checked(
                Monto.Centavos
                - desembolsoRes.Valor.ValorRetenidoReserva.Centavos
                - desembolsoRes.Valor.OtrosDescuentos.Centavos);
            var tieRecalculada = TablaAmortizacion.CalcularTasaEfectivaAnual(flujoNeto, _cuotas, baseDiasAnio);
            if (tieRecalculada.Millonesimas > tieAValidar.Millonesimas)
            {
                tieAValidar = tieRecalculada;
            }
        }

        var validacionTasa = segmento.VerificarTasaPermitida(tieAValidar, fechaDesembolso);
        if (validacionTasa.EsFallo)
        {
            return Error.Funcional(
                validacionTasa.Error.Codigo,
                $"La tasa efectiva anual ({tieAValidar}) supera o incumple la tasa máxima vigente del segmento '{segmento.Codigo}' a la fecha {fechaDesembolso:yyyy-MM-dd} ({validacionTasa.Error.Mensaje}).");
        }

        TasaEfectivaAnual = tieAValidar;
        FechaDesembolso = fechaDesembolso;
        TasaMaximaAplicada = validacionTasa.Valor;
        SaldoCapital = Monto;
        Estado = EstadoCredito.Vigente;
        Desembolso = desembolsoRes.Valor;
        return desembolsoRes.Valor;
    }

    /// <summary>
    /// Anula un crédito concedido cuando el socio desiste antes del desembolso
    /// (<c>CONCEDIDO -> CANCELADO</c>; <c>CU-D5.6 CA-1, CA-3</c>).
    /// </summary>
    public Resultado Anular(string? motivo = null)
    {
        if (Estado == EstadoCredito.Cancelado)
        {
            return Error.Funcional(
                "E-CRE-YA-CANCELADO",
                "El crédito concedido ya se encuentra CANCELADO.");
        }

        if (Estado != EstadoCredito.Concedido || FechaDesembolso.HasValue)
        {
            return Error.Funcional(
                "E-CRE-ANULACION-ESTADO",
                "Solo se puede anular un crédito concedido que aún no ha sido desembolsado.");
        }

        if (motivo is not null && string.IsNullOrWhiteSpace(motivo))
        {
            return Error.Funcional(
                "E-CRE-MOTIVO-ANULACION",
                "El motivo de anulación del crédito concedido no puede estar vacío.");
        }

        Estado = EstadoCredito.Cancelado;
        SaldoCapital = Dinero.Cero;
        InteresDevengado = Dinero.Cero;
        CapitalVencido = Dinero.Cero;
        return Resultado.Exito();
    }

    /// <summary>
    /// Liquida los cargos de interés de mora a la fecha de corte únicamente sobre el capital
    /// vencido de las cuotas atrasadas que aún no registran cargo vigente (<c>CU-D1.4</c> paso 2,
    /// <c>DEC-50</c>, <c>COMYF Art. 130</c>).
    /// </summary>
    public Resultado<ResultadoGeneracionCargos> GenerarCargos(
        DateOnly fechaCorte,
        IReadOnlyList<CargoCredito> cargosExistentes,
        TramosRecargoMora recargos,
        int baseDiasAnio)
    {
        ArgumentNullException.ThrowIfNull(cargosExistentes);
        ArgumentNullException.ThrowIfNull(recargos);

        if (Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PAGO",
                "Solo un crédito en estado VIGENTE puede generar mora o recibir pagos.");
        }

        if (fechaCorte == default)
        {
            return Error.Funcional("E-REG-013", "La fecha de corte es obligatoria para calcular mora.");
        }

        if (baseDiasAnio <= 0)
        {
            return Error.Funcional("E-CRE-BASE-DIAS", "La base de días del año vigente debe ser mayor que cero.");
        }

        var totales = new List<CargoCredito>(cargosExistentes.Count + _cuotas.Count);
        totales.AddRange(cargosExistentes);
        var nuevos = new List<CargoCredito>();

        var recargosMotor = new RecargosMoraVigentes(
            recargos.Recargo1A15Dias.Millonesimas / 100L,
            recargos.Recargo16A30Dias.Millonesimas / 100L,
            recargos.Recargo31A60Dias.Millonesimas / 100L,
            recargos.RecargoMasDe60Dias.Millonesimas / 100L);

        var moraRegistradaPorCuota = cargosExistentes
            .GroupBy(static c => c.CuotaId)
            .ToDictionary(static g => g.Key, static g => g.Sum(static c => c.Valor.Centavos));

        foreach (var cuota in _cuotas.OrderBy(static c => c.Numero))
        {
            var diasRetraso = fechaCorte.DayNumber - cuota.Vencimiento.DayNumber;
            var capitalPendiente = cuota.CapitalPendiente;
            if (diasRetraso <= 0 || capitalPendiente.Centavos <= 0)
            {
                continue;
            }

            var calculoRes = MotorMora.CalcularMoraAcumulada(
                capitalPendiente,
                TasaNominalAnual,
                diasRetraso,
                baseDiasAnio,
                recargosMotor);
            if (calculoRes.EsFallo)
            {
                return calculoRes.Error;
            }

            var yaRegistrado = moraRegistradaPorCuota.GetValueOrDefault(cuota.CuotaId, 0L);
            var deltaMora = calculoRes.Valor.MoraAcumulada.Centavos - yaRegistrado;
            if (deltaMora <= 0)
            {
                continue;
            }

            var cargoRes = CargoCredito.CrearMora(
                Guid.CreateVersion7(),
                cuota.CuotaId,
                capitalPendiente,
                capitalPendiente,
                Dinero.DeCentavos(deltaMora));
            if (cargoRes.EsFallo)
            {
                return cargoRes.Error;
            }

            totales.Add(cargoRes.Valor);
            nuevos.Add(cargoRes.Valor);
        }

        return new ResultadoGeneracionCargos(totales, nuevos);
    }

    /// <summary>
    /// Calcula el desglose exacto por componente (<c>MORA</c>, <c>INTERES</c>, <c>CAPITAL</c>) sin
    /// mutar el agregado, para construir las partidas contables antes de contabilizar (<c>SCRUM-74</c>).
    /// </summary>
    public Resultado<PrevisualizacionImputacionPago> PrevisualizarImputacion(
        Dinero monto,
        DateOnly fechaPago,
        IReadOnlyList<CargoCredito> cargosActuales,
        IReadOnlyList<ComponentePago>? ordenImputacion = null)
    {
        ArgumentNullException.ThrowIfNull(cargosActuales);

        var planRes = CalcularImputacion(
            Guid.CreateVersion7(),
            monto,
            fechaPago,
            cargosActuales,
            ordenImputacion);
        if (planRes.EsFallo)
        {
            return planRes.Error;
        }

        var plan = planRes.Valor;
        return new PrevisualizacionImputacionPago(
            Dinero.DeCentavos(plan.TotalMora),
            Dinero.DeCentavos(plan.TotalInteres),
            Dinero.DeCentavos(plan.TotalCapital),
            EstadoCartera);
    }

    /// <summary>
    /// Imputa un pago parcial o total sobre las cuotas del crédito respetando el orden configurado
    /// para el producto/canal, actualiza saldos y cancela automáticamente el crédito cuando el saldo
    /// total adeudado llega a cero (<c>SCRUM-74 CA-1, CA-5, CA-6, CA-7</c>).
    /// </summary>
    public Resultado<ResultadoPagoCredito> AplicarPago(
        Guid pagoId,
        Guid transaccionId,
        Guid canalId,
        Dinero monto,
        DateOnly fechaPago,
        IReadOnlyList<CargoCredito> cargosActuales,
        IReadOnlyList<ComponentePago>? ordenImputacion = null)
    {
        ArgumentNullException.ThrowIfNull(cargosActuales);

        if (pagoId == Guid.Empty || transaccionId == Guid.Empty || canalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PAGO-ID",
                "El pago de crédito requiere identificadores válidos de pago, transacción y canal.");
        }

        var planRes = CalcularImputacion(pagoId, monto, fechaPago, cargosActuales, ordenImputacion);
        if (planRes.EsFallo)
        {
            return planRes.Error;
        }

        var plan = planRes.Valor;
        var pagoRes = PagoCredito.Crear(
            pagoId,
            transaccionId,
            CreditoId,
            canalId,
            monto,
            plan.Detalles);
        if (pagoRes.EsFallo)
        {
            return pagoRes.Error;
        }

        foreach (var (cargo, abono) in plan.AbonosCargo)
        {
            var abonoRes = cargo.AplicarAbono(abono);
            if (abonoRes.EsFallo)
            {
                return abonoRes.Error;
            }
        }

        var cuotasModificadas = new List<CuotaCredito>(plan.CuotasActualizadas.Count);
        foreach (var (indice, nuevaCuota) in plan.CuotasActualizadas)
        {
            _cuotas[indice] = nuevaCuota;
            cuotasModificadas.Add(nuevaCuota);
        }

        var saldoAnterior = SaldoCapital;
        var saldoCapitalRestante = _cuotas.Sum(static c => c.CapitalPendiente.Centavos);
        var capitalVencidoRestante = _cuotas
            .Where(c => c.Vencimiento < fechaPago)
            .Sum(static c => c.CapitalPendiente.Centavos);
        var interesPendienteRestante = _cuotas.Sum(static c => c.InteresPendiente.Centavos);
        var moraPendienteRestante = cargosActuales.Sum(static c => c.SaldoPendiente.Centavos);

        var cuotasVencidasPendientes = _cuotas
            .Where(c => c.Vencimiento < fechaPago && c.Estado != EstadoCuotaCredito.Pagada)
            .ToArray();

        SaldoCapital = Dinero.DeCentavos(saldoCapitalRestante);
        CapitalVencido = Dinero.DeCentavos(capitalVencidoRestante);
        InteresDevengado = Dinero.DeCentavos(Math.Max(0L, checked(InteresDevengado.Centavos - plan.TotalInteres)));
        DiasMora = cuotasVencidasPendientes.Length > 0
            ? Math.Max(0, fechaPago.DayNumber - cuotasVencidasPendientes.Min(static c => c.Vencimiento).DayNumber)
            : 0;

        if (saldoCapitalRestante == 0L && interesPendienteRestante == 0L && moraPendienteRestante == 0L)
        {
            Estado = EstadoCredito.Cancelado;
            EstadoCartera = EstadoCarteraCredito.PorVencer;
            CapitalVencido = Dinero.Cero;
            InteresDevengado = Dinero.Cero;
            DiasMora = 0;
        }
        else if (DiasMora == 0 && EstadoCartera == EstadoCarteraCredito.Vencida)
        {
            EstadoCartera = EstadoCarteraCredito.PorVencer;
        }

        return new ResultadoPagoCredito(
            pagoRes.Valor,
            [.. plan.AbonosCargo.Select(static x => x.Cargo).Distinct()],
            cuotasModificadas,
            saldoAnterior,
            SaldoCapital);
    }

    /// <summary>
    /// Revierte la imputación de un pago de crédito restaurando cuotas (capital e interés),
    /// cargos de mora, saldo de capital, estado del crédito y estado de cartera (<see cref="EstadoCartera"/>).
    /// </summary>
    public Resultado<ResultadoReversoPagoCredito> RevertirPago(
        IReadOnlyList<PagoDetalleCredito> detallesPago,
        IReadOnlyList<CargoCredito> cargosAsociados,
        DateOnly fechaOperativa,
        bool tieneOperacionPosteriorVigente = false)
    {
        ArgumentNullException.ThrowIfNull(detallesPago);
        ArgumentNullException.ThrowIfNull(cargosAsociados);

        if (tieneOperacionPosteriorVigente)
        {
            return Error.Funcional(
                "E-CRE-REVERSO-ORDEN",
                "Los pagos de crédito deben revertirse en orden inverso (LIFO); existe una operación posterior vigente.");
        }

        if (Estado is not (EstadoCredito.Vigente or EstadoCredito.Cancelado))
        {
            return Error.Funcional(
                "E-CRE-REVERSO-ESTADO",
                "Solo un crédito VIGENTE o CANCELADO admite reverso de pagos.");
        }

        if (detallesPago.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-REVERSO-SIN-DETALLE",
                "El pago a revertir debe contener al menos un renglón de imputación.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional("E-REG-013", "La fecha operativa del reverso es obligatoria.");
        }

        var cuotasPorId = _cuotas
            .Select((c, idx) => (Cuota: c, Indice: idx))
            .ToDictionary(static x => x.Cuota.CuotaId);
        var cargosPorId = cargosAsociados.ToDictionary(static c => c.CargoId);

        var cuotasActualizadas = new List<(int Indice, CuotaCredito Cuota)>();
        var reversosMora = new List<(CargoCredito Cargo, Dinero Monto)>();
        long totalCapitalRevertido = 0;
        long totalInteresRevertido = 0;

        foreach (var grupo in detallesPago.GroupBy(static d => d.CuotaId))
        {
            if (!cuotasPorId.TryGetValue(grupo.Key, out var entrada))
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "No se encontró la cuota de crédito asociada a la imputación a revertir.");
            }

            long capRev = 0;
            long intRev = 0;
            foreach (var det in grupo)
            {
                switch (det.Componente)
                {
                    case ComponentePago.Capital:
                        capRev = checked(capRev + det.Valor.Centavos);
                        break;
                    case ComponentePago.Interes:
                        intRev = checked(intRev + det.Valor.Centavos);
                        break;
                    case ComponentePago.Mora:
                        if (det.CargoId is not { } cargoId || !cargosPorId.TryGetValue(cargoId, out var cargo))
                        {
                            return Error.Funcional(
                                CodigosError.PersistenciaReferencia,
                                "No se encontró el cargo de mora asociado al detalle del pago a revertir.");
                        }

                        if (det.Valor > cargo.Pagado)
                        {
                            return Error.Funcional(
                                "E-CRE-CARGO-REVERSO",
                                "El valor de mora a revertir supera el monto pagado del cargo.");
                        }

                        reversosMora.Add((cargo, det.Valor));
                        break;
                }
            }

            var c = entrada.Cuota;
            var nuevoCapPagado = checked(c.CapitalPagado.Centavos - capRev);
            var nuevoIntPagado = checked(c.InteresPagado.Centavos - intRev);
            if (nuevoCapPagado < 0 || nuevoIntPagado < 0)
            {
                return Error.Funcional(
                    "E-CRE-CUOTA-SALDO-INVALIDO",
                    "Los valores pagados de la cuota no permiten deshacer la imputación del pago.");
            }

            EstadoCuotaCredito nuevoEstadoCuota;
            if (nuevoCapPagado == 0 && nuevoIntPagado == 0)
            {
                nuevoEstadoCuota = c.Vencimiento < fechaOperativa
                    ? EstadoCuotaCredito.Vencida
                    : EstadoCuotaCredito.Pendiente;
            }
            else if (nuevoCapPagado >= c.Capital.Centavos && nuevoIntPagado >= c.Interes.Centavos)
            {
                nuevoEstadoCuota = EstadoCuotaCredito.Pagada;
            }
            else
            {
                nuevoEstadoCuota = EstadoCuotaCredito.Parcial;
            }

            var cuotaRestaurada = CuotaCredito.Reconstruir(
                c.CuotaId,
                c.CreditoId,
                c.Numero,
                c.Vencimiento,
                c.DiasPeriodo,
                c.Capital,
                c.Interes,
                Dinero.DeCentavos(nuevoCapPagado),
                Dinero.DeCentavos(nuevoIntPagado),
                c.SaldoCapitalDespues,
                nuevoEstadoCuota);

            cuotasActualizadas.Add((entrada.Indice, cuotaRestaurada));
            totalCapitalRevertido = checked(totalCapitalRevertido + capRev);
            totalInteresRevertido = checked(totalInteresRevertido + intRev);
        }

        // Aplicar mutaciones de forma atómica una vez validadas todas las cuotas y cargos.
        var cargosModificados = new List<CargoCredito>();
        foreach (var (cargo, montoMora) in reversosMora)
        {
            var rCargo = cargo.RevertirAbono(montoMora);
            if (rCargo.EsFallo)
            {
                return rCargo.Error;
            }

            if (!cargosModificados.Contains(cargo))
            {
                cargosModificados.Add(cargo);
            }
        }

        var cuotasRestauradas = new List<CuotaCredito>(cuotasActualizadas.Count);
        foreach (var (indice, cuotaRestaurada) in cuotasActualizadas)
        {
            _cuotas[indice] = cuotaRestaurada;
            cuotasRestauradas.Add(cuotaRestaurada);
        }

        var saldoAnterior = SaldoCapital;
        SaldoCapital = Dinero.DeCentavos(checked(SaldoCapital.Centavos + totalCapitalRevertido));
        InteresDevengado = Dinero.DeCentavos(checked(InteresDevengado.Centavos + totalInteresRevertido));
        if (Estado == EstadoCredito.Cancelado && SaldoCapital.Centavos > 0)
        {
            Estado = EstadoCredito.Vigente;
        }

        long capitalVencido = 0;
        var maxDiasMora = 0;
        foreach (var cuota in _cuotas)
        {
            if (cuota.CapitalPendiente.Centavos > 0 && cuota.Vencimiento < fechaOperativa)
            {
                capitalVencido = checked(capitalVencido + cuota.CapitalPendiente.Centavos);
                var dias = fechaOperativa.DayNumber - cuota.Vencimiento.DayNumber;
                if (dias > maxDiasMora)
                {
                    maxDiasMora = dias;
                }
            }
        }

        CapitalVencido = Dinero.DeCentavos(capitalVencido);
        DiasMora = maxDiasMora;
        EstadoCartera = maxDiasMora > 0
            ? EstadoCarteraCredito.Vencida
            : EstadoCarteraCredito.PorVencer;

        return new ResultadoReversoPagoCredito(
            cuotasRestauradas,
            cargosModificados,
            saldoAnterior,
            SaldoCapital,
            Estado,
            EstadoCartera,
            DiasMora);
    }

    /// <summary>
    /// Valida y calcula una recuperación parcial o total de cartera previamente castigada
    /// (cuentas de orden <c>710310/7203</c> e ingreso <c>560405</c>).
    /// </summary>
    public Resultado<ResultadoRecuperacionCastigo> RegistrarRecuperacionCastigo(
        Dinero montoRecuperado,
        Dinero saldoCastigadoPendiente)
    {
        if (Estado != EstadoCredito.Castigado)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-ESTADO",
                "Solo un crédito en estado CASTIGADO admite registro de recuperación de cartera castigada.");
        }

        if (montoRecuperado.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-MONTO",
                "El monto recuperado de cartera castigada debe ser mayor que cero.");
        }

        if (saldoCastigadoPendiente.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-SIN-SALDO",
                "El crédito castigado no mantiene saldo pendiente en cuentas de orden por recuperar.");
        }

        if (montoRecuperado.Centavos > saldoCastigadoPendiente.Centavos)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-EXCEDE",
                "El monto recuperado supera el saldo pendiente registrado en cuentas de orden.");
        }

        var saldoResultante = Dinero.DeCentavos(checked(saldoCastigadoPendiente.Centavos - montoRecuperado.Centavos));
        return new ResultadoRecuperacionCastigo(
            montoRecuperado,
            saldoCastigadoPendiente,
            saldoResultante,
            RecuperacionTotal: saldoResultante.Centavos == 0);
    }

    private Resultado<PlanImputacion> CalcularImputacion(
        Guid pagoId,
        Dinero monto,
        DateOnly fechaPago,
        IReadOnlyList<CargoCredito> cargosActuales,
        IReadOnlyList<ComponentePago>? ordenImputacion)
    {
        if (Estado != EstadoCredito.Vigente)
        {
            return Error.Funcional(
                "E-CRE-ESTADO-PAGO",
                "Solo un crédito en estado VIGENTE admite cobro de cuotas.");
        }

        if (monto.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-PAGO-MONTO-INVALIDO",
                "El monto del pago debe ser mayor que cero.");
        }

        if (fechaPago == default)
        {
            return Error.Funcional("E-REG-013", "La fecha operativa del pago es obligatoria.");
        }

        var orden = NormalizarOrdenImputacion(ordenImputacion);
        var cargosPorCuota = cargosActuales
            .GroupBy(static c => c.CuotaId)
            .ToDictionary(static g => g.Key, static g => g.OrderBy(static c => c.CargoId).ToList());

        long totalAdeudado = 0;
        foreach (var cuota in _cuotas)
        {
            var moraCuota = cargosPorCuota.TryGetValue(cuota.CuotaId, out var lista)
                ? lista.Sum(static c => c.SaldoPendiente.Centavos)
                : 0L;
            totalAdeudado = checked(totalAdeudado + moraCuota + cuota.InteresPendiente.Centavos + cuota.CapitalPendiente.Centavos);
        }

        if (totalAdeudado <= 0)
        {
            return Error.Funcional(
                "E-CRE-SIN-SALDO-PENDIENTE",
                "El crédito no registra saldo pendiente por cobrar.");
        }

        if (monto.Centavos > totalAdeudado)
        {
            return Error.Funcional(
                "E-CRE-PAGO-EXCEDE-DEUDA",
                "El monto recibido supera el saldo total adeudado del crédito.");
        }

        var indicesOrdenados = _cuotas
            .Select((c, idx) => (Cuota: c, Indice: idx))
            .OrderBy(static x => x.Cuota.Numero)
            .ToArray();

        var restante = monto.Centavos;
        long totalMora = 0;
        long totalInteres = 0;
        long totalCapital = 0;
        var detalles = new List<PagoDetalleCredito>();
        var abonosCargo = new List<(CargoCredito Cargo, Dinero Abono)>();
        var cuotasActualizadas = new List<(int Indice, CuotaCredito Cuota)>();

        foreach (var (cuota, indice) in indicesOrdenados)
        {
            if (restante == 0)
            {
                break;
            }

            var cargosCuota = cargosPorCuota.TryGetValue(cuota.CuotaId, out var lista) ? lista : [];
            var moraPendienteCuota = cargosCuota.Sum(static c => c.SaldoPendiente.Centavos);
            var interesPendienteCuota = cuota.InteresPendiente.Centavos;
            var capitalPendienteCuota = cuota.CapitalPendiente.Centavos;

            if (moraPendienteCuota + interesPendienteCuota + capitalPendienteCuota <= 0)
            {
                continue;
            }

            long abonoMoraCuota = 0;
            long abonoInteresCuota = 0;
            long abonoCapitalCuota = 0;

            foreach (var componente in orden)
            {
                if (restante == 0)
                {
                    break;
                }

                Resultado paso = componente switch
                {
                    ComponentePago.Mora when moraPendienteCuota > 0 =>
                        ImputarMoraCuota(
                            pagoId,
                            cuota,
                            cargosCuota,
                            ref restante,
                            ref abonoMoraCuota,
                            ref totalMora,
                            abonosCargo,
                            detalles),
                    ComponentePago.Interes when interesPendienteCuota > 0 && abonoInteresCuota == 0 =>
                        ImputarComponenteCuota(
                            pagoId,
                            cuota,
                            ComponentePago.Interes,
                            interesPendienteCuota,
                            ref restante,
                            ref abonoInteresCuota,
                            ref totalInteres,
                            detalles),
                    ComponentePago.Capital when capitalPendienteCuota > 0 && abonoCapitalCuota == 0 =>
                        ImputarComponenteCuota(
                            pagoId,
                            cuota,
                            ComponentePago.Capital,
                            capitalPendienteCuota,
                            ref restante,
                            ref abonoCapitalCuota,
                            ref totalCapital,
                            detalles),
                    _ => Resultado.Exito(),
                };
                if (paso.EsFallo)
                {
                    return paso.Error;
                }
            }

            if (abonoMoraCuota + abonoInteresCuota + abonoCapitalCuota > 0)
            {
                var moraRestante = moraPendienteCuota - abonoMoraCuota;
                var interesRestante = interesPendienteCuota - abonoInteresCuota;
                var capitalRestante = capitalPendienteCuota - abonoCapitalCuota;
                var nuevoEstado = (moraRestante == 0 && interesRestante == 0 && capitalRestante == 0)
                    ? EstadoCuotaCredito.Pagada
                    : EstadoCuotaCredito.Parcial;

                cuotasActualizadas.Add((
                    indice,
                    cuota.ConPagoAplicado(
                        Dinero.DeCentavos(abonoCapitalCuota),
                        Dinero.DeCentavos(abonoInteresCuota),
                        nuevoEstado)));
            }
        }

        return new PlanImputacion(
            totalMora,
            totalInteres,
            totalCapital,
            detalles,
            abonosCargo,
            cuotasActualizadas);
    }

    private static Resultado ImputarMoraCuota(
        Guid pagoId,
        CuotaCredito cuota,
        IReadOnlyList<CargoCredito> cargosCuota,
        ref long restante,
        ref long abonoMoraCuota,
        ref long totalMora,
        List<(CargoCredito Cargo, Dinero Abono)> abonosCargo,
        List<PagoDetalleCredito> detalles)
    {
        foreach (var cargo in cargosCuota)
        {
            if (restante == 0)
            {
                break;
            }

            var saldoCargo = cargo.SaldoPendiente.Centavos;
            if (saldoCargo <= 0)
            {
                continue;
            }

            var aplicado = Math.Min(restante, saldoCargo);
            restante -= aplicado;
            abonoMoraCuota = checked(abonoMoraCuota + aplicado);
            totalMora = checked(totalMora + aplicado);
            var montoAplicado = Dinero.DeCentavos(aplicado);
            abonosCargo.Add((cargo, montoAplicado));

            var registro = RegistrarDetallePago(pagoId, cuota, cargo.CargoId, ComponentePago.Mora, montoAplicado, detalles);
            if (registro.EsFallo)
            {
                return registro.Error;
            }
        }

        return Resultado.Exito();
    }

    private static Resultado ImputarComponenteCuota(
        Guid pagoId,
        CuotaCredito cuota,
        ComponentePago componente,
        long pendiente,
        ref long restante,
        ref long abonoCuota,
        ref long totalComponente,
        List<PagoDetalleCredito> detalles)
    {
        abonoCuota = Math.Min(restante, pendiente);
        if (abonoCuota <= 0)
        {
            return Resultado.Exito();
        }

        restante -= abonoCuota;
        totalComponente = checked(totalComponente + abonoCuota);
        return RegistrarDetallePago(pagoId, cuota, cargoId: null, componente, Dinero.DeCentavos(abonoCuota), detalles);
    }

    private static Resultado RegistrarDetallePago(
        Guid pagoId,
        CuotaCredito cuota,
        Guid? cargoId,
        ComponentePago componente,
        Dinero monto,
        List<PagoDetalleCredito> detalles)
    {
        var detalle = PagoDetalleCredito.Crear(
            Guid.CreateVersion7(),
            pagoId,
            cuota.CuotaId,
            cuota.Numero,
            cargoId,
            componente,
            monto);
        if (detalle.EsFallo)
        {
            return detalle.Error;
        }

        detalles.Add(detalle.Valor);
        return Resultado.Exito();
    }

    private static IReadOnlyList<ComponentePago> NormalizarOrdenImputacion(
        IReadOnlyList<ComponentePago>? ordenImputacion)
    {
        ComponentePago[] defecto = [ComponentePago.Mora, ComponentePago.Interes, ComponentePago.Capital];
        if (ordenImputacion is null || ordenImputacion.Count == 0)
        {
            return defecto;
        }

        var resultado = new List<ComponentePago>(3);
        foreach (var comp in ordenImputacion)
        {
            if (Enum.IsDefined(comp) && !resultado.Contains(comp))
            {
                resultado.Add(comp);
            }
        }

        foreach (var comp in defecto)
        {
            if (!resultado.Contains(comp))
            {
                resultado.Add(comp);
            }
        }

        return resultado;
    }

    private sealed record PlanImputacion(
        long TotalMora,
        long TotalInteres,
        long TotalCapital,
        IReadOnlyList<PagoDetalleCredito> Detalles,
        IReadOnlyList<(CargoCredito Cargo, Dinero Abono)> AbonosCargo,
        IReadOnlyList<(int Indice, CuotaCredito Cuota)> CuotasActualizadas);

    /// <summary>Convierte texto de canal en <see cref="CanalDesembolsoCredito"/>.</summary>
    public static Resultado<CanalDesembolsoCredito> ParsearCanalDesembolso(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? CanalDesembolsoCredito.CuentaAhorro
            : (valor.Trim().ToUpperInvariant()) switch
            {
                "CUENTA_AHORRO" => CanalDesembolsoCredito.CuentaAhorro,
                "ORDEN_PAGO" or "ORDEN_PAGO_NO_EFECTIVO" or "TRANSFERENCIA" => CanalDesembolsoCredito.OrdenPagoNoEfectivo,
                "EFECTIVO" => CanalDesembolsoCredito.Efectivo,
                _ => Error.Funcional(
                    "E-CRE-CANAL-DESEMBOLSO",
                    "El canal de desembolso debe ser CUENTA_AHORRO, ORDEN_PAGO o EFECTIVO."),
            };

    /// <summary>Devuelve el literal canónico de <see cref="CanalDesembolsoCredito"/>.</summary>
    public static string CanalDesembolsoComoTexto(CanalDesembolsoCredito canal) => canal switch
    {
        CanalDesembolsoCredito.CuentaAhorro => "CUENTA_AHORRO",
        CanalDesembolsoCredito.OrdenPagoNoEfectivo => "ORDEN_PAGO",
        CanalDesembolsoCredito.Efectivo => "EFECTIVO",
        _ => throw new InvalidOperationException("Canal de desembolso no soportado."),
    };

    /// <summary>Reconstruye un crédito desde persistencia confiable.</summary>
    public static Credito Reconstruir(
        Guid creditoId,
        string numeroOperacion,
        Guid solicitudId,
        Guid socioId,
        Guid productoId,
        Dinero monto,
        int numeroCuotas,
        string periodicidadPago,
        TipoOrigenCredito tipoOrigen,
        Guid? financiamientoId,
        string origenOperacion,
        string tipoOperacion,
        string condicionMujerEmprendedora,
        string destinoFinanciero,
        string actividadDestino,
        string parroquiaDestinoId,
        string? causalVinculacion,
        string claseGarantia,
        DateOnly fechaConcesion,
        DateOnly fechaVencimiento,
        Tasa tasaNominalAnual,
        Tasa tasaEfectivaAnual,
        DateOnly? fechaDesembolso,
        Tasa? tasaMaximaAplicada,
        Dinero interesDevengado,
        Dinero interesEnSuspenso,
        Dinero saldoCapital,
        Dinero capitalVencido,
        int diasMora,
        EstadoCarteraCredito estadoCartera,
        EstadoCredito estado,
        TituloCredito tituloEnCustodia,
        IReadOnlyList<CuotaCredito> cuotas,
        IReadOnlyList<GaranteCredito> garantes) =>
        new(
            creditoId,
            numeroOperacion,
            solicitudId,
            socioId,
            productoId,
            monto,
            numeroCuotas,
            periodicidadPago,
            tipoOrigen,
            financiamientoId,
            origenOperacion,
            tipoOperacion,
            condicionMujerEmprendedora,
            destinoFinanciero,
            actividadDestino,
            parroquiaDestinoId,
            causalVinculacion,
            claseGarantia,
            fechaConcesion,
            fechaVencimiento,
            tasaNominalAnual,
            tasaEfectivaAnual,
            fechaDesembolso,
            tasaMaximaAplicada,
            interesDevengado,
            interesEnSuspenso,
            saldoCapital,
            capitalVencido,
            diasMora,
            estadoCartera,
            estado,
            tituloEnCustodia,
            [.. cuotas],
            [.. garantes]);

    public string EstadoComoTexto() => Estado switch
    {
        EstadoCredito.Concedido => "CONCEDIDO",
        EstadoCredito.Vigente => "VIGENTE",
        EstadoCredito.Cancelado => "CANCELADO",
        EstadoCredito.Castigado => "CASTIGADO",
        _ => throw new InvalidOperationException("Estado de crédito no soportado."),
    };

    public string EstadoCarteraComoTexto() => EstadoCartera switch
    {
        EstadoCarteraCredito.PorVencer => "POR_VENCER",
        EstadoCarteraCredito.NoDevenga => "NO_DEVENGA",
        EstadoCarteraCredito.Vencida => "VENCIDA",
        EstadoCarteraCredito.Castigada => "CASTIGADA",
        _ => throw new InvalidOperationException("Estado de cartera no soportado."),
    };

    public string TipoOrigenComoTexto() => TipoOrigen switch
    {
        TipoOrigenCredito.Nueva => "NUEVA",
        TipoOrigenCredito.Novacion => "NOVACION",
        TipoOrigenCredito.Refinanciamiento => "REFINANCIAMIENTO",
        TipoOrigenCredito.Reestructuracion => "REESTRUCTURACION",
        _ => throw new InvalidOperationException("Tipo de origen de crédito no soportado."),
    };

    public static Resultado<EstadoCredito> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "CONCEDIDO" => EstadoCredito.Concedido,
            "VIGENTE" => EstadoCredito.Vigente,
            "CANCELADO" => EstadoCredito.Cancelado,
            "CASTIGADO" => EstadoCredito.Castigado,
            _ => Error.Funcional("E-CRE-ESTADO-CREDITO", "El estado del crédito no es válido."),
        };

    public static Resultado<EstadoCarteraCredito> ParsearEstadoCartera(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "POR_VENCER" => EstadoCarteraCredito.PorVencer,
            "NO_DEVENGA" => EstadoCarteraCredito.NoDevenga,
            "VENCIDA" => EstadoCarteraCredito.Vencida,
            "CASTIGADA" => EstadoCarteraCredito.Castigada,
            _ => Error.Funcional("E-CRE-ESTADO-CARTERA", "El estado de cartera del crédito no es válido."),
        };

    public static Resultado<TipoOrigenCredito> ParsearTipoOrigen(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? TipoOrigenCredito.Nueva
            : (valor.Trim().ToUpperInvariant()) switch
            {
                "NUEVA" => TipoOrigenCredito.Nueva,
                "NOVACION" => TipoOrigenCredito.Novacion,
                "REFINANCIAMIENTO" => TipoOrigenCredito.Refinanciamiento,
                "REESTRUCTURACION" => TipoOrigenCredito.Reestructuracion,
                _ => Error.Funcional("E-CRE-TIPO-ORIGEN", "El tipo de origen del crédito no es válido."),
            };

    private static string NormalizarTextoCorto(string? valor, string defecto)
    {
        var limpio = string.IsNullOrWhiteSpace(valor) ? defecto : valor.Trim();
        return limpio.Length <= LongitudMaximaCampoCorto
            ? limpio
            : limpio[..LongitudMaximaCampoCorto];
    }
}

/// <summary>Resultado validado de una recuperación parcial o total sobre cartera castigada.</summary>
public sealed record ResultadoRecuperacionCastigo(
    Dinero MontoRecuperado,
    Dinero SaldoCastigadoAnterior,
    Dinero SaldoCastigadoResultante,
    bool RecuperacionTotal);
