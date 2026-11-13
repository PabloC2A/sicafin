using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class ContabilidadFase8Datos
{
    public static SesionActual Sesion(params string[] permisos)
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "contador", "Contador", Guid.NewGuid(), "Pruebas",
            permisos.Length == 0 ? [Permisos.ContabilidadConsultar, Permisos.ContabilidadRegistrar, Permisos.ContabilidadCerrar] : permisos, DateTime.UtcNow));
        return sesion;
    }
    public static SucursalDto Agencia(Guid? id = null, string nombre = "Matriz") => new(id ?? Guid.NewGuid(), nombre, "01", null, null, null, true, null, true);
    public static CierreContableDto Cierre(Guid agencia, int dia = 2) => new(Guid.NewGuid(), agencia, new(2026, 10, dia), "contador", "Cierre de pruebas");
    public static void Preparar(IMediator mediator, params SucursalDto[] agencias)
    {
        mediator.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso(agencias));
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([]));
    }
    public static async Task Confirmar(ConfirmationDialogViewModel dialogo, Func<bool> ocupado)
    {
        dialogo.ConfirmCommand.Execute(null);
        for (var i = 0; i < 400 && ocupado(); i++) await Task.Delay(10);
        Assert.False(ocupado());
    }
}

public sealed class ContabilidadFase8ViewModelTests
{
    [Fact]
    public async Task Historial_UltimoSobreFuenteCompleta_PaginaConservadaYSoloConsultaNoElimina()
    {
        var mediator = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia();
        ContabilidadFase8Datos.Preparar(mediator, agencia);
        var cierres = Enumerable.Range(1, 10).Select(d => ContabilidadFase8Datos.Cierre(agencia.Id, d)).ToArray();
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso(cierres));
        using var nav = new NavigationStore(); var vm = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav); await vm.CargaActual;
        Assert.Equal(10, vm.UltimoCierre!.FechaCierre.Day); Assert.Equal(8, vm.Paginador.Elementos.Count);
        Assert.True(vm.EliminarCommand.CanExecute(vm.UltimoCierre)); Assert.False(vm.EliminarCommand.CanExecute(cierres[0]));
        vm.Paginador.NextPageCommand.Execute(null); await vm.ConsultarCommand.ExecuteAsync(null); Assert.Equal(2, vm.Paginador.CurrentPage);
        var lector = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(Permisos.ContabilidadConsultar), nav); await lector.CargaActual;
        lector.EliminarCommand.Execute(lector.UltimoCierre); Assert.False(lector.PuedeRegistrar); Assert.Null(nav.CurrentModalViewModel);
        await mediator.DidNotReceive().Send(Arg.Any<EliminarCierreContable>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Eliminar_ConfirmaIdentidad_RecargaSinRepetirAunqueFalleLectura(bool fallaLectura)
    {
        var mediator = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia(); var cierre = ContabilidadFase8Datos.Cierre(agencia.Id);
        ContabilidadFase8Datos.Preparar(mediator, agencia);
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([cierre]));
        mediator.Send(Arg.Any<EliminarCierreContable>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(cierre.Id));
        using var nav = new NavigationStore(); var vm = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav); await vm.CargaActual;
        vm.EliminarCommand.Execute(cierre); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains(dialogo.Details, d => d.Value == agencia.Nombre); Assert.True(dialogo.IsDanger);
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(_ => fallaLectura
            ? Task.FromException<Resultado<IReadOnlyList<CierreContableDto>>>(new InvalidOperationException("Lectura fallida"))
            : Task.FromResult(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([])));
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        await mediator.Received(1).Send(Arg.Is<EliminarCierreContable>(c => c.CierreId == cierre.Id), Arg.Any<CancellationToken>());
        Assert.Equal(fallaLectura, vm.HayErrorConsulta); Assert.False(vm.EliminarCommand.CanExecute(cierre));
        if (!fallaLectura) Assert.True(vm.MostrarVacio);
    }

    [Fact]
    public async Task CambioAgencia_DescartaRespuestaAnteriorYConfirmacionAntigua()
    {
        var mediator = Substitute.For<IMediator>(); var a = ContabilidadFase8Datos.Agencia(); var b = ContabilidadFase8Datos.Agencia(nombre: "Agencia B");
        var cierre = ContabilidadFase8Datos.Cierre(a.Id); ContabilidadFase8Datos.Preparar(mediator, a, b);
        mediator.Send(Arg.Is<ListarCierresContables>(q => q.SucursalId == a.Id), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([cierre]));
        using var nav = new NavigationStore(); var vm = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav); await vm.CargaActual;
        vm.EliminarCommand.Execute(cierre); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CierreContableDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Is<ListarCierresContables>(q => q.SucursalId == a.Id), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var cargaA = vm.ConsultarCommand.ExecuteAsync(null); vm.SucursalId = b.Id; await vm.CargaActual;
        pendiente.SetResult(Resultado<IReadOnlyList<CierreContableDto>>.Exitoso([cierre])); await cargaA;
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        Assert.Empty(vm.Cierres); Assert.Contains("Agencia B", vm.EstadoCierre);
        await mediator.DidNotReceive().Send(Arg.Any<EliminarCierreContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarCierre_CapturaFechaComentarioYNoRepiteEnvio()
    {
        var mediator = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia(); ContabilidadFase8Datos.Preparar(mediator, agencia);
        mediator.Send(Arg.Any<RegistrarCierreContable>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var nav = new NavigationStore(); var vm = new PeriodoContableViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.FechaCierre = new(2026, 10, 2); vm.ComentarioCierre = " Revisado "; await vm.CerrarAgenciaCommand.ExecuteAsync(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel); vm.FechaCierre = new(2026, 10, 3); vm.ComentarioCierre = "Otro";
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy); await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        await mediator.Received(1).Send(Arg.Is<RegistrarCierreContable>(c => c.FechaCierre == new DateOnly(2026, 10, 2) && c.Comentario == "Revisado"), Arg.Any<CancellationToken>());
        Assert.Contains("2026-10-02", vm.ResultadoCierre);
    }

    [Fact]
    public async Task SalirDuranteConsulta_NoPublicaResultadosNiError()
    {
        var mediator = Substitute.For<IMediator>(); var agencia = ContabilidadFase8Datos.Agencia(); ContabilidadFase8Datos.Preparar(mediator, agencia);
        using var nav = new NavigationStore(); var vm = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav); await vm.CargaActual;
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CierreContableDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediator.Send(Arg.Any<ListarCierresContables>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var carga = vm.ConsultarCommand.ExecuteAsync(null); vm.Desactivar(); pendiente.SetException(new InvalidOperationException("Lectura anterior")); await carga;
        Assert.Empty(vm.Cierres); Assert.False(vm.HayErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task SoloConsulta_NoPermiteRegistroManualNiCierreNiEdicionDeMedios()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var sesion = ContabilidadFase8Datos.Sesion(Permisos.ContabilidadConsultar);
        var manual = new AsientoManualViewModel(mediator, sesion, nav, FechaFija.Defecto) { Detalle = "Ajuste" };
        manual.Lineas[0].AccountCode = "1.1"; manual.Lineas[0].Debit = 10m; manual.Lineas[1].AccountCode = "2.1"; manual.Lineas[1].Credit = 10m;
        await manual.CargaActual; Assert.False(manual.RegistrarCommand.CanExecute(null)); await manual.RegistrarCommand.ExecuteAsync(null);
        var plan = new PlanCuentasViewModel(mediator, sesion, nav); await plan.CargaActual;
        plan.MediosPago.Add(new(Guid.NewGuid(), "Efectivo", null, true, 1, true)); Assert.False(plan.PuedeEditarMedios);
        await plan.ReactivarCuentaCommand.ExecuteAsync("1.1"); await plan.DesactivarCuentaCommand.ExecuteAsync("1.1");
        var periodo = new PeriodoContableViewModel(mediator, sesion, nav, FechaFija.Defecto); await periodo.CargaActual;
        await periodo.CerrarPeriodoCommand.ExecuteAsync(null); Assert.Null(nav.CurrentModalViewModel);
        await mediator.DidNotReceive().Send(Arg.Any<RegistrarAsientoManual>(), Arg.Any<CancellationToken>());
        await mediator.DidNotReceive().Send(Arg.Any<ReactivarCuentaContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistroManual_Exitoso_NoVuelveAGuardarElMismoFormulario()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<RegistrarAsientoManual>(), Arg.Any<CancellationToken>()).Returns(Resultado<int>.Exitoso(123));
        var vm = new AsientoManualViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto) { Detalle = "Ajuste" }; await vm.CargaActual;
        vm.Lineas[0].AccountCode = "1.1"; vm.Lineas[0].Debit = 10m; vm.Lineas[1].AccountCode = "2.1"; vm.Lineas[1].Credit = 10m;
        await vm.RegistrarCommand.ExecuteAsync(null); await vm.RegistrarCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Any<RegistrarAsientoManual>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reverso_GuardadoConFalloDeConsulta_NoRepiteNiPermiteExportarDatosViejos()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var linea = new LineaDiarioDto(new(2026, 10, 3), 15, "Diario", "Ajuste", "1.1", "Activo", 10m, 0m, Guid.NewGuid());
        mediator.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([linea]));
        mediator.Send(Arg.Any<ReversarAsiento>(), Arg.Any<CancellationToken>()).Returns(Resultado<int>.Exitoso(16));
        var vm = new LibroDiarioViewModel(mediator, ContabilidadFase8Datos.Sesion(), Substitute.For<SICAFIN.Application.Reporting.IServicioReportes>(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.Seleccionada = linea; vm.MotivoReverso = "Corrección"; await vm.ReversarCommand.ExecuteAsync(null);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel); vm.MotivoReverso = "Otro motivo";
        mediator.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<Resultado<IReadOnlyList<LineaDiarioDto>>>(new InvalidOperationException("Consulta fallida")));
        await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy); await ContabilidadFase8Datos.Confirmar(dialogo, () => vm.IsBusy);
        await mediator.Received(1).Send(Arg.Is<ReversarAsiento>(c => c.AsientoId == linea.AsientoId && c.Motivo == "Corrección"), Arg.Any<CancellationToken>());
        Assert.True(vm.ConsultaFallida); Assert.False(vm.ReversarCommand.CanExecute(null)); Assert.False(vm.ExportarPdfCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Reverso_OperacionOYaReversado_NoOfreceAccion(bool manual, bool reversado)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var linea = new LineaDiarioDto(new(2026, 10, 3), 15, "Diario", "Ajuste", "1.1", "Activo", 10m, 0m, Guid.NewGuid(), manual, reversado);
        mediator.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([linea]));
        var vm = new LibroDiarioViewModel(mediator, ContabilidadFase8Datos.Sesion(), Substitute.For<SICAFIN.Application.Reporting.IServicioReportes>(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.Seleccionada = linea; vm.MotivoReverso = "Corrección"; Assert.False(vm.ReversarCommand.CanExecute(null));
        await vm.ReversarCommand.ExecuteAsync(null); Assert.Null(nav.CurrentModalViewModel);
    }

    [Fact]
    public async Task NavegarEntreHistorialYRegistro_ConservaAgenciaSeleccionada()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var matriz = ContabilidadFase8Datos.Agencia(); var agencia = ContabilidadFase8Datos.Agencia(nombre: "Agencia B");
        ContabilidadFase8Datos.Preparar(mediator, matriz, agencia);
        var historial = new CierresContablesViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav); await historial.CargaActual;
        historial.SucursalId = agencia.Id; await historial.CargaActual;
        string? ruta = null; object? parametro = null; nav.NavegacionSolicitada += (r, p) => { ruta = r; parametro = p; };
        historial.RegistrarCommand.Execute(null); Assert.Equal("PeriodoContable", ruta); Assert.Equal(agencia.Id, parametro);
        var periodo = new PeriodoContableViewModel(mediator, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); await periodo.CargaActual;
        periodo.SucursalId = agencia.Id; periodo.VerHistorialCommand.Execute(null);
        Assert.Equal("CierresContables", ruta); Assert.Equal(agencia.Id, parametro);
    }
}
