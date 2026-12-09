using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Productos;

/// <summary>
/// Requisito documental configurado para un producto de crédito (<c>cre_requisito_documental</c>;
/// <c>SCRUM-68</c>).
/// </summary>
public sealed class RequisitoDocumental
{
    /// <summary>Longitud máxima del nombre del documento en base de datos.</summary>
    public const int LongitudMaximaDocumento = 200;

    private RequisitoDocumental(
        Guid requisitoDocumentalId,
        Guid productoId,
        string documento,
        bool obligatorio,
        bool aplicaGarante)
    {
        RequisitoDocumentalId = requisitoDocumentalId;
        ProductoId = productoId;
        Documento = documento;
        Obligatorio = obligatorio;
        AplicaGarante = aplicaGarante;
    }

    /// <summary>Identificador único del requisito (<c>cre_requisito_documental.requisito_documental_id</c>).</summary>
    public Guid RequisitoDocumentalId { get; }

    /// <summary>Identificador del producto de crédito asociado.</summary>
    public Guid ProductoId { get; }

    /// <summary>Nombre descriptivo del documento exigido.</summary>
    public string Documento { get; }

    /// <summary>Indica si el documento es obligatorio para completar el expediente.</summary>
    public bool Obligatorio { get; }

    /// <summary>Indica si el requisito aplica cuando la operación exige garante.</summary>
    public bool AplicaGarante { get; }

    /// <summary>Crea y valida un requisito documental de producto de crédito.</summary>
    public static Resultado<RequisitoDocumental> Crear(
        Guid requisitoDocumentalId,
        Guid productoId,
        string documento,
        bool obligatorio,
        bool aplicaGarante)
    {
        if (requisitoDocumentalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-ID",
                "El identificador del requisito documental es obligatorio.");
        }

        if (productoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-ID",
                "El identificador del producto de crédito es obligatorio.");
        }

        var documentoLimpio = documento?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(documentoLimpio) || documentoLimpio.Length > LongitudMaximaDocumento)
        {
            return Error.Funcional(
                "E-CRE-REQUISITO-DOCUMENTO",
                "La descripción del requisito documental es obligatoria y no debe superar los 200 caracteres.");
        }

        return new RequisitoDocumental(
            requisitoDocumentalId,
            productoId,
            documentoLimpio,
            obligatorio,
            aplicaGarante);
    }

    /// <summary>Reconstruye un requisito documental desde persistencia confiable.</summary>
    public static RequisitoDocumental Reconstruir(
        Guid requisitoDocumentalId,
        Guid productoId,
        string documento,
        bool obligatorio,
        bool aplicaGarante) =>
        new(requisitoDocumentalId, productoId, documento, obligatorio, aplicaGarante);
}
