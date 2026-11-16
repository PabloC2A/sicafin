using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class ContabilidadCalidadFase11Datos
{
    public static CuentaDto Cuenta() => new(Guid.NewGuid(), "1.1.01.05", "Caja central", "Activo", 4, true, null, true);
    public static LineaDiarioDto Linea() => new(new(2026, 9, 15), 42, "Diario", "Ajuste de saldos", "1.1.01.05", "Caja central", 125m, 0m, Guid.NewGuid());
    public static void Plan(IMediator m)
    {
        m.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaDto>>.Exitoso([Cuenta()]));
        m.Send(Arg.Any<ListarMapeosMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MapeoMedioPagoDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarMapeosActividadFinanciera>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MapeoActividadFinancieraDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([new(Guid.NewGuid(), "Transferencia bancaria", null, false, 1, true)]));
    }
}

public sealed class ContabilidadCalidadFase11Tests
{
    [Theory]
    [InlineData("cerrar", false)] [InlineData("cerrar", true)]
    [InlineData("abrir", false)] [InlineData("abrir", true)]
    [InlineData("agencia", false)] [InlineData("agencia", true)]
    public async Task Periodo_ConfirmacionNoSobreviveSesionOReactivacion(string accion, bool sesion)
    {
        var m = Substitute.For<IMediator>(); ContabilidadFase8Datos.Preparar(m, ContabilidadFase8Datos.Agencia()); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var vm = new PeriodoContableViewModel(m, s, nav, FechaFija.Defecto); await vm.CargaActual;
        if (accion == "cerrar") await vm.CerrarPeriodoCommand.ExecuteAsync(null); else if (accion == "abrir") await vm.AbrirPeriodoCommand.ExecuteAsync(null); else await vm.CerrarAgenciaCommand.ExecuteAsync(null);
        var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CerrarPeriodo or AbrirPeriodo or RegistrarCierreContable);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task ReversoDeDiario_ConfirmacionNoSobreviveSesionOReactivacion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion(); var linea = ContabilidadCalidadFase11Datos.Linea();
        m.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([linea]));
        var vm = new LibroDiarioViewModel(m, s, Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.Seleccionada = linea; vm.MotivoReverso = "Cuenta asignada por error"; await vm.ReversarCommand.ExecuteAsync(null);
        var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ReversarAsiento);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task DesactivarCuenta_ConfirmacionNoSobreviveSesionOReactivacion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); ContabilidadCalidadFase11Datos.Plan(m); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var vm = new PlanCuentasViewModel(m, s, nav); await vm.CargaActual;
        await vm.DesactivarCuentaCommand.ExecuteAsync(vm.Cuentas[0].Codigo); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is DesactivarCuentaContable);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task EliminarCierre_ConfirmacionNoSobreviveSesionOReactivacion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia(); ContabilidadFase8Datos.Preparar(m, agencia); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var cierre = ContabilidadFase8Datos.Cierre(agencia.Id); m.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([cierre]));
        var vm = new CierresContablesViewModel(m, s, nav); await vm.CargaActual; vm.EliminarCommand.Execute(cierre); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is EliminarCierreContable);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Balance_ConsultaDeOtraSesionNoPublicaDatosNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<BalanceLineaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ConsultarBalanceComprobacion>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new BalanceViewModel(m, s, Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("balance anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso([new("1", "Activo", 125m, 0m, 125m, 0m)]));
        await vm.CargaActual; Assert.Empty(vm.Balance); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Diario_ConsultaDeOtraSesionNoPublicaDatosNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<LineaDiarioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new LibroDiarioViewModel(m, s, Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("diario anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([ContabilidadCalidadFase11Datos.Linea()]));
        await vm.CargaActual; Assert.Empty(vm.Diario); Assert.False(vm.ConsultaFallida); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task CatalogoContable_DeOtraSesionNoPublicaNombresNiErrores(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = ContabilidadFase8Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CuentaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarPlanCuentas>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new AsientoManualViewModel(m, s, nav, FechaFija.Defecto); vm.Lineas[0].AccountCode = "1.1.01.05"; s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("nombres anteriores")); else pendiente.SetResult(Resultado<IReadOnlyList<CuentaDto>>.Exitoso([ContabilidadCalidadFase11Datos.Cuenta()]));
        await vm.CargaActual; Assert.True(string.IsNullOrEmpty(vm.Lineas[0].AccountName)); Assert.False(vm.CargandoCuentas); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Resumen_GuardadoAnteriorNoLimpiaFormularioDeOtroAnio(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([]));
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<RegistrarResumenAnual>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new ResumenesAnualesViewModel(m, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.NuevoRegistroCommand.Execute(null); vm.CuentaRegistro = "1.1.01.05"; vm.OficinaRegistro = "01"; vm.DebeRegistro = 125m;
        var guardar = vm.GuardarRegistroCommand.ExecuteAsync(null); vm.Anio++;
        if (excepcion) pendiente.SetException(new InvalidOperationException("registro anterior")); else pendiente.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        await guardar;
        Assert.True(vm.MostrarRegistro); Assert.Equal("1.1.01.05", vm.CuentaRegistro); Assert.Null(vm.ErrorRegistro); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task Balance_ConsultaMasNuevaConservaPeriodoYFilasAunqueLaAnteriorLlegueDespues()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<BalanceLineaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var actual = new BalanceLineaDto("1", "Activo", 250m, 0m, 250m, 0m);
        m.Send(Arg.Any<ConsultarBalanceComprobacion>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task, Task.FromResult(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso([actual])));
        var vm = new BalanceViewModel(m, ContabilidadFase8Datos.Sesion(), Substitute.For<IServicioReportes>(), nav, FechaFija.Defecto); var primera = vm.CargaActual;
        vm.Mes = 10; await vm.ConsultarCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<IReadOnlyList<BalanceLineaDto>>.Exitoso([actual with { Debe = 125m }])); await primera;
        Assert.Equal(actual, Assert.Single(vm.Balance)); Assert.Equal(10, vm.MesConsultado); Assert.False(nav.HayNotificacionAbierta);
    }
}
