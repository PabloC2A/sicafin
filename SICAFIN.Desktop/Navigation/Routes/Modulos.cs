namespace SICAFIN.Desktop.Navigation.Routes;

/// <summary>
/// Nombres canónicos de los módulos de la topbar. Única fuente de verdad:
/// los usan la tabla ruta→módulo (ShellNavigator.Rutas) y los indicadores
/// EsModuloX (MainShellViewModel.Rutas). Comparar ModuloActual con literales
/// sueltos rompe el resaltado en silencio: siempre usar estas constantes.
/// </summary>
public static class Modulos
{
    public const string Socios = nameof(Socios);
    public const string Creditos = nameof(Creditos);
    public const string Captaciones = nameof(Captaciones);
    public const string Caja = nameof(Caja);
    public const string Reportes = nameof(Reportes);
    public const string Contabilidad = nameof(Contabilidad);
    public const string Admin = nameof(Admin);
}
