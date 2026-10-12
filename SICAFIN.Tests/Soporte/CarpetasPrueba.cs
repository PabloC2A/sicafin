using System.Runtime.CompilerServices;

namespace SICAFIN.Tests.Soporte;

/// <summary>
/// Carpeta de trabajo de la corrida. Las pruebas escriben sus bases y sus logs bajo una sola raíz
/// (<c>%TEMP%\sicafin-pruebas\AAAAMMDD-HHmmss-pid</c>) en vez de dejar carpetas sueltas en <c>%TEMP%</c>. Al terminar el
/// proceso la raíz se borra, salvo que <c>SICAFIN_CONSERVAR_PRUEBAS=1</c> pida conservarla para depurar un fallo.
/// </summary>
internal static class CarpetasPrueba
{
    /// <summary>Variable que conserva la carpeta de la corrida al terminar, para revisar los logs de un fallo.</summary>
    public const string VariableConservar = "SICAFIN_CONSERVAR_PRUEBAS";

    private static readonly Lazy<string> raiz = new(CrearRaiz);

    /// <summary>Raíz de la corrida: todas las carpetas de prueba cuelgan de aquí.</summary>
    public static string Raiz => raiz.Value;

    /// <summary>Carpeta nueva y única para un caso (base, logs, archivos temporales) con el nombre dado.</summary>
    public static string NuevoCaso(string nombre)
    {
        var caso = Path.Combine(Raiz, $"{Sanear(nombre)}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(caso);
        return caso;
    }

    private static string CrearRaiz()
    {
        var padre = Path.Combine(Path.GetTempPath(), "sicafin-pruebas");
        Directory.CreateDirectory(padre);
        BorrarRaicesAntiguas(padre);

        var ruta = Path.Combine(padre, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}");
        Directory.CreateDirectory(ruta);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => BorrarSiNoSeConserva(ruta);
        return ruta;
    }

    /// <summary>
    /// Una corrida que terminó mal puede dejar su raíz: un archivo que sigue abierto impide borrarla al salir. Las de más de
    /// 12 horas ya no las usa nadie; las recientes se respetan, porque otra corrida puede estar en curso.
    /// </summary>
    private static void BorrarRaicesAntiguas(string padre)
    {
        foreach (var carpeta in Directory.GetDirectories(padre))
        {
            if (DateTime.Now - Directory.GetLastWriteTime(carpeta) < TimeSpan.FromHours(12))
                continue;
            try { Directory.Delete(carpeta, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Borra la carpeta de un caso al terminar, salvo que la corrida la conserve. Quien llama cierra antes las conexiones
    /// de su base: en Windows, un archivo con una conexión abierta no se borra.
    /// </summary>
    public static void Liberar(string carpeta)
    {
        if (Conservar || !Directory.Exists(carpeta))
            return;
        Directory.Delete(carpeta, recursive: true);
    }

    /// <summary>¿La corrida pide conservar sus carpetas (p. ej. para revisar los logs de un fallo)?</summary>
    public static bool Conservar => Environment.GetEnvironmentVariable(VariableConservar) == "1";

    private static void BorrarSiNoSeConserva(string ruta)
    {
        if (Conservar)
            return;

        // Al salir del proceso el pool no tiene dueño: se cierra para que ningún archivo quede abierto. Un fallo de borrado
        // no debe tumbar la corrida; lo que quede lo borra la siguiente.
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(ruta, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string Sanear(string nombre)
    {
        var invalidos = Path.GetInvalidFileNameChars();
        return string.Concat(nombre.Select(c => invalidos.Contains(c) ? '_' : c));
    }
}

/// <summary>
/// Nivel de log de las pruebas. Desarrollo registra en Debug y cada consulta de Entity Framework llenaba el archivo de
/// logs de su caso (unas 23 mil líneas en una jornada). Con Information se conservan los mensajes del arranque que las
/// pruebas leen, y se deja de escribir el detalle de EF. Se fija sólo si el entorno no trae ya el nivel, para que un
/// diagnóstico pueda cambiarlo.
/// </summary>
internal static class ConfiguracionPruebas
{
    /// <summary>Variable de entorno que fija el nivel de log de la suite (la lee la configuración de la aplicación).</summary>
    public const string ClaveNivel = "SICAFIN_Serilog__MinimumLevel__Default";

    [ModuleInitializer]
    internal static void FijarNivelDeLog()
    {
        if (Environment.GetEnvironmentVariable(ClaveNivel) is null)
            Environment.SetEnvironmentVariable(ClaveNivel, "Information");
    }
}
