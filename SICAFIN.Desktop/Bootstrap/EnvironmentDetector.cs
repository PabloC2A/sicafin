using System;

namespace SICAFIN.Desktop.Bootstrap;

internal static class EnvironmentDetector
{
    private const string EnvironmentArg = "--environment";
    private const string DefaultEnvironmentName = "Production";

    internal static string Detectar(string[] args, Func<string, string?>? getEnvVar = null)
    {
        getEnvVar ??= Environment.GetEnvironmentVariable;

        string? desdeCli = ExtraerDeCli(args);
        if (desdeCli is not null)
        {
            return Normalizar(desdeCli);
        }

        string? sicafin = getEnvVar("SICAFIN_ENVIRONMENT");
        if (sicafin is not null)
        {
            return Normalizar(sicafin);
        }

        string? dotnet = getEnvVar("DOTNET_ENVIRONMENT");
        if (dotnet is not null)
        {
            return Normalizar(dotnet);
        }

        return DefaultEnvironmentName;
    }

    private static string? ExtraerDeCli(string[] args)
    {
        string? ultimo = null;

        for (int i = 0; i < args.Length; i++)
        {
            string actual = args[i];

            if (actual.Equals(EnvironmentArg, StringComparison.Ordinal))
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new FatalBootstrapException("Argumento '--environment' sin valor.");
                }

                ultimo = args[i + 1];
                i++;
            }
            else if (actual.StartsWith(EnvironmentArg + "=", StringComparison.Ordinal))
            {
                ultimo = actual.Substring(EnvironmentArg.Length + 1);
            }
        }

        return ultimo;
    }

    private static string Normalizar(string valor)
    {
        string recortado = valor.Trim();

        if (recortado.Equals("Development", StringComparison.OrdinalIgnoreCase))
        {
            return "Development";
        }

        if (recortado.Equals("QA", StringComparison.OrdinalIgnoreCase))
        {
            return "QA";
        }

        if (recortado.Equals("Staging", StringComparison.OrdinalIgnoreCase))
        {
            return "Staging";
        }

        if (recortado.Equals("Production", StringComparison.OrdinalIgnoreCase))
        {
            return "Production";
        }

        throw new FatalBootstrapException(
            $"Entorno no reconocido: '{valor}'. Valores válidos: Development, QA, Staging, Production.");
    }
}
