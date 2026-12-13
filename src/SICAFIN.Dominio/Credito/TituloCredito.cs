using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Credito;

/// <summary>Tipos de título valor permitidos por <c>cre_titulo_credito.tipo</c>.</summary>
public enum TipoTituloCredito
{
    Pagare,
    Letra,
}

/// <summary>
/// Título valor en custodia vinculado al crédito concedido (<c>cre_titulo_credito</c>).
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
