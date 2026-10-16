namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>
/// Límites defensivos de los formularios de credenciales en Desktop.
/// Las reglas autoritativas siguen viviendo en Application; estos valores evitan
/// entradas desmedidas y mantienen login, alta de usuario y cambio de clave alineados.
/// </summary>
public static class PoliticaCredencialesUi
{
    public const int LongitudMinimaClave = 6;
    public const int LongitudMaximaClave = 128;
    public const int LongitudMaximaCodigo = 30;
    public const int LongitudMaximaNombres = 100;
}
