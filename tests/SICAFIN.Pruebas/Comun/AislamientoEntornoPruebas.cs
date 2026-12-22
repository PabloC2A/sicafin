using System.Runtime.CompilerServices;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Aísla la ejecución de pruebas de cualquier configuración real instalada en
/// <c>%ProgramData%\SICAFIN\configuracion\servicio\servicio.json</c> en la máquina anfitriona.
/// </summary>
internal static class AislamientoEntornoPruebas
{
    private const string VariableConfiguracionServicio = "SICAFIN_SERVICIO_CONFIG";

    [ModuleInitializer]
    internal static void Inicializar()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(VariableConfiguracionServicio)))
        {
            return;
        }

        var directorio = Path.Combine(Path.GetTempPath(), "sicafin-pruebas-entorno");
        Directory.CreateDirectory(directorio);
        var archivoVacio = Path.Combine(directorio, $"servicio-vacio-{Environment.ProcessId}.json");
        File.WriteAllText(archivoVacio, "{}");
        Environment.SetEnvironmentVariable(VariableConfiguracionServicio, archivoVacio);
    }
}
