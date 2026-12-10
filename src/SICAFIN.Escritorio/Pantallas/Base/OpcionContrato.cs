using System.Globalization;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Opción de selección que asocia el valor numérico de un enum de contrato con su etiqueta visible.</summary>
public sealed record OpcionContrato(int Valor, string Etiqueta)
{
    /// <summary>Crea la opción a partir de un valor de enum.</summary>
    public static OpcionContrato De<TEnum>(TEnum valor, string etiqueta)
        where TEnum : struct, Enum => new(Convert.ToInt32(valor, CultureInfo.InvariantCulture), etiqueta);

    /// <summary>Convierte la opción de nuevo al enum de contrato.</summary>
    public TEnum Como<TEnum>()
        where TEnum : struct, Enum => (TEnum)Enum.ToObject(typeof(TEnum), Valor);

    /// <summary>Resuelve la etiqueta legible asociada a un valor de enum en una colección de opciones.</summary>
    public static string EtiquetaDe<TEnum>(IEnumerable<OpcionContrato> opciones, TEnum valor, string porDefecto = "—")
        where TEnum : struct, Enum
    {
        var codigo = Convert.ToInt32(valor, CultureInfo.InvariantCulture);
        foreach (var opcion in opciones)
        {
            if (opcion.Valor == codigo)
            {
                return opcion.Etiqueta;
            }
        }

        return porDefecto;
    }
}
