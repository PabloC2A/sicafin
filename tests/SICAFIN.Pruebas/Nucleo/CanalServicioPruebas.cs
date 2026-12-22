using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
[Trait("Categoria", "Escritorio")]
public sealed class CanalServicioPruebas
{
    [Fact]
    public void FalloTlsNoSeClasificaComoDesconexionDeRed()
    {
        var fallo = new HttpRequestException(HttpRequestError.SecureConnectionError, "Conexión segura no disponible.");
        var rpc = new RpcException(new Status(StatusCode.Internal, "Error de transporte.", fallo));
        Assert.False(CanalServicio.EsFalloDeConexion(rpc));
        var red = new HttpRequestException(HttpRequestError.ConnectionError, "Red no disponible.");
        Assert.True(CanalServicio.EsFalloDeConexion(new RpcException(new Status(StatusCode.Internal, "Error de red.", red))));
    }
    [Theory]
    [InlineData(2000)]
    [InlineData(2099)]
    public void PlazoDeTransporteUsaElRelojDelSistemaNoElInyectado(int anio)
    {
        var reloj = new FakeTimeProvider(new DateTimeOffset(anio, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var canal = new CanalServicio(new HttpClientHandler(), reloj: reloj);
        var antes = TimeProvider.System.GetUtcNow().UtcDateTime;
        var plazo = canal.CalcularPlazoUtc(TimeSpan.FromSeconds(2));
        var despues = TimeProvider.System.GetUtcNow().UtcDateTime;

        Assert.Same(reloj, canal.Reloj);
        Assert.InRange(plazo, antes.AddSeconds(2), despues.AddSeconds(2));
        Assert.True(canal.CalcularPlazoUtc(TimeSpan.Zero) <= TimeProvider.System.GetUtcNow().UtcDateTime);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_ReintentaHastaTresVecesConMismoComandoIdYRetrocesoExponencial()
    {
        var ct = TestContext.Current.CancellationToken;
        var esperas = new List<TimeSpan>();
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            TimeProvider.System,
            intento =>
            {
                var espera = TimeSpan.FromMilliseconds(10 * (1 << (intento - 1)));
                esperas.Add(espera);
                return TimeSpan.Zero;
            });

        var comandoId = Guid.CreateVersion7();
        var idsRecibidos = new List<Guid>();
        var intentos = 0;

        var resultado = await canal.EjecutarComandoEscritura(
            comandoId,
            (id, _) =>
            {
                idsRecibidos.Add(id);
                intentos++;
                if (intentos < 3)
                {
                    throw new RpcException(new Status(StatusCode.Unavailable, "Red temporalmente no disponible."));
                }

                return Task.FromResult("OK-3");
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(EstadoComandoEscritura.Confirmado, resultado.Estado);
        Assert.Equal("OK-3", resultado.Valor);
        Assert.Equal(3, resultado.IntentosRealizados);
        Assert.Equal([comandoId, comandoId, comandoId], idsRecibidos);
        Assert.Equal([TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(20)], esperas);
        Assert.False(canal.VerificacionPendiente);
        Assert.True(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_NuncaReintentaRechazoFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        var comandoId = Guid.CreateVersion7();
        var envios = 0;

        var resultado = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (_, _) =>
            {
                envios++;
                var trailers = new Metadata { { "codigo-error", "E-TES-SALDO-INSUFICIENTE" } };
                throw new RpcException(new Status(StatusCode.FailedPrecondition, "Saldo insuficiente."), trailers);
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(EstadoComandoEscritura.RechazadoFuncional, resultado.Estado);
        Assert.Equal("E-TES-SALDO-INSUFICIENTE", resultado.CodigoError);
        Assert.Equal(1, envios);
        Assert.Equal(1, resultado.IntentosRealizados);
        Assert.False(canal.VerificacionPendiente);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_SiPersisteIncertidumbre_ActivaVerificacionPendienteYBloqueaNuevaCaptura()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        var comandoId = Guid.CreateVersion7();
        var envios = 0;

        var incierto = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (_, _) =>
            {
                envios++;
                throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Tiempo de espera agotado."));
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(3, envios);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, incierto.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoId, canal.ComandoPendienteId);
        Assert.Equal("Verificación pendiente", canal.MensajeEstado);
        Assert.False(canal.PuedeIniciarNuevaCaptura);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            canal.EjecutarComandoEscritura(
                Guid.CreateVersion7(),
                (_, _) => Task.FromResult("OTRO"),
                (_, _) => Task.FromResult<string?>(null),
                ct));

        // Al confirmar mediante consulta del comando original, rehabilita la captura.
        var resuelto = await canal.VerificarComandoPendiente<string>(
            (id, _) =>
            {
                Assert.Equal(comandoId, id);
                return Task.FromResult<string?>("COMPROBANTE-001");
            },
            ct);

        Assert.Equal(EstadoComandoEscritura.Confirmado, resuelto.Estado);
        Assert.Equal("COMPROBANTE-001", resuelto.Valor);
        Assert.False(canal.VerificacionPendiente);
        Assert.True(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_AnteCancelledOUnknown_PasaAVerificacionPendienteSinReintentar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        // 1. StatusCode.Unknown sin confirmación -> verificación pendiente sin reintentos y sin tratar como rechazo funcional.
        var comandoUnknown = Guid.CreateVersion7();
        var enviosUnknown = 0;
        var resUnknown = await canal.EjecutarComandoEscritura<string>(
            comandoUnknown,
            (_, _) =>
            {
                enviosUnknown++;
                throw new RpcException(new Status(StatusCode.Unknown, "Conexión interrumpida antes de recibir estado."));
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(1, enviosUnknown);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resUnknown.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoUnknown, canal.ComandoPendienteId);

        // Resolver pendiente para habilitar la siguiente prueba.
        var resueltoUnknown = await canal.VerificarComandoPendiente<string>((_, _) => Task.FromResult<string?>("RESUELTO"), ct);
        Assert.Equal(EstadoComandoEscritura.Confirmado, resueltoUnknown.Estado);

        // 2. StatusCode.Cancelled con token del llamador ya cancelado -> mantiene verificación pendiente sin reintentar.
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var comandoCancelado = Guid.CreateVersion7();
        var enviosCancelado = 0;
        var resCancelado = await canal.EjecutarComandoEscritura<string>(
            comandoCancelado,
            (_, _) =>
            {
                enviosCancelado++;
                throw new RpcException(new Status(StatusCode.Cancelled, "Solicitud cancelada tras envío."));
            },
            (_, _) => Task.FromResult<string?>("NO_DEBERIA_MARCAR_RECHAZO"),
            cts.Token);

        Assert.Equal(1, enviosCancelado);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resCancelado.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoCancelado, canal.ComandoPendienteId);
        Assert.False(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_AnteInternalSinTrailerYHttpRequestException_PasaAVerificacionPendienteSinReintentar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        // 1. StatusCode.Internal sin trailer codigo-error -> VerificacionPendiente (no RechazadoFuncional)
        var cmdInternal = Guid.CreateVersion7();
        var enviosInternal = 0;
        var resInternal = await canal.EjecutarComandoEscritura<string>(
            cmdInternal,
            (_, _) =>
            {
                enviosInternal++;
                throw new RpcException(new Status(StatusCode.Internal, "Fallo interno tras iniciar respuesta."));
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(1, enviosInternal);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resInternal.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(cmdInternal, canal.ComandoPendienteId);

        var resuelto = await canal.VerificarComandoPendiente<string>((_, _) => Task.FromResult<string?>("CONFIRMADO"), ct);
        Assert.Equal(EstadoComandoEscritura.Confirmado, resuelto.Estado);

        // 2. HttpRequestException fuera de RpcException -> VerificacionPendiente sin reintentar
        var cmdRed = Guid.CreateVersion7();
        var enviosRed = 0;
        var resRed = await canal.EjecutarComandoEscritura<string>(
            cmdRed,
            (_, _) =>
            {
                enviosRed++;
                throw new HttpRequestException("Conexión TCP reiniciada al leer la respuesta.");
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(1, enviosRed);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resRed.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(cmdRed, canal.ComandoPendienteId);
        Assert.False(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_FalloPrevioAlEnvio_NoActivaVerificacionPendiente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        // ConnectionError en DebugException tras agotar intentos devuelve ErrorTecnico sin VerificacionPendiente
        var exConexion = new HttpRequestException(HttpRequestError.ConnectionError, "Host inaccesible.");
        var resConexion = await canal.EjecutarComandoEscritura<string>(
            Guid.CreateVersion7(),
            (_, _) => throw new RpcException(new Status(StatusCode.Unavailable, "Sin conexión.", exConexion)),
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(EstadoComandoEscritura.ErrorTecnico, resConexion.Estado);
        Assert.Equal("E-RED-SIN-CONEXION", resConexion.CodigoError);
        Assert.Equal(3, resConexion.IntentosRealizados);
        Assert.False(canal.VerificacionPendiente);
        Assert.True(canal.PuedeIniciarNuevaCaptura);

        // NameResolutionError devuelve E-RED-SIN-CONEXION sin VerificacionPendiente
        var exDns = new HttpRequestException(HttpRequestError.NameResolutionError, "DNS no encontrado.");
        var resDns = await canal.EjecutarComandoEscritura<string>(
            Guid.CreateVersion7(),
            (_, _) => throw new RpcException(new Status(StatusCode.Unavailable, "DNS.", exDns)),
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(EstadoComandoEscritura.ErrorTecnico, resDns.Estado);
        Assert.Equal("E-RED-SIN-CONEXION", resDns.CodigoError);
        Assert.False(canal.VerificacionPendiente);

        // SecureConnectionError nunca reintenta y devuelve E-RED-CONEXION-SEGURA sin VerificacionPendiente
        var exTls = new HttpRequestException(HttpRequestError.SecureConnectionError, "TLS inválido.", new AuthenticationException("Certificado rechazado."));
        var intentosTls = 0;
        var resTls = await canal.EjecutarComandoEscritura<string>(
            Guid.CreateVersion7(),
            (_, _) =>
            {
                intentosTls++;
                throw new RpcException(new Status(StatusCode.Internal, "Fallo TLS.", exTls));
            },
            (_, _) => Task.FromResult<string?>(null),
            ct);

        Assert.Equal(1, intentosTls);
        Assert.Equal(EstadoComandoEscritura.ErrorTecnico, resTls.Estado);
        Assert.Equal("E-RED-CONEXION-SEGURA", resTls.CodigoError);
        Assert.False(canal.VerificacionPendiente);
        Assert.True(canal.PuedeIniciarNuevaCaptura);
    }

    [Theory]
    [InlineData(StatusCode.DeadlineExceeded, HttpRequestError.ConnectionError)]
    [InlineData(StatusCode.Unavailable, HttpRequestError.ConnectionError)]
    [InlineData(StatusCode.DeadlineExceeded, HttpRequestError.SecureConnectionError)]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_FalloPrevioTrasIntentoIncierto_ConsultaYBloqueaNuevaCaptura(
        StatusCode primerEstado,
        HttpRequestError ultimoFallo)
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);
        var comandoId = Guid.CreateVersion7();
        var envios = new List<Guid>();
        var consultas = new List<Guid>();

        var resultado = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (id, _) =>
            {
                envios.Add(id);
                if (envios.Count == 1)
                {
                    throw new RpcException(new Status(primerEstado, "Resultado incierto."));
                }

                var error = envios.Count == 2 ? HttpRequestError.ConnectionError : ultimoFallo;
                throw new RpcException(new Status(
                    StatusCode.Unavailable, "Falló la conexión.", new HttpRequestException(error, "No se abrió la conexión.")));
            },
            (id, _) =>
            {
                consultas.Add(id);
                return Task.FromResult<string?>(null);
            },
            ct);

        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resultado.Estado);
        Assert.Equal(3, resultado.IntentosRealizados);
        Assert.Equal([comandoId, comandoId, comandoId], envios);
        Assert.Equal(comandoId, Assert.Single(consultas));
        Assert.Equal(comandoId, canal.ComandoPendienteId);
        Assert.True(canal.VerificacionPendiente);
        Assert.False(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_CancelacionDelRetrocesoTrasIntentoIncierto_BloqueaNuevaCaptura()
    {
        using var cancelacion = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ =>
            {
                cancelacion.Cancel();
                return TimeSpan.FromSeconds(1);
            });
        var comandoId = Guid.CreateVersion7();

        var resultado = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Resultado incierto.")),
            (_, _) => throw new InvalidOperationException("La consulta debe quedar pendiente al cancelar."),
            cancelacion.Token);

        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resultado.Estado);
        Assert.Equal(1, resultado.IntentosRealizados);
        Assert.Equal(comandoId, canal.ComandoPendienteId);
        Assert.True(canal.VerificacionPendiente);
        Assert.False(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task ConsultarYResolverPendiente_AtrapaRpcExceptionConCodigoErrorSinPropagar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        var cmdId = Guid.CreateVersion7();
        var resultado = await canal.EjecutarComandoEscritura<string>(
            cmdId,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Tiempo de espera agotado.")),
            (_, _) =>
            {
                var trailers = new Metadata { { "codigo-error", "E-SEG-SESION" } };
                throw new RpcException(new Status(StatusCode.Unauthenticated, "Sesión expirada."), trailers);
            },
            ct);

        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resultado.Estado);
        Assert.Equal("E-SEG-SESION", resultado.CodigoError);
        Assert.Equal("Sesión expirada.", resultado.Mensaje);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(cmdId, canal.ComandoPendienteId);

        // Reintentar la consulta mediante VerificarComandoPendiente tampoco propaga el trailer
        var segundo = await canal.VerificarComandoPendiente<string>(
            (_, _) =>
            {
                var trailers = new Metadata { { "codigo-error", "E-SEG-SESION" } };
                throw new RpcException(new Status(StatusCode.Unauthenticated, "Sesión inválida."), trailers);
            },
            ct);

        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, segundo.Estado);
        Assert.Equal("E-SEG-SESION", segundo.CodigoError);
        Assert.True(canal.VerificacionPendiente);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task LimpiarVerificacionPendiente_ConsultaTardiaDeComandoA_NoLimpiaComandoBPendiente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        var comandoA = Guid.CreateVersion7();
        var comandoB = Guid.CreateVersion7();
        var consultaTardiaIniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberarConsultaTardia = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        // 1. Comando A entra en verificación pendiente y su consulta automática queda en vuelo.
        var tareaA = canal.EjecutarComandoEscritura<string>(
            comandoA,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Tiempo de espera agotado en A.")),
            async (id, _) =>
            {
                Assert.Equal(comandoA, id);
                consultaTardiaIniciada.TrySetResult();
                return await liberarConsultaTardia.Task.ConfigureAwait(false);
            },
            ct);

        await consultaTardiaIniciada.Task.WaitAsync(ct);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoA, canal.ComandoPendienteId);

        // 2. Una verificación explícita resuelve A y habilita la captura para un nuevo comando B.
        var resueltoA = await canal.VerificarComandoPendiente<string>(
            (id, _) =>
            {
                Assert.Equal(comandoA, id);
                return Task.FromResult<string?>("CONFIRMADO-A");
            },
            ct);
        Assert.Equal(EstadoComandoEscritura.Confirmado, resueltoA.Estado);
        Assert.False(canal.VerificacionPendiente);

        // 3. Comando B falla y queda en verificación pendiente.
        var resultadoB = await canal.EjecutarComandoEscritura<string>(
            comandoB,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Tiempo de espera agotado en B.")),
            (_, _) => Task.FromResult<string?>(null),
            ct);
        Assert.Equal(EstadoComandoEscritura.VerificacionPendiente, resultadoB.Estado);
        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoB, canal.ComandoPendienteId);

        // 4. La consulta tardía de A responde después de que B ya está pendiente: B debe seguir pendiente.
        liberarConsultaTardia.SetResult("CONFIRMADO-A-TARDIO");
        var resultadoTardioA = await tareaA;
        Assert.Equal(EstadoComandoEscritura.Confirmado, resultadoTardioA.Estado);

        Assert.True(canal.VerificacionPendiente);
        Assert.Equal(comandoB, canal.ComandoPendienteId);
        Assert.Equal("Verificación pendiente", canal.MensajeEstado);
        Assert.False(canal.PuedeIniciarNuevaCaptura);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EstadoCambiado_SuscriptorQueLanzaExcepcion_NoPropagaYPermiteConsultaAutomatica()
    {
        var ct = TestContext.Current.CancellationToken;
        using var canal = new CanalServicio(
            new SocketsHttpHandler(),
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero);

        var estadosObservados = new List<bool>();
        canal.EstadoCambiado += () => throw new InvalidOperationException("Falla simulada en suscriptor de interfaz.");
        canal.EstadoCambiado += () => estadosObservados.Add(canal.VerificacionPendiente);

        var comandoId = Guid.CreateVersion7();
        var consultas = 0;

        var resultado = await canal.EjecutarComandoEscritura<string>(
            comandoId,
            (_, _) => throw new RpcException(new Status(StatusCode.DeadlineExceeded, "Tiempo de espera agotado.")),
            (id, _) =>
            {
                Assert.Equal(comandoId, id);
                consultas++;
                return Task.FromResult<string?>("CONFIRMADO-RESILIENCIA");
            },
            ct);

        Assert.Equal(EstadoComandoEscritura.Confirmado, resultado.Estado);
        Assert.Equal("CONFIRMADO-RESILIENCIA", resultado.Valor);
        Assert.Equal(1, consultas);
        Assert.False(canal.VerificacionPendiente);
        Assert.Null(canal.ComandoPendienteId);
        Assert.True(canal.PuedeIniciarNuevaCaptura);
        Assert.Equal([true, false], estadosObservados);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public void ValidarPinningSpki_ExigeCeroErroresSslYAceptaSoloHuellaDeLaCa()
    {
        using var rsaCa = RSA.Create(2048);
        var reqCa = new CertificateRequest($"CN=SICAFIN CA Prueba {Guid.CreateVersion7():N}", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        reqCa.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var certCa = reqCa.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        using var rsaOtro = RSA.Create(2048);
        var reqOtro = new CertificateRequest("CN=Impostor", rsaOtro, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certOtro = reqOtro.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var huellaCa = CanalServicio.CalcularHuellaSpki(certCa);

        Assert.True(CanalServicio.ValidarPinningSpki(certCa, null, SslPolicyErrors.None, huellaCa));
        Assert.False(CanalServicio.ValidarPinningSpki(certOtro, null, SslPolicyErrors.None, huellaCa));
        Assert.False(CanalServicio.ValidarPinningSpki(certCa, null, SslPolicyErrors.RemoteCertificateChainErrors, huellaCa));
        Assert.False(CanalServicio.ValidarPinningSpki(certCa, null, SslPolicyErrors.RemoteCertificateNameMismatch, huellaCa));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-9")]
    public void Constructor_ExigeHttpsYPinningSpkiConCaInterna()
    {
        Assert.Throws<InvalidOperationException>(() => new CanalServicio(new OpcionesCanalServicio()));
        Assert.Throws<InvalidOperationException>(() =>
            new CanalServicio(new OpcionesCanalServicio { HuellaSpkiCaSha256 = new string('a', 64) }));
        Assert.Throws<InvalidOperationException>(() =>
            new CanalServicio(new SocketsHttpHandler(), new OpcionesCanalServicio { DireccionServidor = "http://localhost:5443" }));
    }
}
