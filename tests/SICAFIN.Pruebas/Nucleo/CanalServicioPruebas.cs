using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Grpc.Core;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class CanalServicioPruebas
{
    [Fact]
    [Trait("Criterio", "U-01/CA-13")]
    public async Task EjecutarComandoEscritura_ReintentaHastaTresVecesConMismoComandoIdYRetrocesoExponencial()
    {
        var ct = TestContext.Current.CancellationToken;
        var esperas = new List<TimeSpan>();
        using var canal = new CanalServicio(
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            TimeProvider.System,
            intento =>
            {
                var espera = TimeSpan.FromMilliseconds(10 * (1 << (intento - 1)));
                esperas.Add(espera);
                return TimeSpan.Zero;
            },
            new SocketsHttpHandler());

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
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero,
            manejadorHttp: new SocketsHttpHandler());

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
            new OpcionesCanalServicio { DireccionServidor = "https://localhost:5443" },
            calculadorEspera: _ => TimeSpan.Zero,
            manejadorHttp: new SocketsHttpHandler());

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
    [Trait("Criterio", "U-01/CA-9")]
    public void ValidarPinningSpki_AceptaHuellaDeLaCaYRechazaCertificadoDistinto()
    {
        using var rsaCa = RSA.Create(2048);
        var reqCa = new CertificateRequest("CN=SICAFIN CA Interna", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        reqCa.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var certCa = reqCa.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        using var rsaOtro = RSA.Create(2048);
        var reqOtro = new CertificateRequest("CN=Impostor", rsaOtro, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certOtro = reqOtro.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var huellaCa = CanalServicio.CalcularHuellaSpki(certCa);

        Assert.True(CanalServicio.ValidarPinningSpki(certCa, null, huellaCa));
        Assert.False(CanalServicio.ValidarPinningSpki(certOtro, null, huellaCa));
    }
}
