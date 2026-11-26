using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Dapper;
using Grpc.AspNetCore.Server;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class ServidorGrpcPruebas : BaseDePrueba
{
    private static readonly Marshaller<string> MarshallerTexto = Marshallers.Create(
        s => Encoding.UTF8.GetBytes(s),
        bytes => Encoding.UTF8.GetString(bytes));

    private static readonly Marshaller<byte[]> MarshallerBytes = Marshallers.Create(
        static bytes => bytes,
        static bytes => bytes);

    private static readonly Method<string, string> MetodoConsultarEstado = new(
        MethodType.Unary,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "ConsultarComando",
        MarshallerTexto,
        MarshallerTexto);

    private static readonly Method<string, string> MetodoClientStreaming = new(
        MethodType.ClientStreaming,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "EnviarLote",
        MarshallerTexto,
        MarshallerTexto);

    private static readonly Method<string, string> MetodoDuplexStreaming = new(
        MethodType.DuplexStreaming,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "CanalBidireccional",
        MarshallerTexto,
        MarshallerTexto);

    private static readonly Method<byte[], byte[]> MetodoServicioComunConsultarEstado = new(
        MethodType.Unary,
        "sicafin.comun.v1.ServicioComun",
        "ConsultarEstadoComando",
        MarshallerBytes,
        MarshallerBytes);

    public sealed class MarcadorModuloPrueba;

    [BindServiceMethod(typeof(ServicioEstadoPruebaBase), nameof(BindService))]
    public abstract class ServicioEstadoPruebaBase
    {
        public static void BindService(ServiceBinderBase binder, ServicioEstadoPruebaBase? servicio)
        {
            binder.AddMethod(
                MetodoConsultarEstado,
                servicio is null ? null : new UnaryServerMethod<string, string>(servicio.ConsultarComando));
            binder.AddMethod(
                MetodoClientStreaming,
                servicio is null ? null : new ClientStreamingServerMethod<string, string>(servicio.EnviarLote));
            binder.AddMethod(
                MetodoDuplexStreaming,
                servicio is null ? null : new DuplexStreamingServerMethod<string, string>(servicio.CanalBidireccional));
        }

        public virtual Task<string> ConsultarComando(string comandoTexto, ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));

        public virtual Task<string> EnviarLote(IAsyncStreamReader<string> requestStream, ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));

        public virtual Task CanalBidireccional(
            IAsyncStreamReader<string> requestStream,
            IServerStreamWriter<string> responseStream,
            ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));
    }

    public sealed class ServicioEstadoPruebaGrpc(IUnidadDeTrabajo unidadDeTrabajo) : ServicioEstadoPruebaBase
    {
        public override async Task<string> ConsultarComando(string comandoTexto, ServerCallContext context)
        {
            var comandoId = Guid.ParseExact(comandoTexto, "D");
            var procesado = await unidadDeTrabajo.YaProcesado(comandoId, context.CancellationToken).ConfigureAwait(false);
            return procesado is null ? "NO_ENCONTRADO" : procesado.Operacion;
        }

        public override async Task<string> EnviarLote(IAsyncStreamReader<string> requestStream, ServerCallContext context)
        {
            var elementos = new List<string>();
            while (await requestStream.MoveNext(context.CancellationToken).ConfigureAwait(false))
            {
                elementos.Add(requestStream.Current);
            }

            return string.Join(",", elementos);
        }

        public override async Task CanalBidireccional(
            IAsyncStreamReader<string> requestStream,
            IServerStreamWriter<string> responseStream,
            ServerCallContext context)
        {
            while (await requestStream.MoveNext(context.CancellationToken).ConfigureAwait(false))
            {
                await responseStream.WriteAsync("ECO:" + requestStream.Current, context.CancellationToken).ConfigureAwait(false);
            }
        }
    }

    public sealed class ClienteEstadoPrueba : ClientBase<ClienteEstadoPrueba>
    {
        public ClienteEstadoPrueba(CallInvoker invocador) : base(invocador)
        {
        }

        private ClienteEstadoPrueba(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClienteEstadoPrueba NewInstance(ClientBaseConfiguration configuration) => new(configuration);

        public string ConsultarComando(string comandoId, CancellationToken ct = default) =>
            CallInvoker.BlockingUnaryCall(MetodoConsultarEstado, null, new CallOptions(cancellationToken: ct), comandoId);

        public Task<string> ConsultarComandoAsync(string comandoId, CancellationToken ct = default) =>
            CallInvoker.AsyncUnaryCall(MetodoConsultarEstado, null, new CallOptions(cancellationToken: ct), comandoId).ResponseAsync;

        public AsyncClientStreamingCall<string, string> EnviarLote(CancellationToken ct = default) =>
            CallInvoker.AsyncClientStreamingCall(MetodoClientStreaming, null, new CallOptions(cancellationToken: ct));

        public AsyncDuplexStreamingCall<string, string> CanalBidireccional(CancellationToken ct = default) =>
            CallInvoker.AsyncDuplexStreamingCall(MetodoDuplexStreaming, null, new CallOptions(cancellationToken: ct));

        public byte[] ConsultarEstadoServicioComun(Guid comandoId, CancellationToken ct = default)
        {
            var solicitud = CodificarConsultaEstadoComandoSolicitud(comandoId);
            return CallInvoker.BlockingUnaryCall(MetodoServicioComunConsultarEstado, null, new CallOptions(cancellationToken: ct), solicitud);
        }
    }

    public sealed class ModuloPruebaDescubrimiento : IModuloServicio
    {
        public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
        {
            servicios.AddSingleton<MarcadorModuloPrueba>();
            servicios.AddScoped<ServicioEstadoPruebaGrpc>();
        }

        public void MapearEndpoints(IEndpointRouteBuilder endpoints)
        {
            endpoints.MapGrpcService<ServicioEstadoPruebaGrpc>().RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public void TieneSanDnsEIpLan_ValidaExtensionSanEnCertificado()
    {
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsa = RSA.Create(2048);
        var conSan = CrearCertificadoFirmadoPorCa("CN=sicafin-srv", rsa, certCa, rsaCa, incluirIp: true);
        var sinIp = CrearCertificadoFirmadoPorCa("CN=sicafin-srv", rsa, certCa, rsaCa, incluirIp: false);

        Assert.True(ServidorGrpc.TieneSanDnsEIpLan(conSan));
        Assert.False(ServidorGrpc.TieneSanDnsEIpLan(sinIp));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-11")]
    public async Task HostRealConTlsYBaseCifrada_DescubreModulosExigeSesionStreamingYAislaUsuarios()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-host.db", claveCruda, out var tokenValido, out var tokenOtroUsuario, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certServidor = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, rsaCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "servidor.pfx");
        const string clavePfx = "clave-temporal-prueba";
        File.WriteAllBytes(rutaPfx, certServidor.Export(X509ContentType.Pfx, clavePfx));

        var proteccionPfx = OperatingSystem.IsWindows() ? "Dpapi" : "Ninguna";
        var valorContrasenia = OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)
            : clavePfx;

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={valorContrasenia}",
                $"--Servidor:Certificado:ProteccionContrasenia={proteccionPfx}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await aplicacion.StartAsync(ct);
        try
        {
            // Descubrimiento automático del módulo de prueba en ensamblado adicional (CA-11)
            Assert.NotNull(aplicacion.Services.GetRequiredService<MarcadorModuloPrueba>());

            // Configuración de límites >= 32 MB en servidor (CA-7)
            var opcionesGrpc = aplicacion.Services.GetRequiredService<IOptions<GrpcServiceOptions>>();
            Assert.True(opcionesGrpc.Value.MaxReceiveMessageSize >= 32 * 1024 * 1024);
            Assert.True(opcionesGrpc.Value.MaxSendMessageSize >= 32 * 1024 * 1024);

            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });

            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            // 1. Sin sesión -> E-SEG-SESION en unario, client-streaming y duplex-streaming
            var sinSesion = Assert.Throws<RpcException>(() => cliente.ConsultarComando(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, sinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", sinSesion.Trailers.GetValue("codigo-error"));

            var clientStreamSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var llamada = cliente.EnviarLote(ct);
                await llamada.ResponseAsync;
            });
            Assert.Equal(StatusCode.Unauthenticated, clientStreamSinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", clientStreamSinSesion.Trailers.GetValue("codigo-error"));

            var duplexSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var llamada = cliente.CanalBidireccional(ct);
                await llamada.ResponseStream.MoveNext(ct);
            });
            Assert.Equal(StatusCode.Unauthenticated, duplexSinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", duplexSinSesion.Trailers.GetValue("codigo-error"));

            // 2. Con sesión técnica de sistema por red -> E-SEG-SESION
            canal.EstablecerSesion(SesionActual.SesionTecnicaSistemaId.ToString("D"));
            var conSistema = Assert.Throws<RpcException>(() => cliente.ConsultarComando(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, conSistema.StatusCode);
            Assert.Equal("E-SEG-SESION", conSistema.Trailers.GetValue("codigo-error"));

            // 3. Con token opaco válido -> unario, client-streaming y duplex-streaming funcionan con sicafin-sesion
            canal.EstablecerSesion(tokenValido);
            var operacion = cliente.ConsultarComando(comandoId.ToString("D"), ct);
            Assert.Equal("OperacionPruebaGrpc", operacion);

            using (var lote = cliente.EnviarLote(ct))
            {
                await lote.RequestStream.WriteAsync("A", ct);
                await lote.RequestStream.WriteAsync("B", ct);
                await lote.RequestStream.CompleteAsync();
                Assert.Equal("A,B", await lote.ResponseAsync);
            }

            using (var duplex = cliente.CanalBidireccional(ct))
            {
                await duplex.RequestStream.WriteAsync("hola", ct);
                await duplex.RequestStream.CompleteAsync();
                Assert.True(await duplex.ResponseStream.MoveNext(ct));
                Assert.Equal("ECO:hola", duplex.ResponseStream.Current);
            }

            // 4. ServicioComun.ConsultarEstadoComando solo responde al usuario dueño del comando (Defecto #5)
            var bytesPropio = cliente.ConsultarEstadoServicioComun(comandoId, ct);
            Assert.NotEmpty(bytesPropio);
            Assert.Contains("OperacionPruebaGrpc", Encoding.UTF8.GetString(bytesPropio), StringComparison.Ordinal);

            canal.EstablecerSesion(tokenOtroUsuario);
            var bytesOtro = cliente.ConsultarEstadoServicioComun(comandoId, ct);
            Assert.Empty(bytesOtro);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public async Task CanalServicio_RechazaCertificadoImpostorNoFirmadoPorCaInterna()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-impostor.db", claveCruda, out var tokenValido, out _, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaImpostor = RSA.Create(2048);
        using var certImpostor = CrearCertificadoAutofirmado("CN=localhost", rsaImpostor);
        var rutaPfx = Path.Combine(CarpetaTemporal, "impostor.pfx");
        File.WriteAllBytes(rutaPfx, certImpostor.Export(X509ContentType.Pfx, "clave"));

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                "--Servidor:Certificado:Contrasenia=clave",
                "--Servidor:Certificado:ProteccionContrasenia=Ninguna",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            canal.EstablecerSesion(tokenValido);
            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            await Assert.ThrowsAsync<RpcException>(() => cliente.ConsultarComandoAsync(comandoId.ToString("D"), ct));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public async Task LimitadorTasa_DevuelveResourceExhaustedYCanalNoReintenta()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-ratelimit.db", claveCruda, out var tokenValido, out _, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certServidor = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, rsaCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "ratelimit.pfx");
        File.WriteAllBytes(rutaPfx, certServidor.Export(X509ContentType.Pfx, "clave"));

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                "--Servidor:Certificado:Contrasenia=clave",
                "--Servidor:Certificado:ProteccionContrasenia=Ninguna",
                "--Seguridad:LimiteTasa:CriticosPorMinuto=1",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canal = new CanalServicio(
                new OpcionesCanalServicio
                {
                    DireccionServidor = direccion,
                    CertificadoCaInterna = certCa,
                    HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
                },
                calculadorEspera: _ => TimeSpan.Zero);
            canal.EstablecerSesion(tokenValido);
            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            var primero = await canal.EjecutarComandoEscritura(
                comandoId,
                (id, token) => cliente.ConsultarComandoAsync(id.ToString("D"), token),
                (_, _) => Task.FromResult<string?>(null),
                ct);
            Assert.Equal(EstadoComandoEscritura.Confirmado, primero.Estado);

            var segundo = await canal.EjecutarComandoEscritura(
                comandoId,
                (id, token) => cliente.ConsultarComandoAsync(id.ToString("D"), token),
                (_, _) => Task.FromResult<string?>(null),
                ct);
            Assert.Equal(EstadoComandoEscritura.RechazadoFuncional, segundo.Estado);
            Assert.Equal("E-SEG-LIMITE-TASA", segundo.CodigoError);
            Assert.Equal(1, segundo.IntentosRealizados);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public void HostServicio_ExigeHttpsEnProduccionYFallaAlArrancarSiBaseEstaDanada()
    {
        var errorHttpPuertoFijo = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(["--Kestrel:Endpoints:Grpc:Url=http://127.0.0.1:5443"]));
        Assert.Contains("HTTPS/TLS", errorHttpPuertoFijo.Message, StringComparison.Ordinal);

        var rutaDanada = Path.Combine(CarpetaTemporal, "danada.db");
        File.WriteAllText(rutaDanada, "no-es-una-base-sqlite-cifrada");

        var errorHttpConBase = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:Grpc:Url=http://127.0.0.1:0",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("HTTPS/TLS", errorHttpConBase.Message, StringComparison.Ordinal);

        Assert.Throws<ErrorConexion>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Datos:RutaBase={rutaDanada}",
                "--Datos:ClaveBase=cualquiera",
                "--Datos:Proteccion=Ninguna",
            ]));
    }

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Interna", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa, RSA rsaCa, bool incluirIp)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        if (incluirIp)
        {
            san.AddIpAddress(IPAddress.Loopback);
        }

        req.CertificateExtensions.Add(san.Build());
        using var soloPublico = req.Create(certCa, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(7), BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private static X509Certificate2 CrearCertificadoAutofirmado(string sujeto, RSA rsa)
    {
        var req = new CertificateRequest(sujeto, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(7));
    }

    private string CrearBaseCifradaConSesion(
        string nombre,
        string clave,
        out string tokenOpaco,
        out string tokenOtroUsuario,
        out Guid comandoId)
    {
        var destino = Path.Combine(CarpetaTemporal, nombre);
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(destino, clave))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using (var conexionCreacion = new SqliteConnection(cadena))
        {
            conexionCreacion.Open();
            FuncionesSql.Registrar(conexionCreacion, () => SesionActual.SesionTecnicaSistemaId);
            Ejecutar(conexionCreacion, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            Ejecutar(conexionCreacion, $"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");

            using (var txSchema = conexionCreacion.BeginTransaction(deferred: false))
            using (var cmdSchema = conexionCreacion.CreateCommand())
            {
                cmdSchema.Transaction = txSchema;
                cmdSchema.CommandText = File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "schema_completo.sql"));
                cmdSchema.ExecuteNonQuery();
                txSchema.Commit();
            }

            Ejecutar(conexionCreacion, File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "05_semilla.sql")));

            Ejecutar(conexionCreacion, "PRAGMA auto_vacuum = INCREMENTAL;");
            Ejecutar(conexionCreacion, "VACUUM;");
            Ejecutar(conexionCreacion, "PRAGMA journal_mode = WAL;");
        }

        var personaId = Guid.CreateVersion7();
        var personaBId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var usuarioBId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var sesionBId = Guid.CreateVersion7();
        comandoId = Guid.CreateVersion7();
        tokenOpaco = SesionActual.GenerarTokenOpaco();
        tokenOtroUsuario = SesionActual.GenerarTokenOpaco();
        var huella = SesionActual.CalcularHuellaToken(tokenOpaco);
        var huellaB = SesionActual.CalcularHuellaToken(tokenOtroUsuario);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var conexion = fabrica.Abrir();
        using var tx = conexion.BeginTransaction(deferred: false);
        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '0102030405', 'Luis', 'Gomez',
                '1991-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 90000, 0, '2026-11-25T10:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'luis.gomez', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Caja-1', 'EXITO', @huella
            );
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaBId, 'N', 'C', '0102030406', 'Marta', 'Diaz',
                '1992-04-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 95000, 0, '2026-11-25T10:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioBId, @personaBId, 'marta.diaz', '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionBId, @usuarioBId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Caja-2', 'EXITO', @huellaB
            );
            INSERT INTO aud_comando_procesado (
                comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, procesado_en
            ) VALUES (
                @comandoId, 'OperacionPruebaGrpc', 'reg_parametro_normativo', @personaId, '{"ok":true}', @sesionId, '2026-11-25T10:01:00.000Z'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                personaBId = personaBId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                usuarioBId = usuarioBId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                sesionBId = sesionBId.ToString("D"),
                huella,
                huellaB,
                comandoId = comandoId.ToString("D"),
            },
            tx);
        tx.Commit();
        return destino;
    }

    private static byte[] CodificarConsultaEstadoComandoSolicitud(Guid comandoId)
    {
        var textoUuid = Encoding.UTF8.GetBytes(comandoId.ToString("D"));
        var mensaje = new byte[4 + textoUuid.Length];
        mensaje[0] = 0x0A; // ConsultaEstadoComandoSolicitud.comando_id (campo 1, length-delimited)
        mensaje[1] = (byte)(2 + textoUuid.Length);
        mensaje[2] = 0x0A; // ComandoId.valor (campo 1, string)
        mensaje[3] = (byte)textoUuid.Length;
        Buffer.BlockCopy(textoUuid, 0, mensaje, 4, textoUuid.Length);
        return mensaje;
    }

    private static void Ejecutar(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
