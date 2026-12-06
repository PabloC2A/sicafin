using System.Globalization;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Dominio.Credito;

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
    public Tasa TasaEfectivaAnual { get; }
    public DateOnly? FechaDesembolso { get; }
    public Tasa? TasaMaximaAplicada { get; }
    public Dinero InteresDevengado { get; }
    public Dinero InteresEnSuspenso { get; }
    public Dinero SaldoCapital { get; }
    public Dinero CapitalVencido { get; }
    public int DiasMora { get; }
    public EstadoCarteraCredito EstadoCartera { get; }
    public EstadoCredito Estado { get; }
    public TituloCredito TituloEnCustodia { get; }
    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas;
    public IReadOnlyList<GaranteCredito> Garantes => _garantes;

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
        IReadOnlyList<DatosGaranteConcesion>? garantes = null)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(producto);
        ArgumentNullException.ThrowIfNull(segmento);
        ArgumentNullException.ThrowIfNull(manual);
        ArgumentNullException.ThrowIfNull(metodoAmortizacion);

        if (creditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CREDITO-ID", "El identificador del crédito es obligatorio.");
        }

        if (solicitud.Estado != EstadoSolicitudCredito.Aprobada)
        {
            return Error.Funcional(
                "E-CRE-SOLICITUD-ESTADO",
                "Solo se puede conceder un crédito a partir de una solicitud en estado APROBADA.");
        }

        if (solicitud.ResolucionId is null || solicitud.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-SIN-RESOLUCION",
                "La solicitud aprobada requiere una resolución de comité para conceder el crédito.");
        }

        if (solicitud.ProductoId != producto.ProductoId)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-INCONSISTENTE",
                "El producto de crédito no corresponde a la solicitud aprobada.");
        }

        if (producto.Estado != EstadoProductoFinanciero.Activo)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ACTIVO",
                "El producto de crédito debe estar ACTIVO para formalizar la concesión.");
        }

        if (producto.SegmentoId != segmento.SegmentoId)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-MISMATCH",
                "El segmento de crédito no corresponde al producto configurado.");
        }

        if (fechaConcesion == default)
        {
            return Error.Funcional("E-REG-013", "No existe fecha operativa abierta para conceder el crédito.");
        }

        var numeroLimpio = (numeroOperacion ?? string.Empty).Trim();
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaNumeroOperacion)
        {
            return Error.Funcional(
                "E-CRE-NUMERO-OPERACION",
                $"El número de operación es obligatorio y no supera {LongitudMaximaNumeroOperacion} caracteres.");
        }

        var parroquiaLimpia = (parroquiaDestinoId ?? string.Empty).Trim();
        if (parroquiaLimpia.Length == 0 || parroquiaLimpia.Length > LongitudMaximaCampoCorto)
        {
            return Error.Funcional(
                "E-CRE-PARROQUIA-DESTINO",
                $"La parroquia de destino es obligatoria y no supera {LongitudMaximaCampoCorto} caracteres.");
        }

        var claseGarantiaLimpia = (claseGarantia ?? "GQ").Trim().ToUpper(CultureInfo.InvariantCulture);
        if (claseGarantiaLimpia is not ("GQ" or "GR"))
        {
            return Error.Funcional("E-CRE-CLASE-GARANTIA", "La clase de garantía debe ser GQ o GR.");
        }

        var condicionLimpia = (condicionMujerEmprendedora ?? "NA").Trim().ToUpper(CultureInfo.InvariantCulture);
        if (condicionLimpia is not ("MEF" or "MEN" or "NA"))
        {
            return Error.Funcional(
                "E-CRE-CONDICION-MEF",
                "La condición de mujer emprendedora debe ser MEF, MEN o NA.");
        }

        var periodicidadLimpia = NormalizarTextoCorto(periodicidadPago, "MENSUAL");
        var origenLimpio = NormalizarTextoCorto(origenOperacion, "PROPIO");
        var tipoOperacionLimpio = NormalizarTextoCorto(tipoOperacion, "CREDITO");
        var destinoFinancieroLimpio = NormalizarTextoCorto(destinoFinanciero, segmento.Codigo);
        var actividadDestinoLimpia = NormalizarTextoCorto(actividadDestino, "GENERAL");
        var causalLimpia = string.IsNullOrWhiteSpace(causalVinculacion)
            ? null
            : NormalizarTextoCorto(causalVinculacion, string.Empty);

        var entradaGarantes = garantes ?? [];
        if (entradaGarantes.Count < producto.GarantesRequeridos)
        {
            return Error.Funcional(
                "E-CRE-GARANTES-INSUFICIENTES",
                $"El producto exige al menos {producto.GarantesRequeridos} garante(s) solidario(s) para conceder el crédito.");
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
                solicitud.SocioId,
                item.PctBloqueo);
            if (garanteRes.EsFallo)
            {
                return garanteRes.Error;
            }

            garantesCreados.Add(garanteRes.Valor);
        }

        var tasaNominalRes = manual.TasaPara(
            producto,
            solicitud.Monto,
            solicitud.PlazoMeses,
            claseGarantiaLimpia,
            solicitud.Destino,
            fechaConcesion,
            solicitud.VersionManualId,
            segmento);
        if (tasaNominalRes.EsFallo)
        {
            return tasaNominalRes.Error;
        }

        var tasaNominal = tasaNominalRes.Valor;
        var encajeCentavos = solicitud.Monto.AplicarTasa(producto.PctEncaje);
        var cargos = cargosIniciales ?? Dinero.Cero;
        if (cargos.Centavos < 0)
        {
            return Error.Funcional("E-CRE-CARGOS-INVALIDOS", "Los cargos iniciales no pueden ser negativos.");
        }

        var retencionesTotales = encajeCentavos + cargos;
        var tablaRes = metodoAmortizacion.GenerarTabla(
            creditoId,
            solicitud.Monto,
            solicitud.PlazoMeses,
            tasaNominal,
            baseDiasAnio,
            fechaConcesion,
            fechaPrimerVencimiento,
            retencionesTotales);
        if (tablaRes.EsFallo)
        {
            return tablaRes.Error;
        }

        var tabla = tablaRes.Valor;

        // CA-2 y CA-7: la tasa efectiva anual (TIE) incluyendo retenciones/encaje no puede superar la máxima vigente del segmento.
        var validacionTie = segmento.VerificarTasaPermitida(tabla.TasaEfectivaAnual, fechaConcesion);
        if (validacionTie.EsFallo)
        {
            return Error.Funcional(
                validacionTie.Error.Codigo,
                $"La tasa efectiva anual ({tabla.TasaEfectivaAnual}) supera la tasa máxima vigente del segmento '{segmento.Codigo}' ({validacionTie.Error.Mensaje}).");
        }

        var tituloRes = TituloCredito.Crear(
            Guid.CreateVersion7(),
            creditoId,
            tipoTitulo,
            numeroPagare,
            fechaConcesion,
            custodioPagare,
            archivoPagareId);
        if (tituloRes.EsFallo)
        {
            return tituloRes.Error;
        }

        return new Credito(
            creditoId,
            numeroLimpio,
            solicitud.SolicitudId,
            solicitud.SocioId,
            producto.ProductoId,
            solicitud.Monto,
            solicitud.PlazoMeses,
            periodicidadLimpia,
            tipoOrigen,
            financiamientoId,
            origenLimpio,
            tipoOperacionLimpio,
            condicionLimpia,
            destinoFinancieroLimpio,
            actividadDestinoLimpia,
            parroquiaLimpia,
            causalLimpia,
            claseGarantiaLimpia,
            fechaConcesion,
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
            garantesCreados);
    }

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
