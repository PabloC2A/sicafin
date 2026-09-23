using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using SICAFIN.Infrastructure;

namespace SICAFIN.Desktop.Bootstrap;

internal static class DatabaseSecretResolver
{
    internal static string ResolverCadenaConexion(
        IConfigurationRoot configuration,
        string environmentName,
        string[] args,
        string? rutaDbOverride = null,
        string? claveDbOverride = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environmentName);
        ArgumentNullException.ThrowIfNull(args);

        string rutaDb = ResolverRutaBaseDatos(configuration, rutaDbOverride, environmentName);
        string claveCifrado = ResolverClaveCifrado(environmentName, args, claveDbOverride);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = rutaDb,
            Password = claveCifrado,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };

        return builder.ConnectionString;
    }

    internal static string ResolverRutaBaseDatos(
        IConfigurationRoot configuration,
        string? rutaDbOverride = null,
        string? environmentName = null)
    {
        string? ruta = string.IsNullOrWhiteSpace(rutaDbOverride) ? null : rutaDbOverride.Trim();

        if (string.IsNullOrEmpty(ruta))
        {
            string? configPath = configuration["Database:Path"];
            if (!string.IsNullOrWhiteSpace(configPath))
            {
                ruta = configPath.Trim();
            }
        }

        if (string.IsNullOrEmpty(ruta))
        {
            // Sin override ni configuración explícita: separar por entorno igual que
            // RutaBaseDatos, para que el arranque Bootstrapper nunca mezcle datos
            // de QA/Staging con Development/Production.
            string entorno = string.IsNullOrWhiteSpace(environmentName)
                ? RutaBaseDatos.EntornoActual()
                : environmentName.Trim();
            ruta = RutaBaseDatos.RutaArchivoParaEntorno(entorno);
        }

        string? dir = Path.GetDirectoryName(ruta);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        return ruta;
    }

    internal static string ResolverClaveCifrado(
        string environmentName,
        string[] args,
        string? claveDbOverride = null)
    {
        // Precedencia literal:
        // 1. claveDbOverride
        string? clave = string.IsNullOrWhiteSpace(claveDbOverride) ? null : claveDbOverride.Trim();

        // 2. SICAFIN_DB_KEY
        if (string.IsNullOrEmpty(clave))
        {
            string? envKey = Environment.GetEnvironmentVariable("SICAFIN_DB_KEY");
            if (!string.IsNullOrWhiteSpace(envKey))
            {
                clave = envKey.Trim();
            }
        }

        // 3. Scan directo de args (--Database:Key[=...])
        if (string.IsNullOrEmpty(clave))
        {
            clave = ObtenerClaveDesdeArgs(args);
        }

        // 4. Fallback Development
        // Nota: RutaBaseDatos.ClaveRespaldoDesarrollo representa un valor conocido y local
        // destinado exclusivamente al entorno Development. Jamás se utilizará como fallback en Staging o Production.
        // Política gobernada estrictamente por EnvironmentName, nunca por #if DEBUG.   
        if (string.IsNullOrEmpty(clave) && string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            clave = RutaBaseDatos.ClaveRespaldoDesarrollo;
        }

        // 5. Gate final de validación Fail-Fast
        if (string.IsNullOrWhiteSpace(clave) || clave.Length < 8)
        {
            throw new FatalBootstrapException(
                $"La clave de base de datos es obligatoria para el entorno '{environmentName}' y debe contener al menos 8 caracteres.",
                exitCode: 1);
        }

        return clave;
    }

    internal static string? ObtenerClaveDesdeArgs(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            // Forma A: --Database:Key=valor
            if (arg.StartsWith("--Database:Key=", StringComparison.OrdinalIgnoreCase))
            {
                string valor = arg.Substring("--Database:Key=".Length).Trim();
                if (string.IsNullOrWhiteSpace(valor))
                {
                    throw new FatalBootstrapException("Argumento '--Database:Key=' sin valor.", exitCode: 1);
                }

                return valor;
            }

            // Forma B: --Database:Key valor
            if (string.Equals(arg, "--Database:Key", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    throw new FatalBootstrapException("Argumento '--Database:Key' sin valor.", exitCode: 1);
                }

                string siguiente = args[i + 1];
                if (siguiente.StartsWith("--", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(siguiente))
                {
                    throw new FatalBootstrapException("Argumento '--Database:Key' sin valor válido.", exitCode: 1);
                }

                return siguiente.Trim();
            }
        }

        return null;
    }
}
