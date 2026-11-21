using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

public sealed class PlanificadorCoordinacionTests
{
    [Fact]
    public async Task ResultadoConfirmado_SeGuardaAunqueElTokenSeCanceleAlTerminar()
    {
        var carpeta = Path.Combine(CarpetasPrueba.Raiz, "sicafin-planificador-" + Guid.NewGuid().ToString("N"));
        var procesos = Substitute.For<IProcesosProgramados>();
        var id = Guid.NewGuid();
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(
            Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso(
                [new(id, "BALANCE-DIARIO", null, "* * * * *", true, null, null, [])]));
        using var cancelacion = new CancellationTokenSource();
        procesos.EjecutarAsync(id, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cancelacion.Cancel();
            return Task.FromResult(Resultado<bool>.Exitoso(true));
        });
        using var planificador = new PlanificadorProcesos(procesos, AhorroFase5Datos.Sesion(),
            NullLogger<PlanificadorProcesos>.Instance, Path.Combine(carpeta, "copia.db"));
        try
        {
            var momento = new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.Zero);
            await planificador.RevisarAsync(momento, cancelacion.Token);
            var registros = Directory.GetFiles(Path.Combine(carpeta, "programacion-copia", id.ToString("N")), "*.json");
            var registro = Assert.Single(registros);
            Assert.Contains("Correcta", await File.ReadAllTextAsync(registro));
            await planificador.RevisarAsync(momento);
            await procesos.Received(1).EjecutarAsync(id, Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
        finally { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true); }
    }

    [Fact]
    public Task Temporizador_AlDetenerCancelaLaRevisionYAlReiniciarUsaOtraVida()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        var primera = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var segunda = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pendienteNueva = new TaskCompletionSource<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var llamadas = 0;
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            var token = call.Arg<CancellationToken>();
            if (++llamadas == 1) { primera.SetResult(token); return pendiente.Task; }
            segunda.TrySetResult(token);
            return pendienteNueva.Task;
        });
        using var planificador = Crear(procesos, AhorroFase5Datos.Sesion());
        planificador.Iniciar();
        var tokenAnterior = await primera.Task.WaitAsync(TimeSpan.FromSeconds(5));
        planificador.Detener();
        Assert.True(tokenAnterior.IsCancellationRequested);
        pendiente.SetCanceled(tokenAnterior);
        await Task.Yield();
        planificador.Iniciar();
        var tokenNuevo = await segunda.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(tokenNuevo.IsCancellationRequested);
        Assert.NotEqual(tokenAnterior, tokenNuevo);
        planificador.Detener();
        Assert.True(tokenNuevo.IsCancellationRequested);
        pendienteNueva.SetCanceled(tokenNuevo);
        await Task.Yield();
    });

    private static PlanificadorProcesos Crear(IProcesosProgramados procesos, SesionActual sesion)
        => new(procesos, sesion, NullLogger<PlanificadorProcesos>.Instance,
            Path.Combine(Path.GetTempPath(), "sicafin-coordinacion-" + Guid.NewGuid().ToString("N"), "copia.db"));

    [Fact]
    public async Task FalloDeConsulta_NoBloqueaLasSiguientesRevisiones()
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(
            Task.FromException<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(new InvalidOperationException("Consulta interrumpida")),
            Task.FromResult(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso([])));
        using var planificador = Crear(procesos, AhorroFase5Datos.Sesion());
        var momento = new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.Zero);

        await Assert.ThrowsAsync<InvalidOperationException>(() => planificador.RevisarAsync(momento));
        await planificador.RevisarAsync(momento.AddMinutes(1));

        await procesos.Received(2).ListarActivosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RevisionesSimultaneas_NoDuplicanConsultaYPermitenLaSiguiente()
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var planificador = Crear(procesos, AhorroFase5Datos.Sesion());
        var momento = new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.Zero);

        var primera = planificador.RevisarAsync(momento);
        await planificador.RevisarAsync(momento);
        await procesos.Received(1).ListarActivosAsync(Arg.Any<CancellationToken>());
        respuesta.SetResult(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso([]));
        await primera;
        await planificador.RevisarAsync(momento.AddMinutes(1));
        await procesos.Received(2).ListarActivosAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task SesionCambiaDuranteConsulta_NoEjecutaNiReclamaOcurrencia(int cambio)
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<ProcesoProgramadoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var sesion = AhorroFase5Datos.Sesion();
        using var planificador = Crear(procesos, sesion);
        var consulta = planificador.RevisarAsync(new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.Zero));
        var original = sesion.Sesion!;
        if (cambio == 0) sesion.Cerrar();
        else if (cambio == 1) sesion.Iniciar(original with { Codigo = "otro-operador", UsuarioId = Guid.NewGuid() });
        else if (cambio == 2) sesion.Iniciar(original with { Permisos = [] });
        else if (cambio == 3) sesion.Iniciar(original with { UsuarioId = Guid.NewGuid() });
        else sesion.Iniciar(original with { });
        respuesta.SetResult(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso(
            [new(Guid.NewGuid(), "BALANCE-DIARIO", null, "* * * * *", true, null, null, [])]));

        await consulta;

        await procesos.DidNotReceive().EjecutarAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelacionPrevia_NoConsultaYLiberaLaSiguienteRevision()
    {
        var procesos = Substitute.For<IProcesosProgramados>();
        procesos.ListarActivosAsync(Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProcesoProgramadoDto>>.Exitoso([]));
        using var planificador = Crear(procesos, AhorroFase5Datos.Sesion());
        using var cancelacion = new CancellationTokenSource();
        cancelacion.Cancel();
        var momento = new DateTimeOffset(2026, 11, 14, 10, 0, 0, TimeSpan.Zero);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => planificador.RevisarAsync(momento, cancelacion.Token));
        await procesos.DidNotReceive().ListarActivosAsync(Arg.Any<CancellationToken>());
        await planificador.RevisarAsync(momento);
        await procesos.Received(1).ListarActivosAsync(Arg.Any<CancellationToken>());
    }
}
