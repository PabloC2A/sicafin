using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Servicio.Sesion;

[assembly: InternalsVisibleTo("SICAFIN.Pruebas")]

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Configuración del host Kestrel/gRPC sobre HTTP/2 y TLS con límites de mensaje &gt;= 32 MB,
/// limitación de tasa (<c>Microsoft.AspNetCore.RateLimiting</c>) y registro de eventos de Windows
/// (U-01 CA-7, CA-14, ADR-032).
/// </summary>
public static partial class ServidorGrpc
{
    /// <summary>Puerto TLS predeterminado para comunicación LAN de ventanilla (ADR-032).</summary>
    public const int PuertoPredeterminado = 5443;

    /// <summary>Límite explícito de tamaño de mensajes gRPC (32 MB).</summary>
    public const int LimiteMensajeBytes = 32 * 1024 * 1024;

    /// <summary>Nombre de la política de limitación de tasa para endpoints de autenticación.</summary>
    public const string PoliticaTasaAutenticacion = "autenticacion";

    /// <summary>Nombre de la política de limitación de tasa para operaciones críticas.</summary>
    public const string PoliticaTasaCriticos = "criticos";

    private static readonly byte[] EntropiaCertificado = "SICAFIN.Servicio.CertificadoTls.v1"u8.ToArray();

    /// <summary>Configura gRPC, TLS obligatorio con base de datos, limitación de tasa y registro.</summary>
    public static X509Certificate2? Configurar(WebApplicationBuilder builder) =>
        Configurar(builder, out _);

    internal static X509Certificate2? Configurar(WebApplicationBuilder builder, out CertificadosTls? certificados)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (OperatingSystem.IsWindows()
            && !builder.Environment.IsDevelopment()
            && builder.Configuration.GetValue("Logging:EventLog:Habilitado", true))
        {
            ConfigurarVisorEventosWindows(builder.Logging);
        }
        else
        {
            RemoverVisorEventosWindows(builder.Logging);
        }

        certificados = ConfigurarCertificadoTls(builder);
        try
        {
            if (certificados is not null)
            {
                var certificadoTls = certificados.Hoja;
                builder.Services.AddHostedService(sp => new MonitorVencimientoCertificado(
                    certificadoTls,
                    sp.GetRequiredService<ILogger<MonitorVencimientoCertificado>>(),
                    sp.GetRequiredService<TimeProvider>()));
            }

            builder.Services.AddGrpc(opciones =>
            {
                opciones.MaxReceiveMessageSize = LimiteMensajeBytes;
                opciones.MaxSendMessageSize = LimiteMensajeBytes;
                opciones.EnableDetailedErrors = false;
                opciones.Interceptors.Add<InterceptorErroresGrpc>();
                opciones.Interceptors.Add<ValidadorSesion>();
            });

            var limiteGlobal = Math.Max(1, builder.Configuration.GetValue("Seguridad:LimiteTasa:GlobalPorMinuto", 600));
            var limiteAuth = Math.Max(1, builder.Configuration.GetValue("Seguridad:LimiteTasa:AutenticacionPorMinuto", 10));
            var limiteCriticos = Math.Max(1, builder.Configuration.GetValue("Seguridad:LimiteTasa:CriticosPorMinuto", 120));

            builder.Services.AddRateLimiter(opciones =>
            {
                opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                opciones.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        ObtenerClaveIp(contexto),
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = limiteGlobal,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        }));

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

