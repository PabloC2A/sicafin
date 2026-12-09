using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.GestionDocumental;

/// <summary>Soporte físico o digital de custodia documental en <c>aud_politica_retencion</c>.</summary>
public enum SoporteRetencion
{
    Fisico,
    Digital,
}

/// <summary>
/// Política de retención documental exigida por norma para conservar evidencias y registros
/// (<c>aud_politica_retencion</c>; SCRUM-36 Flujo 1a / CA-2).
/// </summary>
public sealed class PoliticaRetencion
{
    public const int LongitudMaximaTexto = 200;

    private PoliticaRetencion(
        Guid politicaRetencionId,
        string tipoRegistro,
        SoporteRetencion soporte,
        string eventoInicio,
        int anios,
        Guid articuloId)
    {
        PoliticaRetencionId = politicaRetencionId;
        TipoRegistro = tipoRegistro;
        Soporte = soporte;
        EventoInicio = eventoInicio;
        Anios = anios;
        ArticuloId = articuloId;
    }

    public Guid PoliticaRetencionId { get; }

    public string TipoRegistro { get; }

    public SoporteRetencion Soporte { get; }

    public string EventoInicio { get; }

    public int Anios { get; }

    public Guid ArticuloId { get; }

    /// <summary>Crea una política de retención documental validando sus invariantes y base normativa.</summary>
    public static Resultado<PoliticaRetencion> Crear(
        Guid politicaRetencionId,
        string tipoRegistro,
        SoporteRetencion soporte,
        string eventoInicio,
        int anios,
        Guid articuloId)
    {
        if (politicaRetencionId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-POLITICA-INVALIDA", "El identificador de la política de retención es obligatorio.");
        }

        if (articuloId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-POLITICA-ARTICULO", "La política de retención debe vincularse a un artículo normativo vigente.");
        }

        if (string.IsNullOrWhiteSpace(tipoRegistro))
        {
            return Error.Funcional("E-AUD-POLITICA-TIPO", "El tipo de registro documental es obligatorio.");
        }

        var tipoLimpio = tipoRegistro.Trim();
        if (tipoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AUD-POLITICA-TIPO", $"El tipo de registro no puede superar {LongitudMaximaTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(eventoInicio))
        {
            return Error.Funcional("E-AUD-POLITICA-EVENTO", "El evento de inicio del cómputo de retención es obligatorio.");
        }

        var eventoLimpio = eventoInicio.Trim();
        if (eventoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AUD-POLITICA-EVENTO", $"El evento de inicio no puede superar {LongitudMaximaTexto} caracteres.");
        }

        if (anios < 0)
        {
            return Error.Funcional("E-AUD-POLITICA-ANIOS", "El plazo en años de retención debe ser mayor o igual a cero.");
        }

        return new PoliticaRetencion(politicaRetencionId, tipoLimpio, soporte, eventoLimpio, anios, articuloId);
    }

    /// <summary>Reconstruye una política de retención desde <c>aud_politica_retencion</c>.</summary>
    public static PoliticaRetencion Reconstruir(
        Guid politicaRetencionId,
        string tipoRegistro,
        SoporteRetencion soporte,
        string eventoInicio,
        int anios,
        Guid articuloId) =>
        new(politicaRetencionId, tipoRegistro, soporte, eventoInicio, anios, articuloId);

    /// <summary>Convierte texto persistido o externo a <see cref="SoporteRetencion"/>.</summary>
    public static Resultado<SoporteRetencion> ParsearSoporte(string valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return Error.Funcional("E-AUD-POLITICA-SOPORTE", "El soporte documental es obligatorio (FISICO o DIGITAL).");
        }

        return valor.Trim().ToUpperInvariant() switch
        {
            "FISICO" => SoporteRetencion.Fisico,
            "DIGITAL" => SoporteRetencion.Digital,
            _ => Error.Funcional("E-AUD-POLITICA-SOPORTE", "El soporte documental debe ser FISICO o DIGITAL."),
        };
    }

    /// <summary>Devuelve la representación textual persistida del soporte.</summary>
    public string SoporteComoTexto() => Soporte switch
    {
        SoporteRetencion.Fisico => "FISICO",
        SoporteRetencion.Digital => "DIGITAL",
        _ => throw new InvalidOperationException($"Soporte no soportado: {Soporte}"),
    };
}
