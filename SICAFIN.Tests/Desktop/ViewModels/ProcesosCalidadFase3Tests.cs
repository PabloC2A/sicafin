using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ProcesosCalidadFase3Tests
{
    private sealed class DialogoPrueba : SICAFIN.Desktop.Presentation.Validation.ObservableViewModel;
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ConfirmacionAnterior_NoEjecutaTrasReactivarOReingresar(bool devengo, bool cambiarSesion)
    {
        var mediator = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(mediator);
        using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar,
            SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);
        var vm = ProcesosFase9Datos.Crear(mediator, nav, sesion); await vm.CargaActual;
        vm.AnioDevengo = 2026; vm.MesDevengo = 10;
        if (devengo) vm.GenerarDevengoCommand.Execute(null);
        else vm.EjecutarCierreCommand.Execute(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (cambiarSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        dialogo.ConfirmCommand.Execute(null);
        Assert.False(vm.Ocupado);
        Assert.DoesNotContain(mediator.ReceivedCalls(), call => call.GetArguments().FirstOrDefault()
            is GenerarDevengoMensual or ProcesarCierreDiarioSistema);
    }

    [Theory]
    [InlineData("61 * * * *")]
    [InlineData("* * *")]
    [InlineData("0 0 0 * 13 *")]
    public async Task CronInvalido_SeIndicaEnElFormularioSinEnviarComando(string expresion)
    {
        var mediator = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(mediator);
        using var nav = new NavigationStore();
        var vm = ProcesosFase9Datos.Crear(mediator, nav); await vm.CargaActual;
        vm.AbrirProcesoCommand.Execute(null);
        vm.NombreProceso = "BALANCE-DIARIO"; vm.ExpresionCronProceso = expresion;
        await vm.ConfirmarProcesoCommand.ExecuteAsync(null);
        Assert.True(vm.HasErrors);
        Assert.DoesNotContain(mediator.ReceivedCalls(), call => call.GetArguments().FirstOrDefault()
            is CrearProcesoProgramado or ActualizarProcesoProgramado);
    }

    [Fact]
    public async Task GuardadoTardio_NoCierraElDialogoQueSustituyoAlEditor()
    {
        var mediator = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(mediator);
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<CrearProcesoProgramado>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore();
        var vm = ProcesosFase9Datos.Crear(mediator, nav); await vm.CargaActual;
        vm.AbrirProcesoCommand.Execute(null);
        vm.NombreProceso = "BALANCE-DIARIO"; vm.ExpresionCronProceso = "0 22 * * *";
        nav.LimpiarNotificacion();
        nav.ShowModal(new DialogoPrueba());
        var guardar = vm.ConfirmarProcesoCommand.ExecuteAsync(null);
        nav.CloseModal();
        var reemplazo = new DialogoPrueba(); nav.ShowModal(reemplazo);
        pendiente.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        await guardar;
        Assert.Same(reemplazo, nav.CurrentModalViewModel);
        Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task RecargaFallida_NoConservaProgramacionAnteriorComoVigente()
    {
        var mediator = Substitute.For<IMediator>(); ProcesosFase9Datos.Preparar(mediator, ProcesosFase9Datos.Fila());
        using var nav = new NavigationStore();
        var vm = ProcesosFase9Datos.Crear(mediator, nav); await vm.CargaActual;
        await vm.CargarProcesosCommand.ExecuteAsync(null);
        Assert.Single(vm.Procesos);
        mediator.Send(Arg.Any<TableroProcesos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaTableroProcesoDto>>.Fallido(DomainError.BusinessRule("Tablero no disponible")));
        await vm.CargarProcesosCommand.ExecuteAsync(null);
        Assert.Empty(vm.Procesos);
        Assert.True(vm.Tablero.Vacio);
        Assert.Equal("Tablero no disponible", vm.ErrorProcesos);
    }
}
