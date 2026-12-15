using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Convenciones de rutas de máquina para separar binarios inmutables (<c>Program Files</c>)
/// de configuración y datos operativos (<c>%ProgramData%\SICAFIN</c>).
/// </summary>
internal static class RutasOperativas
{
    /// <summary>Variable de entorno opcional para señalar un archivo de configuración explícito del servicio.</summary>
    internal const string VariableConfiguracionServicio = "SICAFIN_SERVICIO_CONFIG";

    /// <summary>Nombre del archivo de configuración de máquina del servicio.</summary>
    internal const string ArchivoConfiguracionServicio = "servicio.json";

    /// <summary>
    /// Resuelve la ruta del archivo JSON de configuración externa del servicio.
    /// Si <paramref name="rutaExplicita"/> está definida, exige que exista (Fail Fast).
    /// En entorno distinto a <c>Development</c>, busca la ruta estándar bajo
    /// <c>%ProgramData%\SICAFIN\configuracion\servicio\servicio.json</c>.
    /// </summary>
    internal static string? ResolverRutaConfiguracionServicio(
        string? rutaExplicita,
        string? rutaProgramData,
        bool esDesarrollo)
    {
        if (!string.IsNullOrWhiteSpace(rutaExplicita))
        {
            var rutaNormalizada = Path.GetFullPath(rutaExplicita.Trim());
            if (!File.Exists(rutaNormalizada))
            {
                throw new InvalidOperationException(
                    $"La variable {VariableConfiguracionServicio} apunta a un archivo inexistente: '{rutaNormalizada}'.");
            }

            return rutaNormalizada;
        }

        if (esDesarrollo || string.IsNullOrWhiteSpace(rutaProgramData))
        {
            return null;
        }

        var rutaMaquina = Path.Combine(
            rutaProgramData,
            "SICAFIN",
            "configuracion",
            "servicio",
            ArchivoConfiguracionServicio);

        return File.Exists(rutaMaquina) ? rutaMaquina : null;
    }

    /// <summary>
    /// Inserta la configuración externa de máquina en <paramref name="configuracion"/> manteniendo
    /// la precedencia oficial: <c>appsettings.json</c> &lt; <c>servicio.json</c> &lt; variables de entorno &lt; argumentos CLI.
    /// </summary>
    internal static void RegistrarConfiguracionExterna(
        IConfigurationBuilder configuracion,
        IHostEnvironment entorno,
        Func<string, string?>? leerVariableEntorno = null,
        string? rutaProgramData = null)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(entorno);

        var lectorEntorno = leerVariableEntorno ?? Environment.GetEnvironmentVariable;
        var baseProgramData = rutaProgramData ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var ruta = ResolverRutaConfiguracionServicio(
            lectorEntorno(VariableConfiguracionServicio),
            baseProgramData,
            entorno.IsDevelopment());

        if (ruta is null)
        {
            return;
        }

        var fuente = new JsonConfigurationSource
        {
            Path = ruta,
            Optional = false,
            ReloadOnChange = false,
        };
        fuente.ResolveFileProvider();

        var ultimoJson = -1;
        for (var i = 0; i < configuracion.Sources.Count; i++)
        {
            if (configuracion.Sources[i] is JsonConfigurationSource)
            {
                ultimoJson = i;
            }
        }

        int indiceInsercion;
        if (ultimoJson >= 0)
        {
            indiceInsercion = ultimoJson + 1;
        }
        else
        {
            indiceInsercion = configuracion.Sources.Count;
            for (var i = 0; i < configuracion.Sources.Count; i++)
            {
                if (configuracion.Sources[i] is EnvironmentVariablesConfigurationSource or CommandLineConfigurationSource)
                {
                    indiceInsercion = i;
                    break;
                }
            }
        }

        configuracion.Sources.Insert(indiceInsercion, fuente);
    }
}
