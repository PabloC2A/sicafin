using System;

namespace SICAFIN.Desktop.Bootstrap;

internal static class IdentitySecretResolver
{
    public const string DefaultDevelopmentAdminPassword = "admin123";
    public const int MinPasswordLength = 8;

    internal readonly record struct ResolucionResultado(string ClaveAdmin, bool EsFallbackDesarrollo);

    internal static ResolucionResultado ResolverClaveAdminInicial(
        string environmentName,
        string[] args,
        string? claveAdminOverride)
    {
        ArgumentNullException.ThrowIfNull(environmentName);
        ArgumentNullException.ThrowIfNull(args);

        // 1. Override programático (prioridad máxima para tests)
        if (!string.IsNullOrWhiteSpace(claveAdminOverride))
        {
            ValidarLongitud(claveAdminOverride, environmentName);
            return new ResolucionResultado(claveAdminOverride.Trim(), EsFallbackDesarrollo: false);
        }

        // 2. Variable de entorno SO canónica: SICAFIN_ADMIN_KEY
        string? envKey = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_KEY");
        if (string.IsNullOrWhiteSpace(envKey))
        {
            // 3. Variable de entorno SO alias de compatibilidad: SICAFIN_ADMIN_PASSWORD
            envKey = Environment.GetEnvironmentVariable("SICAFIN_ADMIN_PASSWORD");
        }

        if (!string.IsNullOrWhiteSpace(envKey))
        {
            ValidarLongitud(envKey, environmentName);
            return new ResolucionResultado(envKey.Trim(), EsFallbackDesarrollo: false);
        }

        // 4. Argumento CLI directo: --Admin:Password=<valor> o --Admin:Password <valor>
        //    (y sinónimo: --Admin:InitialPassword). Gana el primero encontrado en orden de escaneo.
        string? cliKey = ExtraerArgumentoCli(args, ["--Admin:Password", "--Admin:InitialPassword"]);
        if (!string.IsNullOrWhiteSpace(cliKey))
        {
            ValidarLongitud(cliKey, environmentName);
            return new ResolucionResultado(cliKey.Trim(), EsFallbackDesarrollo: false);
        }

        // 5. Fallback exclusivo en Development
        if (string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            return new ResolucionResultado(DefaultDevelopmentAdminPassword, EsFallbackDesarrollo: true);
        }

        // 6. Fail-Fast en cualquier otro entorno (QA, Staging, Production)
        throw new FatalBootstrapException(
            $"Falta la clave administrativa inicial para el aprovisionamiento en entorno '{environmentName}'. " +
            "Proporcione la variable de entorno SICAFIN_ADMIN_KEY o el argumento CLI --Admin:Password.",
            exitCode: 1);
    }

    private static void ValidarLongitud(string clave, string environmentName)
    {
        if (clave.Trim().Length < MinPasswordLength)
        {
            throw new FatalBootstrapException(
                $"La clave del usuario administrador provista en entorno '{environmentName}' tiene menos de {MinPasswordLength} caracteres. Longitud mínima requerida: {MinPasswordLength}.",
                exitCode: 1);
        }
    }

    private static string? ExtraerArgumentoCli(string[] args, string[] prefijos)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            foreach (var prefijo in prefijos)
            {
                // Forma A: --Prefijo=valor
                if (arg.StartsWith(prefijo + "=", StringComparison.OrdinalIgnoreCase))
                {
                    string valor = arg.Substring(prefijo.Length + 1).Trim();
                    if (string.IsNullOrWhiteSpace(valor))
                    {
                        throw new FatalBootstrapException($"Argumento '{prefijo}=' sin valor.", exitCode: 1);
                    }
                    return valor;
                }

                // Forma B: --Prefijo valor
                if (string.Equals(arg, prefijo, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 >= args.Length)
                    {
                        throw new FatalBootstrapException($"Argumento '{prefijo}' sin valor.", exitCode: 1);
                    }

                    string siguiente = args[i + 1];
                    if (siguiente.StartsWith("--", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(siguiente))
                    {
                        throw new FatalBootstrapException($"Argumento '{prefijo}' sin valor válido.", exitCode: 1);
                    }

                    return siguiente.Trim();
                }
            }
        }

        return null;
    }
}