            return certificados?.Hoja;
        }
        catch
        {
            certificados?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Verifica que el certificado TLS contenga al menos un nombre DNS y una dirección IP en su
    /// extensión Subject Alternative Name (SAN) conforme a ADR-032.
    /// </summary>
    public static bool TieneSanDnsEIpLan(X509Certificate2 certificado)
    {
        ArgumentNullException.ThrowIfNull(certificado);
        try
        {
            return certificado.Extensions
                .OfType<X509SubjectAlternativeNameExtension>()
                .Any(ext => ext.EnumerateDnsNames().Any() && ext.EnumerateIPAddresses().Any());
        }
        catch (CryptographicException)
        {
            return false;
        }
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

    /// <summary>Emite una advertencia si el certificado TLS configurado vence en menos de 30 días.</summary>
    public static void VerificarVencimientoCertificado(X509Certificate2? certificado, ILogger logger, TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(reloj);

        if (certificado is null)
        {
            return;
        }

        var vencimientoUtc = new DateTimeOffset(certificado.NotAfter.ToUniversalTime(), TimeSpan.Zero);
        var restante = vencimientoUtc - reloj.GetUtcNow();
        if (restante < TimeSpan.FromDays(30))
        {
            var diasRestantes = Math.Max(0, (int)Math.Floor(restante.TotalDays));
            LogCertificadoPorVencer(logger, diasRestantes, vencimientoUtc);
        }
    }

    private static CertificadosTls? ConfigurarCertificadoTls(WebApplicationBuilder builder)
    {
        ValidarSinCertificadosKestrel(builder.Configuration);

        var certificados = CargarCertificadoDesdeAlmacen(builder.Configuration) is { } desdeAlmacen
            ? new CertificadosTls(desdeAlmacen, intermedios: null)
            : CargarCertificadoDesdeArchivo(builder.Configuration);

        if (certificados is null)
        {
            if (!string.IsNullOrWhiteSpace(builder.Configuration["Datos:RutaBase"]))
            {
                throw new InvalidOperationException(
                    "SICAFIN.Servicio exige un certificado TLS configurado en Servidor:Certificado (Ruta o HuellaAlmacen) cuando Datos:RutaBase está configurado (ADR-032).");
            }

            return null;
        }

        var certificado = certificados.Hoja;
        var adicionales = certificados.Intermedios;
        try
        {
            if (!TieneSanDnsEIpLan(certificado))
            {
                throw new InvalidOperationException(
                    "El certificado TLS del servicio debe incluir SAN con nombre DNS y dirección IP de la LAN (ADR-032).");
            }

            builder.Services.AddSingleton(_ => certificados);

            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                kestrel.ConfigureHttpsDefaults(https =>
                {
                    https.ServerCertificate = certificado;
                    if (adicionales is { Count: > 0 })
                    {
                        https.ServerCertificateChain = adicionales;
                    }
                });
            });

            return certificados;
        }
        catch
        {
            certificados.Dispose();
            throw;
        }
    }

    private static void ValidarSinCertificadosKestrel(ConfigurationManager configuracion)
    {
        if (configuracion.GetSection("Kestrel:Certificates").GetChildren().Any())
        {
            throw new InvalidOperationException(
                "No se permite configurar Kestrel:Certificates porque omite la validación SAN y expone contraseñas; utilice Servidor:Certificado (ADR-032).");
        }

        foreach (var punto in configuracion.GetSection("Kestrel:Endpoints").GetChildren())
        {
            var seccionCert = punto.GetSection("Certificate");
            if (seccionCert.GetChildren().Any() || !string.IsNullOrWhiteSpace(seccionCert.Value))
            {
                throw new InvalidOperationException(
                    $"No se permite configurar Kestrel:Endpoints:{punto.Key}:Certificate porque omite la validación SAN y expone contraseñas; utilice Servidor:Certificado (ADR-032).");
            }
        }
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
        var todos = almacen.Certificates;
        X509Certificate2? elegido = null;
        try
        {
            var encontrados = todos.Find(X509FindType.FindByThumbprint, huella.Trim(), validOnly: false);
            elegido = encontrados.FirstOrDefault(c => c.HasPrivateKey);
            foreach (var otro in encontrados)
            {
                if (!ReferenceEquals(otro, elegido))
                {
                    otro.Dispose();
                }
            }
        }
        finally
        {
            foreach (var cert in todos)
            {
                if (!ReferenceEquals(cert, elegido))
                {
                    cert.Dispose();
                }
            }
        }

        return elegido ?? throw new InvalidOperationException(
            "No se encontró en el almacén de certificados un certificado con clave privada para la huella indicada.");
    }

    private static CertificadosTls? CargarCertificadoDesdeArchivo(ConfigurationManager configuracion)
    {
        var rutaCertificado = configuracion["Servidor:Certificado:Ruta"];
        if (string.IsNullOrWhiteSpace(rutaCertificado))
        {
            return null;
        }

        var contrasenia = ResolverContraseniaCertificado(configuracion);
        var coleccion = X509CertificateLoader.LoadPkcs12CollectionFromFile(rutaCertificado, contrasenia);
        return ConstruirCertificadosDesdeColeccion(coleccion, rutaCertificado);
    }

    internal static CertificadosTls ConstruirCertificadosDesdeColeccion(
        X509Certificate2Collection coleccion,
        string rutaCertificado,
        Func<X509Certificate2, bool>? esRaiz = null)
    {
        ArgumentNullException.ThrowIfNull(coleccion);
        var verificarRaiz = esRaiz ?? EsRaizAutofirmada;

        try
        {
            var hoja = coleccion.FirstOrDefault(c => c.HasPrivateKey) ?? (coleccion.Count > 0 ? coleccion[0] : null);
            if (hoja is null)
            {
                throw new InvalidOperationException($"El archivo PKCS#12 '{rutaCertificado}' no contiene ningún certificado.");
            }

            var adicionales = SepararIntermedios(coleccion, hoja, verificarRaiz);
            return new CertificadosTls(hoja, adicionales);
        }
        catch
        {
            foreach (var certificado in coleccion)
            {
                certificado.Dispose();
            }

            throw;
        }
    }

    /// <summary>
    /// Devuelve solo los certificados intermedios que acompañan a la hoja. Las raíces autofirmadas no se
    /// envían: la estación confía en su propia copia de la CA interna (ADR-032) y, en Windows, .NET guarda
    /// de forma permanente en el almacén del equipo las que recibe y no puede encadenar. Los intermedios sí
    /// se envían porque la estación los necesita, aunque .NET también pueda guardarlos en ese almacén.
    /// </summary>
    private static X509Certificate2Collection? SepararIntermedios(
        X509Certificate2Collection coleccion,
        X509Certificate2 hoja,
        Func<X509Certificate2, bool> esRaiz)
    {
        var intermedios = new X509Certificate2Collection();
        foreach (var certificado in coleccion)
        {
            if (ReferenceEquals(certificado, hoja))
            {
                continue;
            }

            if (esRaiz(certificado))
            {
                certificado.Dispose();
                continue;
            }

            intermedios.Add(certificado);
        }

        return intermedios.Count > 0 ? intermedios : null;
    }

    private static bool EsRaizAutofirmada(X509Certificate2 certificado)
    {
        if (!certificado.SubjectName.RawData.AsSpan().SequenceEqual(certificado.IssuerName.RawData))
        {
            return false;
        }

        // Un certificado de relevo de clave comparte nombre con su emisor, pero lo firma otra clave.
        var emisor = certificado.Extensions.OfType<X509AuthorityKeyIdentifierExtension>().FirstOrDefault()?.KeyIdentifier;
        var propia = certificado.Extensions.OfType<X509SubjectKeyIdentifierExtension>().FirstOrDefault();
        return emisor is null || propia is null || emisor.Value.Span.SequenceEqual(propia.SubjectKeyIdentifierBytes.Span);
    }

    private static string? ResolverContraseniaCertificado(ConfigurationManager configuracion)
    {
        var configurada = configuracion["Servidor:Certificado:Contrasenia"];
        if (string.IsNullOrWhiteSpace(configurada))
        {
            return null;
        }

        var tieneBase = !string.IsNullOrWhiteSpace(configuracion["Datos:RutaBase"]);
        var proteccion = configuracion["Servidor:Certificado:ProteccionContrasenia"] ?? "Dpapi";
        if (string.Equals(proteccion, "Ninguna", StringComparison.OrdinalIgnoreCase))
        {
            if (tieneBase)
            {
                throw new InvalidOperationException(
                    "No se permite Servidor:Certificado:ProteccionContrasenia=Ninguna cuando Datos:RutaBase está configurado; proteja la contraseña con DPAPI o utilice el almacén de certificados (ADR-032).");
            }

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

    private static void RemoverVisorEventosWindows(ILoggingBuilder logging)
    {
        const string nombreProveedor = "Microsoft.Extensions.Logging.EventLog.EventLogLoggerProvider";
        for (var i = logging.Services.Count - 1; i >= 0; i--)
        {
            var descriptor = logging.Services[i];
            if (descriptor.ServiceType == typeof(ILoggerProvider)
                && (string.Equals(descriptor.ImplementationType?.FullName, nombreProveedor, StringComparison.Ordinal)
                    || string.Equals(descriptor.ImplementationInstance?.GetType().FullName, nombreProveedor, StringComparison.Ordinal)))
            {
                logging.Services.RemoveAt(i);
            }
        }
    }

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "El certificado TLS del servicio vence en {DiasRestantes} días ({FechaVencimientoUtc:O}); renuévelo antes de su expiración (ADR-032).")]
    private static partial void LogCertificadoPorVencer(ILogger logger, int diasRestantes, DateTimeOffset fechaVencimientoUtc);
}

/// <summary>
/// Dueño de los certificados cargados para TLS; el contenedor los libera al desechar el host. Cargar un
/// PKCS#12 crea en Windows un archivo de clave privada que solo se borra al liberar el certificado.
/// </summary>
internal sealed class CertificadosTls(X509Certificate2 hoja, X509Certificate2Collection? intermedios) : IDisposable
{
    private int _liberado;

    public X509Certificate2 Hoja { get; } = hoja;

    public X509Certificate2Collection? Intermedios { get; } = intermedios;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) != 0)
        {
            return;
        }

        Hoja.Dispose();
        foreach (var intermedio in Intermedios ?? [])
        {
            intermedio.Dispose();
        }
    }
}

internal sealed class MonitorVencimientoCertificado(
    X509Certificate2 certificado,
    ILogger<MonitorVencimientoCertificado> logger,
    TimeProvider reloj) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(TimeSpan.FromDays(1), reloj);
        try
        {
            while (await temporizador.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                ServidorGrpc.VerificarVencimientoCertificado(certificado, logger, reloj);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Detención ordenada del servicio.
        }
    }
}
