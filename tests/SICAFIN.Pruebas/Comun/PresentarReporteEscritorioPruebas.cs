using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ClosedXML.Excel;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

public sealed partial class PresentarReportePruebas
{
    [Fact]
    [SupportedOSPlatform("windows")]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task HostRealKestrel_ReportesGrpc_ConsultaExportaMasDe4MbYRechazaSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        var rutaBaseCifrada = Path.Combine(CarpetaTemporal, "reportes-host.db");
        const string claveBase = "clave-host-reportes-scrum-147";
        await using (var cnOrigen = AbrirConexion())
        {
            _ = SembrarAsientoYPresupuesto(cnOrigen);
            var usuarioAutorizado = Guid.CreateVersion7();
            var usuarioSinPermiso = Guid.CreateVersion7();
            var rolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
            var rolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");

            var hashClavePrueba = new DerivadorClaves().Derivar("ClavePrueba#2026");
            SembrarUsuarioHost(cnOrigen, usuarioAutorizado, "1719000001", "contador.rep", hashClavePrueba, rolContador);
            SembrarUsuarioHost(cnOrigen, usuarioSinPermiso, "1719000002", "cajero.sinrep", hashClavePrueba, rolCajero);
            cnOrigen.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso(rol_id, permiso, monto_limite) VALUES(@rol, 'd10.consultar_reportes_contables_basicos', 0);",
                new { rol = rolContador.ToString("D") });
            cnOrigen.Execute("PRAGMA wal_checkpoint(TRUNCATE);");
        }

        File.Copy(RutaBase, rutaBaseCifrada, overwrite: true);
        using (var cnCifrado = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = rutaBaseCifrada,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ToString()))
        {
            cnCifrado.Open();
            using var cmd = cnCifrado.CreateCommand();
            cmd.CommandText = $"PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = '{claveBase}';";
            cmd.ExecuteNonQuery();
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaHost(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoHost("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "reportes-host.pfx");
        const string clavePfx = "pfx-reportes-host";
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);

        // 1. Composición 100 % de producción (Program.CrearAplicacion): consulta real + rechazo sin permiso
        await using (var appProd = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaBaseCifrada}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
        ]))
        {
            await appProd.StartAsync(ct);
            try
            {
                var direccion = appProd.Services.GetRequiredService<IServer>()
                    .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
                using var canal = new CanalServicio(new OpcionesCanalServicio
                {
                    DireccionServidor = direccion,
                    CertificadoCaInterna = certCa,
                    HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
                });
                var contratos = Assembly.Load("SICAFIN.Contratos");
                var tipoReportesClient = contratos.GetType("SICAFIN.Contratos.Comun.ServicioReportes+ServicioReportesClient", throwOnError: true)!;
                var tipoAuthClient = contratos.GetType("SICAFIN.Contratos.ControlAcceso.ServicioSeguridadYAdministracion+ServicioSeguridadYAdministracionClient", throwOnError: true)!;
                var metodoCliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
                dynamic cliente = metodoCliente.MakeGenericMethod(tipoReportesClient).Invoke(canal, null)!;
                dynamic authCliente = metodoCliente.MakeGenericMethod(tipoAuthClient).Invoke(canal, null)!;

                dynamic solicitud = CrearSolicitudProto(tipo: 3, fechaCorte: "2026-11-26");

                // Sin sesión -> E-SEG-SESION
                var exSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
                {
                    dynamic call = cliente.ConsultarReporteContableAsync(solicitud, (Metadata?)null, DateTime.UtcNow.AddSeconds(15), ct);
                    await call.ResponseAsync;
                });
                Assert.Equal(StatusCode.Unauthenticated, exSinSesion.StatusCode);

                // Usuario autenticado sin permiso -> E-SEG-PERMISO en consulta y exportación
                var loginSinPermiso = await IniciarSesionHostAsync(authCliente, "cajero.sinrep", "ClavePrueba#2026", ct);
                var cabecerasSinPermiso = new Metadata { { "sicafin-sesion", loginSinPermiso } };
                dynamic respSinPermiso = await cliente.ConsultarReporteContableAsync(solicitud, cabecerasSinPermiso, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
                Assert.NotNull(respSinPermiso.Error);
                Assert.Equal("E-SEG-PERMISO", (string)respSinPermiso.Error.Codigo);

                dynamic reqExportPdf = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                    "Comun.ExportarReporteSolicitud",
                    ("consulta", (object)solicitud),
                    ("formato", 1));
                using (var streamSinPermiso = (IDisposable)cliente.ExportarReporte(reqExportPdf, cabecerasSinPermiso, DateTime.UtcNow.AddSeconds(15), ct))
                {
                    dynamic s = streamSinPermiso;
                    Assert.True(await MoverSiguienteStreamAsync((object)s.ResponseStream, ct));
                    dynamic actual = ObtenerActualStream((object)s.ResponseStream);
                    Assert.Equal("E-SEG-PERMISO", (string)actual.Error.Codigo);
                }

                // Usuario autorizado -> consulta real desde SQLite
                var loginAutorizado = await IniciarSesionHostAsync(authCliente, "contador.rep", "ClavePrueba#2026", ct);
                var cabecerasAutorizado = new Metadata { { "sicafin-sesion", loginAutorizado } };
                dynamic respAutorizada = await cliente.ConsultarReporteContableAsync(solicitud, cabecerasAutorizado, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
                Assert.Null(respAutorizada.Error);
                Assert.Equal("Balance de Comprobación", (string)respAutorizada.Titulo);
                Assert.True(respAutorizada.Filas.Count > 0);
            }
            finally
            {
                await appProd.StopAsync(ct);
            }
        }

        // 2. Host Kestrel real con > 4 MiB en streaming (reemplazando solo IConsultasContables por tabla masiva)
        var tablaGrande = CrearTablaMasiva(cantidadFilas: 40_000, columnasExtra: 4);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args =
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
                $"--Datos:RutaBase={rutaBaseCifrada}",
                $"--Datos:ClaveBase={claveBase}",
                "--Datos:Proteccion=Ninguna",
            ],
            ContentRootPath = AppContext.BaseDirectory,
        });
        _ = ServidorGrpc.Configurar(builder);
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.Replace(ServiceDescriptor.Scoped<IConsultasContables>(_ => new ConsultasTablaFijaStub(tablaGrande)));

        await using var appGrande = builder.Build();
        appGrande.UseRateLimiter();
        RegistroServicios.Mapear(appGrande, modulos);
        await appGrande.StartAsync(ct);
        try
        {
            var direccion = appGrande.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            var contratosGrande = Assembly.Load("SICAFIN.Contratos");
            var tipoReportesClientG = contratosGrande.GetType("SICAFIN.Contratos.Comun.ServicioReportes+ServicioReportesClient", throwOnError: true)!;
            var tipoAuthClientG = contratosGrande.GetType("SICAFIN.Contratos.ControlAcceso.ServicioSeguridadYAdministracion+ServicioSeguridadYAdministracionClient", throwOnError: true)!;
            var metodoClienteG = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!;
            dynamic authClienteGrande = metodoClienteG.MakeGenericMethod(tipoAuthClientG).Invoke(canal, null)!;
            var tokenGrande = await IniciarSesionHostAsync(authClienteGrande, "contador.rep", "ClavePrueba#2026", ct);

            dynamic cliente = metodoClienteG.MakeGenericMethod(tipoReportesClientG).Invoke(canal, null)!;
            dynamic reqExportExcel = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "Comun.ExportarReporteSolicitud",
                ("consulta", CrearSolicitudProto(tipo: 1, fechaCorte: "2026-11-26")),
                ("formato", 2));

            using var llamada = (IDisposable)cliente.ExportarReporte(
                reqExportExcel,
                new Metadata { { "sicafin-sesion", tokenGrande } },
                DateTime.UtcNow.AddSeconds(60),
                ct);

            using var buffer = new MemoryStream();
            var fragmentosRecibidos = 0;
            string? huellaRecibida = null;
            dynamic llamadaDyn = llamada;
            var responseStream = (object)llamadaDyn.ResponseStream;
            while (await MoverSiguienteStreamAsync(responseStream, ct))
            {
                dynamic frag = ObtenerActualStream(responseStream);
                Assert.Null(frag.Error);
                huellaRecibida = (string)frag.HuellaSha256;
                ((ByteString)frag.Datos).WriteTo(buffer);
                fragmentosRecibidos++;
            }

            Assert.True(fragmentosRecibidos > 64, $"Se esperaban > 64 fragmentos de 64 KB; recibidos: {fragmentosRecibidos}.");
            Assert.True(buffer.Length > 4 * 1024 * 1024, $"Se esperaba archivo > 4 MiB; tamaño: {buffer.Length} bytes.");
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray())), huellaRecibida);
        }
        finally
        {
            await appGrande.StopAsync(ct);
        }
    }

    private static Task<bool> MoverSiguienteStreamAsync(object responseStream, CancellationToken ct)
    {
        var interfaz = responseStream.GetType().GetInterfaces()
            .First(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAsyncStreamReader<>));
        return (Task<bool>)interfaz.GetMethod("MoveNext")!.Invoke(responseStream, [ct])!;
    }

    private static object ObtenerActualStream(object responseStream)
    {
        var interfaz = responseStream.GetType().GetInterfaces()
            .First(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAsyncStreamReader<>));
        return interfaz.GetProperty("Current")!.GetValue(responseStream)!;
    }

    private static async Task<string> IniciarSesionHostAsync(dynamic authCliente, string usuario, string clave, CancellationToken ct)
    {
        var cmdId = ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")));
        dynamic req = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
            "ControlAcceso.IniciarSesionSolicitud",
            ("comando_id", cmdId),
            ("nombre_usuario", usuario),
            ("contrasenia", clave),
            ("dispositivo", "Caja-Host"));
        dynamic resp = await authCliente.IniciarSesionAsync(req, (Metadata?)null, DateTime.UtcNow.AddSeconds(15), ct).ResponseAsync;
        Assert.True((bool)resp.Exito, (string?)resp.Error?.Mensaje);
        return (string)resp.TokenSesion;
    }

    private static void SembrarUsuarioHost(
        SqliteConnection cn,
        Guid usuarioId,
        string identificacion,
        string nombreUsuario,
        string hashClave,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@personaId,'N','C',@identificacion,'Reporte','Host','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@usuarioId,@personaId,@nombreUsuario,@hashClave,0,'ACTIVO','2026-01-01');
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por)
            VALUES(@usuarioId,@rolId,'2026-01-01',@sistema);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                identificacion,
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            });
    }

    internal static X509Certificate2 CrearCaHost(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Reportes Test", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    internal static X509Certificate2 CrearCertificadoHost(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(System.Net.IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var emitido = req.Create(certCa, DateTimeOffset.UtcNow.AddMinutes(-5), new DateTimeOffset(certCa.NotAfter.ToUniversalTime()).AddMinutes(-1), Guid.NewGuid().ToByteArray());
        return emitido.CopyWithPrivateKey(rsaSrv);
    }
}

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "SCRUM-147")]
public sealed class RecepcionReportePruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-1")]
    public async Task RecibeArchivoMayorDeCuatroMiBConHuellaValida()
    {
        var datos = new byte[65536 * 65 + 1];
        Random.Shared.NextBytes(datos);
        var destino = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
        try
        {
            await RecibirArchivo(datos, huellaInvalida: false, destino);
            Assert.Equal(datos, await File.ReadAllBytesAsync(destino, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(destino);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-147/CA-4")]
    public async Task RechazaHuellaInvalidaSinReemplazarElDestino()
    {
        var destino = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".pdf");
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await File.WriteAllBytesAsync(destino, new byte[] { 3, 4 }, ct);
            await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: true, destino));
            Assert.Equal(new byte[] { 3, 4 }, await File.ReadAllBytesAsync(destino, ct));
        }
        finally
        {
            File.Delete(destino);
        }
    }

    [Fact]
    public async Task RechazaExtensionNoPermitidaYUncEnRecepcionDeReporte()
    {
        var destinoEjecutable = Path.Combine(Path.GetTempPath(), Guid.CreateVersion7().ToString("N") + ".exe");
        await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: false, destinoEjecutable));
        Assert.False(File.Exists(destinoEjecutable));

        await Assert.ThrowsAsync<InvalidDataException>(() => RecibirArchivo([1, 2], huellaInvalida: false, @"\\servidor\compartido\reporte.pdf"));
    }

    private static Task RecibirArchivo(byte[] datos, bool huellaInvalida, string destino)
    {
        var recibir = typeof(SICAFIN.Escritorio.Pantallas.VistaPreviaReporteViewModel)
            .GetMethod(nameof(SICAFIN.Escritorio.Pantallas.VistaPreviaReporteViewModel.RecibirArchivoAsync))!;
        var tipoFragmento = recibir.GetParameters()[0].ParameterType.GetGenericArguments()[0];
        var fragmentos = typeof(RecepcionReportePruebas).GetMethod(nameof(Fragmentos), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(tipoFragmento).Invoke(null, [datos, huellaInvalida]);
        return (Task)recibir.Invoke(null, [fragmentos, destino, TestContext.Current.CancellationToken])!;
    }

    private static async IAsyncEnumerable<T> Fragmentos<T>(byte[] datos, bool huellaInvalida)
    {
        var huella = huellaInvalida ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(datos)).ToLowerInvariant();
        const int tamanoFragmento = ReportesGrpc.TamanoFragmentoBytes;

        for (var pos = 0; pos < datos.Length; pos += tamanoFragmento)
        {
            var longitud = Math.Min(tamanoFragmento, datos.Length - pos);
            yield return (T)ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "Comun.FragmentoArchivoReporte",
                ("indice", pos / tamanoFragmento),
                ("datos", ByteString.CopyFrom(datos, pos, longitud)),
                ("huella_sha256", huella),
                ("nombre_archivo", "reporte.pdf"),
                ("tipo_contenido", "application/pdf"),
                ("es_ultimo", pos + longitud == datos.Length));
            await Task.Yield();
        }
    }
}
