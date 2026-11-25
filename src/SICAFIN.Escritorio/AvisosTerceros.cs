namespace SICAFIN.Escritorio;

/// <summary>Avisos de software de terceros incrustados al compilar (U-00 CA-10, DEC-88).</summary>
public static class AvisosTerceros
{
    /// <summary>Nombre del recurso incrustado.</summary>
    public const string NombreRecurso = "AVISOS_TERCEROS.txt";

    /// <summary>Devuelve el texto completo de <c>AVISOS_TERCEROS.txt</c>.</summary>
    public static string Leer()
    {
        using var flujo = typeof(AvisosTerceros).Assembly.GetManifestResourceStream(NombreRecurso)
            ?? throw new InvalidOperationException("La compilación no incrustó AVISOS_TERCEROS.txt.");
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }
}
