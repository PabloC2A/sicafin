using Avalonia.Data.Converters;

namespace SICAFIN.Desktop.Presentation.Formatting;

/// <summary>Etiquetas del formulario y la ficha, conservando los códigos del contrato.</summary>
public static class ParentescoSocioUi
{
    public static FuncValueConverter<string?, string> NombreConverter { get; } = new(Nombre);

    public static string Nombre(string? codigo) => codigo switch
    {
        "Conyuge" => "Cónyuge", "Hijo" => "Hijo/a", "Hermano" => "Hermano/a",
        "ReferenciaPersonal" => "Referencia", "Otro" => "Otro familiar", _ => codigo ?? "—"
    };

    public static string Codigo(string nombre) => nombre switch
    {
        "Cónyuge" => "Conyuge", "Hijo/a" => "Hijo", "Hermano/a" => "Hermano",
        "Referencia" => "ReferenciaPersonal", "Otro familiar" => "Otro", _ => nombre
    };
}
