using System.Formats.Asn1;
using System.Net;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Configuración del host Kestrel/gRPC sobre HTTP/2 y TLS con límites de mensaje &gt;= 32 MB,
/// limitación de tasa (<c>Microsoft.AspNetCore.RateLimiting</c>) y registro de eventos de Windows
/// (U-01 CA-7, CA-14, ADR-032).
/// </summary>
public static class ServidorGrpc
{
    /// <summary>Puerto TLS predeterminado para comunicación LAN de ventanilla (ADR-032).</summary>
    public const int PuertoPredeterminado = 5443;

    /// <summary>Límite explícito de tamaño de mensajes gRPC (32 MB).</summary>
    public const int LimiteMensajeBytes = 32 * 1024 * 1024;

    /// <summary>Nombre de la política de limitación de tasa para endpoints de autenticación.</summary>
    public const string PoliticaTasaAutenticacion = "autenticacion";

    /// <summary>Nombre de la política de limitación de tasa para operaciones críticas.</summary>
    public const string PoliticaTasaCriticos = "criticos";

    private const string OidSubjectAlternativeName = "2.5.29.17";
    private static readonly byte[] EntropiaCertificado = "SICAFIN.Servicio.CertificadoTls.v1"u8.ToArray();

    /// <summary>Configura gRPC, TLS opcional desde configuración, limitación de tasa y registro.</summary>
    public static void Configurar(WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (OperatingSystem.IsWindows())
        {
            ConfigurarVisorEventosWindows(builder.Logging);
        }

        ConfigurarCertificadoTls(builder);

        builder.Services.AddGrpc(opciones =>
        {
            opciones.MaxReceiveMessageSize = LimiteMensajeBytes;
            opciones.MaxSendMessageSize = LimiteMensajeBytes;
            opciones.EnableDetailedErrors = false;
            opciones.Interceptors.Add<ValidadorSesion>();
        });

        var limiteAuth = Math.Max(1, builder.Configuration.GetValue("Seguridad:LimiteTasa:AutenticacionPorMinuto", 10));
        var limiteCriticos = Math.Max(1, builder.Configuration.GetValue("Seguridad:LimiteTasa:CriticosPorMinuto", 120));

        builder.Services.AddRateLimiter(opciones =>
        {
            opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opciones.OnRejected = (contexto, _) =>
            {
                var respuesta = contexto.HttpContext.Response;
                if (!respuesta.HasStarted)
                {
                    if (contexto.HttpContext.Request.ContentType?.StartsWith("application/grpc", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        respuesta.StatusCode = StatusCodes.Status200OK;
                        respuesta.ContentType = "application/grpc";
                        respuesta.Headers["grpc-status"] = "8"; // ResourceExhausted: nunca dispara reintento de transporte
                        respuesta.Headers["grpc-message"] = Uri.EscapeDataString("E-SEG-LIMITE-TASA: Demasiadas solicitudes; intente más tarde.");
                        respuesta.Headers["codigo-error"] = "E-SEG-LIMITE-TASA";
                    }
                    else
                    {
                        respuesta.StatusCode = StatusCodes.Status429TooManyRequests;
                    }
                }

                return ValueTask.CompletedTask;
            };

            opciones.AddPolicy(PoliticaTasaAutenticacion, contexto =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ObtenerClaveIp(contexto),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limiteAuth,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));

            opciones.AddPolicy(PoliticaTasaCriticos, contexto =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ObtenerClaveIp(contexto),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limiteCriticos,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    }));
        });
    }

    /// <summary>
    /// Verifica que el certificado TLS contenga al menos un nombre DNS y una dirección IP en su
    /// extensión Subject Alternative Name (SAN) conforme a ADR-032.
    /// </summary>
    public static bool TieneSanDnsEIpLan(X509Certificate2 certificado)
    {
        ArgumentNullException.ThrowIfNull(certificado);
        var extension = certificado.Extensions[OidSubjectAlternativeName];
        if (extension is null)
        {
            return false;
        }

        var tieneDns = false;
        var tieneIp = false;
        var lector = new AsnReader(extension.RawData, AsnEncodingRules.DER);
        var secuencia = lector.ReadSequence();
        while (secuencia.HasData)
        {
            var etiqueta = secuencia.PeekTag();
            if (etiqueta.TagClass != TagClass.ContextSpecific)
            {
                secuencia.ReadEncodedValue();
                continue;
            }

            switch (etiqueta.TagValue)
            {
                case 2: // dNSName
                    secuencia.ReadCharacterString(UniversalTagNumber.IA5String, etiqueta);
                    tieneDns = true;
                    break;
                case 7: // iPAddress
                    var bytesIp = secuencia.ReadOctetString(etiqueta);
                    if (bytesIp.Length is 4 or 16)
                    {
                        _ = new IPAddress(bytesIp);
                        tieneIp = true;
                    }

                    break;
                default:
                    secuencia.ReadEncodedValue();
                    break;
            }
        }

        return tieneDns && tieneIp;
    }

    /// <summary>Protege la contraseña de un archivo PKCS#12 con DPAPI para la cuenta del servicio.</summary>
    [SupportedOSPlatform("windows")]
    public static string ProtegerContraseniaCertificado(string contrasenia)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contrasenia);
        var protegida = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(contrasenia),
            EntropiaCertificado,
            DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protegida);
    }

    private static void ConfigurarCertificadoTls(WebApplicationBuilder builder)
    {
        var certificado = CargarCertificadoDesdeAlmacen(builder.Configuration)
            ?? CargarCertificadoDesdeArchivo(builder.Configuration);
        if (certificado is null)
        {
            return;
        }

        if (!TieneSanDnsEIpLan(certificado))
        {
            certificado.Dispose();
            throw new InvalidOperationException(
                "El certificado TLS del servicio debe incluir SAN con nombre DNS y dirección IP de la LAN (ADR-032).");
        }

        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.ConfigureHttpsDefaults(https => https.ServerCertificate = certificado);
        });
    }

    private static X509Certificate2? CargarCertificadoDesdeAlmacen(ConfigurationManager configuracion)
    {
        var huella = configuracion["Servidor:Certificado:HuellaAlmacen"];
        if (string.IsNullOrWhiteSpace(huella))
        {
            return null;
        }

        var ubicacionTexto = configuracion["Servidor:Certificado:UbicacionAlmacen"];
        var ubicacion = Enum.TryParse<StoreLocation>(ubicacionTexto, ignoreCase: true, out var parsed)
            ? parsed
            : StoreLocation.CurrentUser;

        using var almacen = new X509Store(StoreName.My, ubicacion);
        almacen.Open(OpenFlags.ReadOnly);
        var encontrados = almacen.Certificates.Find(X509FindType.FindByThumbprint, huella.Trim(), validOnly: false);
        var elegido = encontrados.FirstOrDefault(c => c.HasPrivateKey);
        foreach (var otro in encontrados)
        {
            if (!ReferenceEquals(otro, elegido))
            {
                otro.Dispose();
            }
        }

        return elegido ?? throw new InvalidOperationException(
            "No se encontró en el almacén de certificados un certificado con clave privada para la huella indicada.");
    }

    private static X509Certificate2? CargarCertificadoDesdeArchivo(ConfigurationManager configuracion)
    {
        var rutaCertificado = configuracion["Servidor:Certificado:Ruta"];
        if (string.IsNullOrWhiteSpace(rutaCertificado))
        {
            return null;
        }

        var contrasenia = ResolverContraseniaCertificado(configuracion);
        return X509CertificateLoader.LoadPkcs12FromFile(rutaCertificado, contrasenia);
    }

    private static string? ResolverContraseniaCertificado(ConfigurationManager configuracion)
    {
        var configurada = configuracion["Servidor:Certificado:Contrasenia"];
        if (string.IsNullOrWhiteSpace(configurada))
        {
            return null;
        }

        var proteccion = configuracion["Servidor:Certificado:ProteccionContrasenia"] ?? "Dpapi";
        if (string.Equals(proteccion, "Ninguna", StringComparison.OrdinalIgnoreCase))
        {
            return configurada;
        }

        if (string.Equals(proteccion, "Dpapi", StringComparison.OrdinalIgnoreCase))
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new InvalidOperationException("La contraseña protegida con DPAPI solo puede descifrarse en Windows.");
            }

            return DesprotegerContraseniaDpapi(configurada);
        }

        throw new InvalidOperationException(
            "Valor no válido en Servidor:Certificado:ProteccionContrasenia; use 'Dpapi' o 'Ninguna'.");
    }

    [SupportedOSPlatform("windows")]
    private static string DesprotegerContraseniaDpapi(string protegidaBase64)
    {
        try
        {
            var bytes = Convert.FromBase64String(protegidaBase64);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, EntropiaCertificado, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new InvalidOperationException(
                "La contraseña del certificado TLS no se pudo descifrar con la cuenta del servicio (DPAPI).",
                ex);
        }
    }

    private static string ObtenerClaveIp(HttpContext contexto) =>
        contexto.Connection.RemoteIpAddress?.ToString() ?? "local";

    [SupportedOSPlatform("windows")]
    private static void ConfigurarVisorEventosWindows(ILoggingBuilder logging) =>
        logging.AddEventLog(opciones =>
        {
            opciones.SourceName = Program.NombreServicio;
            opciones.LogName = "Application";
        });
}
