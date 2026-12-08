namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción de selección que asocia el valor numérico de un enum de contrato con su etiqueta visible.</summary>
public sealed record OpcionContrato(int Valor, string Etiqueta)
{
    /// <summary>Crea la opción a partir de un valor de enum.</summary>
    public static OpcionContrato De<TEnum>(TEnum valor, string etiqueta)
        where TEnum : struct, Enum => new(Convert.ToInt32(valor, System.Globalization.CultureInfo.InvariantCulture), etiqueta);

    /// <summary>Convierte la opción de nuevo al enum de contrato.</summary>
    public TEnum Como<TEnum>()
        where TEnum : struct, Enum => (TEnum)Enum.ToObject(typeof(TEnum), Valor);
}
