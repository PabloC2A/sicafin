using System.Globalization;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Remota;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Respaldo;

namespace SICAFIN.Api;

public static class HostCaja
{
    public static WebApplication Crear(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var config = builder.Configuration;
        var ruta = RutaAbsoluta(config, "SICAFIN_API_DB");
        var clave = config["SICAFIN_API_DB_KEY"];
        if (clave is null || clave.Length < 16)
            throw new InvalidOperationException("Configure SICAFIN_API_DB_KEY con una clave de al menos 16 caracteres.");

        var archivoCert = RutaAbsoluta(config, "SICAFIN_API_CERT_PATH");
        var ip = IPAddress.Parse(config["SICAFIN_API_BIND"] ?? "127.0.0.1");
        var puerto = int.Parse(config["SICAFIN_API_PORT"] ?? "7443", CultureInfo.InvariantCulture);
        using var archivo = X509CertificateLoader.LoadPkcs12FromFile(archivoCert, config["SICAFIN_API_CERT_PASSWORD"]);
        if (!archivo.HasPrivateKey)
            throw new InvalidOperationException("El certificado HTTPS necesita una clave privada.");
        builder.Services.AddSingleton(_ => X509CertificateLoader.LoadPkcs12FromFile(
            archivoCert, config["SICAFIN_API_CERT_PASSWORD"]));
        var conexion = new SqliteConnectionStringBuilder
        {
            DataSource = ruta,
            Password = clave,
            ForeignKeys = true,
            DefaultTimeout = 10
        };

        builder.WebHost.ConfigureKestrel((_, options) =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = 16 * 1024;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            options.Listen(ip, puerto, endpoint =>
                endpoint.UseHttps(options.ApplicationServices.GetRequiredService<X509Certificate2>()));
        });
        builder.Services.AgregarInfraestructura(conexion.ToString());
        builder.Services.AddSingleton(_ => AccesoExclusivoBase.Adquirir(ruta));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<RegistroSesionesCaja>();
        builder.Services.AddScoped<SesionHttpCaja>();
        builder.Services.AddScoped<IUsuarioActual>(sp => sp.GetRequiredService<SesionHttpCaja>());
        builder.Services.AddScoped<IValidacionSesionActual>(sp => sp.GetRequiredService<SesionHttpCaja>());
        builder.Services.AddScoped<RecibosPuesto>();
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.RespectRequiredConstructorParameters = true);
        builder.Services.AddRateLimiter(opciones =>
        {
            opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opciones.AddPolicy("ingreso-caja", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "sin-direccion",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
        });

        var app = builder.Build();
        app.UseExceptionHandler(error => error.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return context.Response.WriteAsJsonAsync(new RespuestaPuesto<object>(
                null, "ERROR_SERVICIO", "El servicio no pudo confirmar la solicitud."));
        }));
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!context.Request.IsHttps)
            {
                context.Response.StatusCode = StatusCodes.Status426UpgradeRequired;
                return;
            }
            await next(context);
        });
        app.UseRateLimiter();
        RutasCaja.Configurar(app);
        return app;
    }

    public static async Task InicializarAsync(WebApplication app, CancellationToken ct = default)
    {
        _ = app.Services.GetRequiredService<AccesoExclusivoBase>();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        await db.Database.OpenConnectionAsync(ct);
        var conexion = db.Database.GetDbConnection();
        await using var comprobar = conexion.CreateCommand();
        comprobar.CommandText = "PRAGMA cipher_version;";
        if (await comprobar.ExecuteScalarAsync(ct) is not string { Length: > 0 })
            throw new InvalidOperationException("El servicio de caja requiere SQLCipher.");

        var claveAdmin = app.Configuration["SICAFIN_API_ADMIN_INICIAL"];
        if (claveAdmin is { Length: < 12 })
            throw new InvalidOperationException("La clave inicial requiere al menos 12 caracteres.");
        await InicializadorBaseDatos.InicializarAsync(db, claveAdmin ?? string.Empty, ct: ct);
    }

    private static string RutaAbsoluta(ConfigurationManager config, string nombre)
    {
        var ruta = config[nombre];
        if (ruta is null || !Path.IsPathFullyQualified(ruta) || ruta.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidOperationException($"Configure {nombre} con una ruta absoluta en el servidor.");
        return Path.GetFullPath(ruta);
    }
}
