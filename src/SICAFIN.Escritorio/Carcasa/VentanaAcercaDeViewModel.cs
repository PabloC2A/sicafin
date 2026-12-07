namespace SICAFIN.Escritorio;

/// <summary>Estado del diálogo «Acerca de SICAFIN»: el texto de AVISOS_TERCEROS.txt.</summary>
public sealed class VentanaAcercaDeViewModel
{
    /// <summary>Avisos de software de terceros que distribuye el escritorio.</summary>
    public string Avisos { get; } = AvisosTerceros.Leer();
}
