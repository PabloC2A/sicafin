using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Utilidades administrativas explícitas de línea de comandos para aprovisionamiento local y despliegue
/// (<c>--inicializar-base</c> y <c>--huella-spki</c>), sin iniciar Kestrel.
/// </summary>
internal static class HerramientasConsola
{
    internal static bool IntentarEjecutar(string[] args, out int codigoSalida)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Any(static a => string.Equals(a, "--inicializar-base", StringComparison.OrdinalIgnoreCase)))
        {
            codigoSalida = EjecutarInicializarBase(args);
            return true;
        }

        if (args.Any(static a => string.Equals(a, "--huella-spki", StringComparison.OrdinalIgnoreCase)))
        {
            codigoSalida = EjecutarHuellaSpki(args);
            return true;
        }

        codigoSalida = 0;
        return false;
    }

    internal static string CalcularHuellaSpkiDesdeArchivo(string rutaCertificado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaCertificado);
        var ruta = Path.GetFullPath(rutaCertificado);
        if (!File.Exists(ruta))
        {
            throw new FileNotFoundException("No se encontró el archivo de certificado público indicado.", ruta);
        }

        using var certificado = X509CertificateLoader.LoadCertificateFromFile(ruta);
        var spki = certificado.PublicKey.ExportSubjectPublicKeyInfo();
        return Convert.ToHexStringLower(SHA256.HashData(spki));
    }

    private static int EjecutarInicializarBase(string[] args)
    {
        var filtrados = args
            .Where(static a => !string.Equals(a, "--inicializar-base", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var configuracion = new ConfigurationBuilder()
            .AddCommandLine(filtrados)
            .Build();

        var rutaSemilla = configuracion["Semilla"];
        var rutaBase = configuracion["Datos:RutaBase"];
        var claveBase = configuracion["Datos:ClaveBase"];
        var proteccionTexto = configuracion["Datos:Proteccion"] ?? nameof(ProteccionClave.Dpapi);
        var entorno = configuracion["environment"] ?? configuracion["DOTNET_ENVIRONMENT"] ?? "Production";

        if (string.IsNullOrWhiteSpace(rutaSemilla) || string.IsNullOrWhiteSpace(rutaBase))
        {
            Console.Error.WriteLine("Uso: SICAFIN.Servicio --inicializar-base --Semilla=<ruta> --Datos:RutaBase=<destino> --Datos:ClaveBase=<clave> [--Datos:Proteccion=Dpapi|Ninguna]");
            return 2;
        }

        var proteccionNormalizada = proteccionTexto.Trim();
        if (!Enum.GetNames<ProteccionClave>().Any(n => string.Equals(n, proteccionNormalizada, StringComparison.OrdinalIgnoreCase))
            || !Enum.TryParse<ProteccionClave>(proteccionNormalizada, ignoreCase: true, out var proteccion))
        {
            Console.Error.WriteLine("Valor no válido en Datos:Proteccion; use 'Dpapi' o 'Ninguna'.");
            return 2;
        }

        if (proteccion == ProteccionClave.Ninguna
            && !string.Equals(entorno, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("No se permite Datos:Proteccion=Ninguna fuera del entorno Development; proteja Datos:ClaveBase con DPAPI.");
            return 2;
        }

        var opciones = new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = claveBase,
            Proteccion = proteccion,
            VersionEsquemaEsperada = configuracion.GetValue("Datos:VersionEsquemaEsperada", FabricaConexiones.VersionEsquemaActual),
        };

        FabricaConexiones.InicializarBaseCifradaDesdeSemilla(rutaSemilla, opciones);
        Console.WriteLine($"Base cifrada SQLite3MC inicializada y verificada en: {Path.GetFullPath(rutaBase)}");
        return 0;
    }

    private static int EjecutarHuellaSpki(string[] args)
    {
        var filtrados = args
            .Where(static a => !string.Equals(a, "--huella-spki", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var configuracion = new ConfigurationBuilder()
            .AddCommandLine(filtrados)
            .Build();

        var ruta = configuracion["Certificado"];
        if (string.IsNullOrWhiteSpace(ruta))
        {
            Console.Error.WriteLine("Uso: SICAFIN.Servicio --huella-spki --Certificado=<ruta.cer>");
            return 2;
        }

        Console.WriteLine(CalcularHuellaSpkiDesdeArchivo(ruta));
        return 0;
    }
}
