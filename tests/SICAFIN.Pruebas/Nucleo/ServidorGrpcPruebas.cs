using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Dapper;
using Grpc.AspNetCore.Server;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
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

    private static readonly Method<string, string> MetodoServerStreaming = new(
        MethodType.ServerStreaming,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "EscucharEventos",
        MarshallerTexto,
        MarshallerTexto);

    private static readonly Method<string, string> MetodoPublico = new(
        MethodType.Unary,
        "sicafin.prueba.v1.ServicioEstadoPrueba",
        "PingPublico",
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
            binder.AddMethod(
                MetodoServerStreaming,
                servicio is null ? null : new ServerStreamingServerMethod<string, string>(servicio.EscucharEventos));
            binder.AddMethod(
                MetodoPublico,
                servicio is null ? null : new UnaryServerMethod<string, string>(servicio.PingPublico));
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

        public virtual Task EscucharEventos(
            string filtro,
            IServerStreamWriter<string> responseStream,
            ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));

        public virtual Task<string> PingPublico(string entrada, ServerCallContext context) =>
            throw new RpcException(new Status(StatusCode.Unimplemented, string.Empty));
    }

    public sealed class ServicioEstadoPruebaGrpc(IUnidadDeTrabajo unidadDeTrabajo, ISesion sesion) : ServicioEstadoPruebaBase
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
                await responseStream.WriteAsync($"ECO:{sesion.UsuarioId:D}:{requestStream.Current}", context.CancellationToken).ConfigureAwait(false);
            }
        }

        public override async Task EscucharEventos(
            string filtro,
            IServerStreamWriter<string> responseStream,
            ServerCallContext context)
        {
            await responseStream.WriteAsync($"EVT:{sesion.UsuarioId:D}:{filtro}:1", context.CancellationToken).ConfigureAwait(false);
            await responseStream.WriteAsync($"EVT:{sesion.UsuarioId:D}:{filtro}:2", context.CancellationToken).ConfigureAwait(false);
        }

        [AllowAnonymous]
        public override Task<string> PingPublico(string entrada, ServerCallContext context) =>
            Task.FromResult($"{sesion.Autenticada}:{entrada}");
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

        public AsyncServerStreamingCall<string> EscucharEventos(string filtro, CancellationToken ct = default) =>
            CallInvoker.AsyncServerStreamingCall(MetodoServerStreaming, null, new CallOptions(cancellationToken: ct), filtro);

        public Task<string> PingPublicoAsync(string entrada, CancellationToken ct = default) =>
            CallInvoker.AsyncUnaryCall(MetodoPublico, null, new CallOptions(cancellationToken: ct), entrada).ResponseAsync;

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
        var conSan = CrearCertificadoFirmadoPorCa("CN=sicafin-srv", rsa, certCa, incluirIp: true);
        var sinIp = CrearCertificadoFirmadoPorCa("CN=sicafin-srv", rsa, certCa, incluirIp: false);

        Assert.True(ServidorGrpc.TieneSanDnsEIpLan(conSan));
        Assert.False(ServidorGrpc.TieneSanDnsEIpLan(sinIp));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-11")]
    public async Task HostRealConTlsYBaseCifrada_DescubreModulosExigeSesionStreamingYAislaUsuarios()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion(
            "grpc-host.db",
            claveCruda,
            out var tokenValido,
            out var tokenOtroUsuario,
            out var usuarioId,
            out var comandoId,
            out var sesionId,
            out var sesionOtroUsuarioId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certServidor = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "servidor.pfx");
        const string clavePfx = "clave-temporal-prueba";
        File.WriteAllBytes(rutaPfx, certServidor.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await aplicacion.StartAsync(ct);
        try
        {
            var validador = aplicacion.Services.GetRequiredService<ValidadorSesion>();
            validador.RegistrarActividad(sesionId);
            validador.RegistrarActividad(sesionOtroUsuarioId);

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

            // 1. Sin sesión -> E-SEG-SESION en unario, client-streaming, server-streaming y duplex-streaming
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

            var serverStreamSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var llamada = cliente.EscucharEventos("caja", ct);
                await llamada.ResponseStream.MoveNext(ct);
            });
            Assert.Equal(StatusCode.Unauthenticated, serverStreamSinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", serverStreamSinSesion.Trailers.GetValue("codigo-error"));

            var duplexSinSesion = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                using var llamada = cliente.CanalBidireccional(ct);
                await llamada.ResponseStream.MoveNext(ct);
            });
            Assert.Equal(StatusCode.Unauthenticated, duplexSinSesion.StatusCode);
            Assert.Equal("E-SEG-SESION", duplexSinSesion.Trailers.GetValue("codigo-error"));

            // 1b. Endpoint [AllowAnonymous] permite acceso sin sesión con ISesion.Autenticada = false
            var publico = await cliente.PingPublicoAsync("salud", ct);
            Assert.Equal("False:salud", publico);

            // 2. Con sesión técnica de sistema por red -> E-SEG-SESION
            canal.EstablecerSesion(SesionActual.SesionTecnicaSistemaId.ToString("D"));
            var conSistema = Assert.Throws<RpcException>(() => cliente.ConsultarComando(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, conSistema.StatusCode);
            Assert.Equal("E-SEG-SESION", conSistema.Trailers.GetValue("codigo-error"));

            // 3. Con token opaco válido -> unario, client-streaming, server-streaming y duplex-streaming (con ISesion.UsuarioId propagado)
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

            using (var eventos = cliente.EscucharEventos("caja", ct))
            {
                var recibidos = new List<string>();
                while (await eventos.ResponseStream.MoveNext(ct))
                {
                    recibidos.Add(eventos.ResponseStream.Current);
                }

                Assert.Equal([$"EVT:{usuarioId:D}:caja:1", $"EVT:{usuarioId:D}:caja:2"], recibidos);
            }

            using (var duplex = cliente.CanalBidireccional(ct))
            {
                await duplex.RequestStream.WriteAsync("hola", ct);
                await duplex.RequestStream.CompleteAsync();
                Assert.True(await duplex.ResponseStream.MoveNext(ct));
                Assert.Equal($"ECO:{usuarioId:D}:hola", duplex.ResponseStream.Current);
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
    public async Task CanalServicio_RechazaHojaConEmisorCaFalsoAunquePresenteCertificadoPublicoRealDeLaCa()
    {
        var ct = TestContext.Current.CancellationToken;
        var nombreCa = $"CN=SICAFIN CA Suplantada {Guid.CreateVersion7():N}";
        using var rsaCaReal = RSA.Create(2048);
        using var certCaReal = CrearCaInterna(rsaCaReal, nombreCa);
        using var rsaCaFalsa = RSA.Create(2048);
        using var certCaFalsa = CrearCaInterna(rsaCaFalsa, nombreCa);
        using var rsaHoja = RSA.Create(2048);
        using var hojaEnMemoria = CrearCertificadoFirmadoPorCa("CN=localhost", rsaHoja, certCaFalsa, incluirIp: true);
        using var hojaFalsa = X509CertificateLoader.LoadPkcs12(hojaEnMemoria.Export(X509ContentType.Pfx, "x"), "x");
        using var certCaRealPublica = X509CertificateLoader.LoadCertificate(certCaReal.RawData);

        // Servidor hostil: no usa el código del servicio y envía la raíz real junto a la hoja falsa.
        using var escucha = new TcpListener(IPAddress.Loopback, 0);
        try
        {
            escucha.Start();
            var contexto = SslStreamCertificateContext.Create(hojaFalsa, [certCaRealPublica], offline: true);
            var atencion = AtenderUnaConexionTlsAsync(escucha, contexto, ct);

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = $"https://127.0.0.1:{((IPEndPoint)escucha.LocalEndpoint).Port}",
                CertificadoCaInterna = certCaReal,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCaReal),
            });
            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            var rpc = await Assert.ThrowsAsync<RpcException>(
                () => cliente.ConsultarComandoAsync(Guid.CreateVersion7().ToString("D"), ct));

            Assert.True(
                ContieneExcepcion<AuthenticationException>(rpc) || ContieneExcepcion<AuthenticationException>(rpc.Status.DebugException),
                $"Se esperaba AuthenticationException, pero se obtuvo: {rpc}");
            await atencion;
        }
        finally
        {
            RetirarDeAlmacenesIntermedios(nombreCa);
        }
    }

    private static async Task AtenderUnaConexionTlsAsync(
        TcpListener escucha,
        SslStreamCertificateContext contexto,
        CancellationToken ct)
    {
        using var conexion = await escucha.AcceptTcpClientAsync(ct);
        await using var tls = new SslStream(conexion.GetStream());
        try
        {
            await tls.AuthenticateAsServerAsync(
                new SslServerAuthenticationOptions
                {
                    ServerCertificateContext = contexto,
                    ApplicationProtocols = [SslApplicationProtocol.Http2],
                },
                ct);
            // La estación rechaza tras recibir el certificado: la lectura termina al cerrar la conexión.
            _ = await tls.ReadAsync(new byte[1], ct);
        }
        catch (Exception ex) when (ex is IOException or AuthenticationException)
        {
            // Rechazo esperado desde la estación.
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "U-01/CA-9")]
    public async Task CanalServicio_ConectaCuandoElPfxIncluyeLaCadenaCompleta(bool conIntermedia)
    {
        var ct = TestContext.Current.CancellationToken;
        var marca = Guid.CreateVersion7().ToString("N");
        var nombreRaiz = $"CN=SICAFIN CA Raiz {marca}";
        var nombreIntermedia = $"CN=SICAFIN CA Intermedia {marca}";
        using var rsaRaiz = RSA.Create(2048);
        using var raiz = CrearCaInterna(rsaRaiz, nombreRaiz);
        using var rsaIntermedia = RSA.Create(2048);
        using var intermedia = CrearCaIntermedia(nombreIntermedia, rsaIntermedia, raiz);
        using var rsaHoja = RSA.Create(2048);
        using var hoja = CrearCertificadoFirmadoPorCa(
            "CN=localhost", rsaHoja, conIntermedia ? intermedia : raiz, incluirIp: true);
        using var raizPublica = X509CertificateLoader.LoadCertificate(raiz.RawData);
        using var intermediaPublica = X509CertificateLoader.LoadCertificate(intermedia.RawData);

        var coleccion = new X509Certificate2Collection { hoja, raizPublica };
        if (conIntermedia)
        {
            coleccion.Add(intermediaPublica);
        }

        var rutaPfx = Path.Combine(CarpetaTemporal, $"cadena-{marca}.pfx");
        const string clavePfx = "clave-cadena";
        File.WriteAllBytes(rutaPfx, coleccion.Export(X509ContentType.Pfx, clavePfx)!);
        var rutaCifrada = CrearBaseCifradaConSesion($"grpc-cadena-{marca}.db", "clave-cadena", out _, out _, out _, out var comandoId);

        try
        {
            await using var aplicacion = Program.CrearAplicacion(
                [
                    "--environment=Development",
                    "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                    "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                    $"--Servidor:Certificado:Ruta={rutaPfx}",
                    $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                    $"--Datos:RutaBase={rutaCifrada}",
                    "--Datos:ClaveBase=clave-cadena",
                    "--Datos:Proteccion=Ninguna",
                ],
                typeof(ServidorGrpcPruebas).Assembly);
            await aplicacion.StartAsync(ct);

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = aplicacion.Services.GetRequiredService<IServer>()
                    .Features.GetRequiredFeature<IServerAddressesFeature>()
                    .Addresses.Single(),
                CertificadoCaInterna = raiz,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(raiz),
            });

            // Sin sesión: que responda el servicio demuestra que la estación aceptó el certificado.
            var respuesta = await Assert.ThrowsAsync<RpcException>(
                () => canal.Cliente<ClienteEstadoPrueba>().ConsultarComandoAsync(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.Unauthenticated, respuesta.StatusCode);
            Assert.Equal("E-SEG-SESION", respuesta.Trailers.GetValue("codigo-error"));

            await aplicacion.StopAsync(ct);
            Assert.Equal(0, ContarEnAlmacenesIntermedios(nombreRaiz));
        }
        finally
        {
            RetirarDeAlmacenesIntermedios(nombreIntermedia);
            RetirarDeAlmacenesIntermedios(nombreRaiz);
        }
    }

    private static X509Certificate2 CrearCaIntermedia(string sujeto, RSA rsa, X509Certificate2 raiz)
    {
        var req = new CertificateRequest(sujeto, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        using var publica = req.Create(
            raiz,
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow.AddDays(80),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return publica.CopyWithPrivateKey(rsa);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public async Task CanalServicio_RechazaHojaFirmadaPorCaRealConSanDeOtroHost()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-adv-san.db", claveCruda, out var tokenValido, out _, out _, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaHoja = RSA.Create(2048);
        using var certOtroHost = CrearCertificadoFirmadoPorCa(
            "CN=otro-equipo.lan",
            rsaHoja,
            certCa,
            incluirIp: true,
            dnsSan: "otro-equipo.lan",
            ipSan: IPAddress.Parse("10.20.30.40"));

        var rutaPfx = Path.Combine(CarpetaTemporal, "adv-otro-san.pfx");
        const string clavePfx = "clave-adv-2";
        File.WriteAllBytes(rutaPfx, certOtroHost.Export(X509ContentType.Pfx, clavePfx));

        await ExigirRechazoTlsReal(
            rutaPfx,
            clavePfx,
            rutaCifrada,
            claveCruda,
            certCa,
            CanalServicio.CalcularHuellaSpki(certCa),
            tokenValido,
            comandoId,
            ct);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public async Task CanalServicio_RechazaCaCorrectaCuandoHuellaSpkiEsDistinta()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-adv-huella.db", claveCruda, out var tokenValido, out _, out _, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaHoja = RSA.Create(2048);
        using var certValido = CrearCertificadoFirmadoPorCa("CN=localhost", rsaHoja, certCa, incluirIp: true);

        var rutaPfx = Path.Combine(CarpetaTemporal, "adv-huella.pfx");
        const string clavePfx = "clave-adv-3";
        File.WriteAllBytes(rutaPfx, certValido.Export(X509ContentType.Pfx, clavePfx));

        await ExigirRechazoTlsReal(
            rutaPfx,
            clavePfx,
            rutaCifrada,
            claveCruda,
            certCa,
            new string('0', 64),
            tokenValido,
            comandoId,
            ct);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public async Task LimitadorTasa_PorPoliticaYGlobal_DevuelvenResourceExhaustedYCanalNoReintenta()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion(
            "grpc-ratelimit.db",
            claveCruda,
            out var tokenValido,
            out _,
            out _,
            out var comandoId,
            out var sesionId,
            out _);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certServidor = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "ratelimit.pfx");
        const string clavePfx = "clave-rate";
        File.WriteAllBytes(rutaPfx, certServidor.Export(X509ContentType.Pfx, clavePfx));

        // 1. Límite por política de críticos = 1/minuto
        await using (var appPolitica = Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                "--Seguridad:LimiteTasa:CriticosPorMinuto=1",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly))
        {
            await appPolitica.StartAsync(ct);
            try
            {
                appPolitica.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(sesionId);
                var direccion = appPolitica.Services.GetRequiredService<IServer>()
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
                await appPolitica.StopAsync(ct);
            }
        }

        // 2. Límite global = 1/minuto
        await using var appGlobal = Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                "--Seguridad:LimiteTasa:GlobalPorMinuto=1",
                $"--Datos:RutaBase={rutaCifrada}",
                $"--Datos:ClaveBase={claveCruda}",
                "--Datos:Proteccion=Ninguna",
            ],
            typeof(ServidorGrpcPruebas).Assembly);

        await appGlobal.StartAsync(ct);
        try
        {
            appGlobal.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(sesionId);
            var direccion = appGlobal.Services.GetRequiredService<IServer>()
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

            _ = await cliente.ConsultarComandoAsync(comandoId.ToString("D"), ct);
            var excedido = await Assert.ThrowsAsync<RpcException>(() => cliente.ConsultarComandoAsync(comandoId.ToString("D"), ct));
            Assert.Equal(StatusCode.ResourceExhausted, excedido.StatusCode);
            Assert.Equal("E-SEG-LIMITE-TASA", excedido.Trailers.GetValue("codigo-error"));
        }
        finally
        {
            await appGlobal.StopAsync(ct);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-7")]
    public async Task HostServicio_EndurecimientoCertificadoTlsBaseObligatoriaYAvisoVencimientoAsync()
    {
        // HTTP fuera de loopback:0 rechazado
        var errorHttpPuertoFijo = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(["--Kestrel:Endpoints:Grpc:Url=http://127.0.0.1:5443"]));
        Assert.Contains("HTTPS/TLS", errorHttpPuertoFijo.Message, StringComparison.Ordinal);

        // HTTPS sin Datos:RutaBase rechazado fuera del modo de humo
        var errorSinBase = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(["--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0"]));
        Assert.Contains("Datos:RutaBase", errorSinBase.Message, StringComparison.Ordinal);

        var rutaDanada = Path.Combine(CarpetaTemporal, "danada.db");
        File.WriteAllText(rutaDanada, "no-es-una-base-sqlite-cifrada");

        // HTTP con Datos:RutaBase rechazado
        var errorHttpConBase = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:Grpc:Url=http://127.0.0.1:0",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("HTTPS/TLS", errorHttpConBase.Message, StringComparison.Ordinal);

        // (c) Datos:RutaBase exige certificado TLS configurado
        var errorSinCert = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("Servidor:Certificado", errorSinCert.Message, StringComparison.Ordinal);

        // (b) Kestrel:Certificates y Kestrel:Endpoints:*:Certificate rechazados
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "valido-p4.pfx");
        const string clavePfx = "clave-p4";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        var errorKestrelGlobal = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Kestrel:Certificates:Default:Path={rutaPfx}",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("Kestrel:Certificates", errorKestrelGlobal.Message, StringComparison.Ordinal);

        var errorKestrelEndpoint = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Kestrel:Endpoints:GrpcTls:Certificate:Path={rutaPfx}",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("Certificate", errorKestrelEndpoint.Message, StringComparison.Ordinal);

        // (a) ProteccionContrasenia=Ninguna rechazada con Datos:RutaBase
        var errorProteccionNinguna = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={clavePfx}",
                "--Servidor:Certificado:ProteccionContrasenia=Ninguna",
                $"--Datos:RutaBase={rutaDanada}",
            ]));
        Assert.Contains("ProteccionContrasenia=Ninguna", errorProteccionNinguna.Message, StringComparison.Ordinal);

        // Con certificado DPAPI válido y base dañada falla temprano antes de escuchar
        Assert.Throws<ErrorConexion>(() =>
            Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaDanada}",
                $"--Datos:ClaveBase={ProtegerParaPrueba("cualquiera")}",
            ]));

        // Alerta al arrancar y repetición diaria si el certificado vence en menos de 30 días
        using var certPorVencer = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true, diasVigencia: 10);
        var vencimiento = new DateTimeOffset(certPorVencer.NotAfter.ToUniversalTime());
        var relojFijo = new FakeTimeProvider(vencimiento.AddDays(-10));
        var logs = new ConcurrentQueue<(LogLevel Nivel, string Mensaje)>();
        using var factory = LoggerFactory.Create(b => b.AddProvider(new ProveedorLogsLista(logs)));
        var logger = factory.CreateLogger<MonitorVencimientoCertificado>();

        ServidorGrpc.VerificarVencimientoCertificado(certSrv, logger, relojFijo);
        Assert.Empty(logs);

        ServidorGrpc.VerificarVencimientoCertificado(certPorVencer, logger, relojFijo);
        Assert.True(logs.TryDequeue(out var aviso));
        Assert.Equal(LogLevel.Warning, aviso.Nivel);
        Assert.Contains("vence", aviso.Mensaje, StringComparison.Ordinal);

        // Monitor diario con PeriodicTimer + FakeTimeProvider
        using var monitor = new MonitorVencimientoCertificado(certPorVencer, logger, relojFijo);
        await monitor.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            for (var i = 0; i < 50 && logs.IsEmpty; i++)
            {
                relojFijo.Advance(TimeSpan.FromDays(1));
                await Task.Delay(20, TestContext.Current.CancellationToken);
            }

            Assert.True(logs.TryDequeue(out var diario));
            Assert.Equal(LogLevel.Warning, diario.Nivel);
        }
        finally
        {
            await monitor.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public async Task EjecutarComandoEscritura_ConServidorRealYPinIncorrecto_NoActivaVerificacionPendiente()
    {
        var ct = TestContext.Current.CancellationToken;
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-ej-pin.db", claveCruda, out var tokenValido, out _, out _, out var comandoId);

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certServidor = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, "ej-pin.pfx");
        const string clavePfx = "clave-ej-pin";
        File.WriteAllBytes(rutaPfx, certServidor.Export(X509ContentType.Pfx, clavePfx));

        await using var aplicacion = Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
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
                HuellaSpkiCaSha256 = new string('f', 64),
            });
            canal.EstablecerSesion(tokenValido);
            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            var resultado = await canal.EjecutarComandoEscritura(
                comandoId,
                (id, token) => cliente.ConsultarComandoAsync(id.ToString("D"), token),
                (_, _) => Task.FromResult<string?>(null),
                ct);

            Assert.Equal(EstadoComandoEscritura.ErrorTecnico, resultado.Estado);
            Assert.Equal("E-RED-CONEXION-SEGURA", resultado.CodigoError);
            Assert.Equal(1, resultado.IntentosRealizados);
            Assert.False(canal.VerificacionPendiente);
            Assert.True(canal.PuedeIniciarNuevaCaptura);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    [Theory]
    [InlineData("MinutosInactividad", "0")]
    [InlineData("MaxIntentosFallidos", "0")]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task OpcionesSeguridad_ValorFueraDeRango_ImpideArrancarConValidateOnStart(string clave, string valor)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var aplicacion = Program.CrearAplicacion(
            [
                "--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0",
                "--Kestrel:Endpoints:Prueba:Protocols=Http2",
                $"--Seguridad:{clave}={valor}",
                "--Logging:EventLog:LogLevel:Default=None",
            ]);

        await Assert.ThrowsAsync<OptionsValidationException>(() => aplicacion.StartAsync(ct));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [Trait("Criterio", "U-01/CA-7")]
    public void ModuloComun_DatosProteccionNingunaFueraDeDevelopment_EsRechazada(string entorno)
    {
        var rutaBase = Path.Combine(CarpetaTemporal, $"prot-ninguna-{entorno}.db");
        File.WriteAllText(rutaBase, "archivo-prueba");

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, $"prot-ninguna-{entorno}.pfx");
        const string clavePfx = "clave-prot";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        var error = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                $"--environment={entorno}",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaBase}",
                "--Datos:ClaveBase=cualquiera",
                "--Datos:Proteccion=Ninguna",
            ]));

        Assert.Contains("Datos:Proteccion=Ninguna", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Invalida")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Criterio", "U-01/CA-7")]
    public void ModuloComun_DatosProteccionValorInvalido_EsRechazadoExplicitamente(string valorInvalido)
    {
        var rutaBase = Path.Combine(CarpetaTemporal, $"prot-invalida-{Guid.CreateVersion7():N}.db");
        File.WriteAllText(rutaBase, "archivo-prueba");

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        var rutaPfx = Path.Combine(CarpetaTemporal, $"prot-invalida-{Guid.CreateVersion7():N}.pfx");
        const string clavePfx = "clave-prot-inv";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));

        var error = Assert.Throws<InvalidOperationException>(() =>
            Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaBase}",
                "--Datos:ClaveBase=cualquiera",
                $"--Datos:Proteccion={valorInvalido}",
            ]));

        Assert.Contains("Datos:Proteccion", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task Arranque_PfxConRaizDeLaCa_NoAgregaCertificadosAlAlmacenDelEquipo()
    {
        var ct = TestContext.Current.CancellationToken;
        var nombreCa = $"CN=SICAFIN CA Almacen {Guid.CreateVersion7():N}";
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa, nombreCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa, incluirIp: true);
        using var certCaPublica = X509CertificateLoader.LoadCertificate(certCa.RawData);
        var rutaPfx = Path.Combine(CarpetaTemporal, $"con-raiz-{Guid.CreateVersion7():N}.pfx");
        const string clavePfx = "clave-con-raiz";
        File.WriteAllBytes(rutaPfx, new X509Certificate2Collection { certSrv, certCaPublica }.Export(X509ContentType.Pfx, clavePfx)!);
        var rutaCifrada = CrearBaseCifradaConSesion("grpc-almacen.db", "clave-almacen", out _, out _, out _, out _);

        try
        {
            await using var aplicacion = Program.CrearAplicacion(
                [
                    "--environment=Development",
                    "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                    $"--Servidor:Certificado:Ruta={rutaPfx}",
                    $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                    $"--Datos:RutaBase={rutaCifrada}",
                    "--Datos:ClaveBase=clave-almacen",
                    "--Datos:Proteccion=Ninguna",
                ],
                typeof(ServidorGrpcPruebas).Assembly);
            await aplicacion.StartAsync(ct);
            await aplicacion.StopAsync(ct);

            Assert.Equal(0, ContarEnAlmacenesIntermedios(nombreCa));
        }
        finally
        {
            RetirarDeAlmacenesIntermedios(nombreCa);
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public void ConstruirCertificadosDesdeColeccion_SiFallaInspeccionDeExtensiones_LiberaHojaIntermediosYRestantes()
    {
        var marca = Guid.CreateVersion7().ToString("N");
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa, $"CN=SICAFIN CA Fallo Carga {marca}");
        using var rsaIntermedia = RSA.Create(2048);
        using var certIntermedia = CrearCaIntermedia($"CN=SICAFIN CA Intermedia Fallo {marca}", rsaIntermedia, certCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certIntermedia, incluirIp: true);

        using var intermediaPublica = X509CertificateLoader.LoadCertificate(certIntermedia.RawData);
        using var caPublica = X509CertificateLoader.LoadCertificate(certCa.RawData);
        var pfxBytes = new X509Certificate2Collection { certSrv, intermediaPublica, caPublica }
            .Export(X509ContentType.Pfx, "clave-fallo")!;

        var coleccion = X509CertificateLoader.LoadPkcs12Collection(pfxBytes, "clave-fallo");
        Assert.Equal(3, coleccion.Count);

        var inspeccionados = 0;
        Assert.Throws<CryptographicException>(() =>
            ServidorGrpc.ConstruirCertificadosDesdeColeccion(
                coleccion,
                "fallo-inspeccion.pfx",
                esRaiz: _ =>
                {
                    inspeccionados++;
                    if (inspeccionados == 2)
                    {
                        throw new CryptographicException("Fallo simulado al decodificar extensiones de certificado.");
                    }

                    return false;
                }));

        foreach (var certificado in coleccion)
        {
            Assert.Equal(IntPtr.Zero, certificado.Handle);
        }
    }

    private static int ContarEnAlmacenesIntermedios(string sujeto)
    {
        var total = 0;
        foreach (var ubicacion in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
        {
            using var almacen = new X509Store(StoreName.CertificateAuthority, ubicacion);
            almacen.Open(OpenFlags.ReadOnly);
            var certificados = almacen.Certificates;
            try
            {
                total += certificados.Count(c => c.Subject == sujeto);
            }
            finally
            {
                foreach (var certificado in certificados)
                {
                    certificado.Dispose();
                }
            }
        }

        return total;
    }

    private static void RetirarDeAlmacenesIntermedios(string sujeto)
    {
        foreach (var ubicacion in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
        {
            using var almacen = new X509Store(StoreName.CertificateAuthority, ubicacion);
            try
            {
                almacen.Open(ubicacion == StoreLocation.LocalMachine
                    ? OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly
                    : OpenFlags.ReadWrite);
            }
            catch (CryptographicException) when (ubicacion == StoreLocation.LocalMachine)
            {
                continue;
            }

            var certificados = almacen.Certificates;
            try
            {
                foreach (var certificado in certificados.Where(c => c.Subject == sujeto).ToArray())
                {
                    almacen.Remove(certificado);
                }
            }
            finally
            {
                foreach (var certificado in certificados)
                {
                    certificado.Dispose();
                }
            }
        }
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-6")]
    public async Task Detencion_LiberaElCertificadoCargadoDesdeArchivo()
    {
        var ct = TestContext.Current.CancellationToken;
        var marca = Guid.CreateVersion7().ToString("N");
        var nombreRaiz = $"CN=SICAFIN CA Raiz Lib {marca}";
        var nombreIntermedia = $"CN=SICAFIN CA Intermedia Lib {marca}";
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa, nombreRaiz);
        using var rsaIntermedia = RSA.Create(2048);
        using var intermedia = CrearCaIntermedia(nombreIntermedia, rsaIntermedia, certCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, intermedia, incluirIp: true);
        using var intermediaPublica = X509CertificateLoader.LoadCertificate(intermedia.RawData);
        var rutaPfx = Path.Combine(CarpetaTemporal, $"liberacion-{marca}.pfx");
        const string clavePfx = "clave-liberacion";
        File.WriteAllBytes(rutaPfx, new X509Certificate2Collection { certSrv, intermediaPublica }.Export(X509ContentType.Pfx, clavePfx)!);
        var rutaCifrada = CrearBaseCifradaConSesion($"grpc-liberacion-{marca}.db", "clave-liberacion", out _, out _, out _, out _);

        X509Certificate2 hojaCargada;
        X509Certificate2 intermedioCargado;
        try
        {
            await using (var aplicacion = Program.CrearAplicacion(
                [
                    "--environment=Development",
                    "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                    $"--Servidor:Certificado:Ruta={rutaPfx}",
                    $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                    $"--Datos:RutaBase={rutaCifrada}",
                    "--Datos:ClaveBase=clave-liberacion",
                    "--Datos:Proteccion=Ninguna",
                ],
                typeof(ServidorGrpcPruebas).Assembly))
            {
                await aplicacion.StartAsync(ct);
                var certificados = aplicacion.Services.GetRequiredService<CertificadosTls>();
                hojaCargada = certificados.Hoja;
                intermedioCargado = Assert.Single(certificados.Intermedios!);
                Assert.NotEqual(IntPtr.Zero, hojaCargada.Handle);
                Assert.NotEqual(IntPtr.Zero, intermedioCargado.Handle);
                await aplicacion.StopAsync(ct);
            }

            Assert.Equal(IntPtr.Zero, hojaCargada.Handle);
            Assert.Equal(IntPtr.Zero, intermedioCargado.Handle);
        }
        finally
        {
            RetirarDeAlmacenesIntermedios(nombreIntermedia);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "U-01/CA-6")]
    public void CrearAplicacion_SiFallaElArranque_LiberaHojaEIntermedios(bool fallaDespuesDeBuild)
    {
        var marca = Guid.CreateVersion7().ToString("N");
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa, $"CN=SICAFIN CA Falla {marca}");
        using var rsaIntermedia = RSA.Create(2048);
        using var intermedia = CrearCaIntermedia($"CN=SICAFIN CA Intermedia Falla {marca}", rsaIntermedia, certCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, intermedia, incluirIp: true);
        using var intermediaPublica = X509CertificateLoader.LoadCertificate(intermedia.RawData);
        var rutaPfx = Path.Combine(CarpetaTemporal, $"falla-arranque-{marca}.pfx");
        const string clavePfx = "clave-falla";
        File.WriteAllBytes(rutaPfx, new X509Certificate2Collection { certSrv, intermediaPublica }.Export(X509ContentType.Pfx, clavePfx)!);

        var rutaInexistente = Path.Combine(CarpetaTemporal, $"no-existe-{marca}.db");
        string[] args =
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
            $"--Datos:RutaBase={rutaInexistente}",
            "--Datos:ClaveBase=clave-falla",
            fallaDespuesDeBuild ? "--Datos:Proteccion=Ninguna" : "--Datos:Proteccion=Invalido",
        ];

        CertificadosTls? certificados = null;
        var error = Assert.ThrowsAny<Exception>(() =>
            Program.CrearAplicacion(args, out certificados, typeof(ServidorGrpcPruebas).Assembly));

        Assert.NotNull(error);
        Assert.NotNull(certificados);
        Assert.Equal(IntPtr.Zero, certificados.Hoja.Handle);
        Assert.Equal(IntPtr.Zero, Assert.Single(certificados.Intermedios!).Handle);
    }

    private static async Task ExigirRechazoTlsReal(
        string rutaPfx,
        string clavePfx,
        string rutaCifrada,
        string claveCruda,
        X509Certificate2 certCaCliente,
        string huellaCliente,
        string tokenValido,
        Guid comandoId,
        CancellationToken ct)
    {
        await using var aplicacion = Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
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
                CertificadoCaInterna = certCaCliente,
                HuellaSpkiCaSha256 = huellaCliente,
            });
            canal.EstablecerSesion(tokenValido);
            var cliente = canal.Cliente<ClienteEstadoPrueba>();

            var rpc = await Assert.ThrowsAsync<RpcException>(() => cliente.ConsultarComandoAsync(comandoId.ToString("D"), ct));
            // En .NET 10 / Grpc.Net.Client, HttpRequestError.SecureConnectionError (AuthenticationException)
            // se traduce a StatusCode.Internal (evitando además reintentos ante certificados inválidos).
            Assert.Equal(StatusCode.Internal, rpc.StatusCode);
            Assert.True(
                ContieneExcepcion<AuthenticationException>(rpc) || ContieneExcepcion<AuthenticationException>(rpc.Status.DebugException),
                $"Se esperaba AuthenticationException interna en StatusCode.Internal, pero se obtuvo: {rpc}");
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private static bool ContieneExcepcion<T>(Exception? ex) where T : Exception
    {
        var actual = ex;
        while (actual is not null)
        {
            if (actual is T)
            {
                return true;
            }

            actual = actual.InnerException;
        }

        return false;
    }

    private static string ProtegerParaPrueba(string contrasenia) =>
        OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(contrasenia)
            : throw new PlatformNotSupportedException("La protección DPAPI solo se prueba en Windows.");

    // Nombre propio por CA: un certificado homónimo que haya quedado en el equipo no interfiere.
    private static X509Certificate2 CrearCaInterna(RSA rsaCa, string? sujeto = null)
    {
        sujeto ??= $"CN=SICAFIN CA Prueba {Guid.CreateVersion7():N}";
        var req = new CertificateRequest(sujeto, rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(90));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(
        string sujeto,
        RSA rsaSrv,
        X509Certificate2 certCa,
        bool incluirIp,
        string dnsSan = "localhost",
        IPAddress? ipSan = null,
        int diasVigencia = 60)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName(dnsSan);
        if (incluirIp)
        {
            san.AddIpAddress(ipSan ?? IPAddress.Loopback);
        }

        req.CertificateExtensions.Add(san.Build());
        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(diasVigencia),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private sealed class ProveedorLogsLista(ConcurrentQueue<(LogLevel Nivel, string Mensaje)> destino) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new LoggerLista(destino);

        public void Dispose()
        {
        }

        private sealed class LoggerLista(ConcurrentQueue<(LogLevel Nivel, string Mensaje)> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                destino.Enqueue((logLevel, formatter(state, exception)));
        }
    }

    private string CrearBaseCifradaConSesion(
        string nombre,
        string clave,
        out string tokenOpaco,
        out string tokenOtroUsuario,
        out Guid usuarioIdSalida,
        out Guid comandoId) =>
        CrearBaseCifradaConSesion(
            nombre,
            clave,
            out tokenOpaco,
            out tokenOtroUsuario,
            out usuarioIdSalida,
            out comandoId,
            out _,
            out _);

    private string CrearBaseCifradaConSesion(
        string nombre,
        string clave,
        out string tokenOpaco,
        out string tokenOtroUsuario,
        out Guid usuarioIdSalida,
        out Guid comandoId,
        out Guid sesionIdSalida,
        out Guid sesionBIdSalida)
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
                cmdSchema.CommandText = File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "schema_completo.sql"));
                cmdSchema.ExecuteNonQuery();
                txSchema.Commit();
            }

            Ejecutar(conexionCreacion, File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "05_semilla.sql")));

            Ejecutar(conexionCreacion, "PRAGMA auto_vacuum = INCREMENTAL;");
            Ejecutar(conexionCreacion, "VACUUM;");
            Ejecutar(conexionCreacion, "PRAGMA journal_mode = WAL;");
        }

        var personaId = Guid.CreateVersion7();
        var personaBId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        usuarioIdSalida = usuarioId;
        var usuarioBId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var sesionBId = Guid.CreateVersion7();
        sesionIdSalida = sesionId;
        sesionBIdSalida = sesionBId;
        comandoId = Guid.CreateVersion7();
        tokenOpaco = SesionActual.GenerarTokenOpaco();
        tokenOtroUsuario = SesionActual.GenerarTokenOpaco();
        var huella = SesionActual.CalcularHuellaToken(tokenOpaco);
        var huellaB = SesionActual.CalcularHuellaToken(tokenOtroUsuario);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var inicioUtc = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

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
                @sesionId, @usuarioId, @inicioUtc, '127.0.0.1', 'Caja-1', 'EXITO', @huella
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
                @sesionBId, @usuarioBId, @inicioUtc, '127.0.0.1', 'Caja-2', 'EXITO', @huellaB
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
                inicioUtc,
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
