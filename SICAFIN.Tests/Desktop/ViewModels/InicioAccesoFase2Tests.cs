using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.Views.Inicio;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class InicioAccesoFase2Tests
{
    [Fact]
    public async Task SesionDeCaja_CargaSoloSuTurnoYNoAbreDestinosDenegados()
    {
        using var nav = new NavigationStore();
        var m = InicioFinancieroViewModelTests.Mediador();
        var sesion = CreditoFase7Datos.Sesion(Permisos.AhorrosOperar);
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, sesion);
        try
        {
            await vm.CargaActual;
            Assert.True(vm.VerTurno);
            Assert.False(vm.VerPeriodo);
            await m.Received(1).Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>());
            Assert.Single(m.ReceivedCalls());
            var rutas = new List<string>();
            nav.NavegacionSolicitada += (ruta, _) => rutas.Add(ruta);
            vm.IrSolicitudCommand.Execute(null);
            vm.IrCarteraCommand.Execute(null);
            vm.IrPadronCommand.Execute(null);
            vm.IrVentanillaCommand.Execute(null);
            Assert.Equal(Rutas.TurnoCaja, Assert.Single(rutas));
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task RevocarPermiso_EliminaDatosYDescartaRankingEnCurso()
    {
        using var nav = new NavigationStore();
        var m = InicioFinancieroViewModelTests.Mediador();
        var sesion = CreditoFase7Datos.Sesion(Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros);
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, sesion);
        vm.Activar();
        try
        {
            await vm.CargaActual;
            Assert.Equal("$150.00", vm.Complementarios.AhorroTotal);
            Assert.NotEmpty(vm.Complementarios.MayoresAhorros);
            var ranking = new TaskCompletionSource<Resultado<IReadOnlyList<MayorAhorroInicioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
            m.Send(Arg.Any<ListarMayoresAhorrosInicio>(), Arg.Any<CancellationToken>()).Returns(ranking.Task);
            var recarga = vm.RecargarCommand.ExecuteAsync(null);
            sesion.Iniciar(sesion.Sesion! with { Permisos = [Permisos.ReportesVer] });
            Assert.Equal("—", vm.Complementarios.AhorroTotal);
            Assert.Empty(vm.Complementarios.MayoresAhorros);
            Assert.Empty(vm.BloquesVisibles);
            Assert.False(vm.IsBusy);
            ranking.SetResult(Resultado<IReadOnlyList<MayorAhorroInicioDto>>.Exitoso(InicioFinancieroViewModelTests.Ranking()));
            await recarga;
            Assert.Empty(vm.Complementarios.MayoresAhorros);
            Assert.False(vm.IsBusy);
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task FalloDeCartera_ConservaTurnoYReintentaSoloCartera()
    {
        using var nav = new NavigationStore();
        var m = InicioFinancieroViewModelTests.Mediador();
        m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Resultado<IReadOnlyList<FilaCarteraDto>>>(new InvalidOperationException("Falló cartera")));
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto,
            CreditoFase7Datos.Sesion(Permisos.CreditosConsultar, Permisos.AhorrosOperar));
        try
        {
            await vm.CargaActual;
            Assert.True(vm.VerTurno);
            Assert.False(vm.VerMora);
            Assert.Equal(BloqueInicio.Mora, Assert.Single(vm.ErroresBloques).Bloque);
            m.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
                .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
            await vm.ReintentarBloqueCommand.ExecuteAsync(BloqueInicio.Mora);
            Assert.Empty(vm.ErroresBloques);
            Assert.True(vm.VerMora);
            await m.Received(1).Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>());
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task FalloDeTurno_AlReintentarRecuperaSuProyeccion()
    {
        using var nav = new NavigationStore();
        var mediador = InicioFinancieroViewModelTests.Mediador();
        var turno = new TurnoCajaDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FechaFija.Defecto.Hoy.ToDateTime(TimeOnly.MinValue), "camila.mendoza", 100m, 125m,
            "Abierto", null, null, null, null, []);
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<TurnoCajaDto?>.Fallido(DomainError.Conflict("No se pudo consultar el turno.")),
            Resultado<TurnoCajaDto?>.Exitoso(turno));
        mediador.Send(Arg.Any<ObtenerHistorialProyeccionInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FlujoDiarioInicioDto>>.Exitoso([]));
        var vm = new InicioViewModel(mediador, nav, FechaFija.Defecto, CreditoFase7Datos.Sesion(Permisos.AhorrosOperar));
        try
        {
            await vm.CargaActual;
            Assert.Equal(BloqueInicio.Turno, Assert.Single(vm.ErroresBloques).Bloque);
            Assert.False(vm.VerProyeccion);
            await mediador.DidNotReceive().Send(Arg.Any<ObtenerHistorialProyeccionInicio>(), Arg.Any<CancellationToken>());

            await vm.ReintentarBloqueCommand.ExecuteAsync(BloqueInicio.Turno);

            Assert.Empty(vm.ErroresBloques);
            Assert.True(vm.VerProyeccion);
            Assert.Equal("$125.00", vm.Complementarios.SaldoBaseProyeccion);
            await mediador.Received(1).Send(new ObtenerHistorialProyeccionInicio(turno.Id), Arg.Any<CancellationToken>());
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public Task PadronDeSoloLectura_OcultaYBloqueaRegistrarSocio()
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            using var nav = new NavigationStore();
            var m = InicioFinancieroViewModelTests.Mediador();
            var sesion = CreditoFase7Datos.Sesion(Permisos.ClientesConsultar);
            var vm = new SICAFIN.Desktop.ViewModels.Socios.SociosListViewModel(m, sesion, nav);
            vm.Activar();
            await vm.CargaActual;
            var vista = new SICAFIN.Desktop.Views.Socios.SociosListView { DataContext = vm };
            var ventana = new Window { Width = 900, Height = 700, Content = vista };
            var rutas = new List<string>();
            nav.NavegacionSolicitada += (ruta, _) => rutas.Add(ruta);
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var boton = vista.GetVisualDescendants().OfType<PageHeader>().Single().FindControl<Button>("PrimaryButton")!;
                Assert.False(boton.IsEffectivelyVisible);
                vm.NuevoSocioCommand.Execute(null);
                Assert.Empty(rutas);
                sesion.Iniciar(sesion.Sesion! with { Permisos = [Permisos.ClientesConsultar, Permisos.ClientesCrear] });
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsEffectivelyVisible);
                vm.NuevoSocioCommand.Execute(null);
                Assert.Equal(Rutas.RegistrarSocio, Assert.Single(rutas));
            }
            finally
            {
                ventana.Close();
                vm.Desactivar();
            }
        });

    [Fact]
    public Task RolDeCaja_OcultaEnLaVistaIndicadoresYEntradasRestringidas()
        => HeadlessAvalonia.EjecutarAsync(async () =>
        {
            using var nav = new NavigationStore();
            var sesion = CreditoFase7Datos.Sesion(Permisos.AhorrosOperar);
            using var shell = InicioShellCalidadFase12Datos.Shell(InicioFinancieroViewModelTests.Mediador(), nav, sesion);
            var vm = Assert.IsType<InicioViewModel>(shell.CurrentViewModel);
            await vm.CargaActual;
            var inicio = new InicioView { DataContext = vm };
            var header = new Header { DataContext = shell };
            var window = new Window { Width = 1050, Height = 800, Content = new StackPanel { Children = { header, inicio } } };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(inicio.FindControl<Control>("CajaGrid")!.IsEffectivelyVisible);
                Assert.False(inicio.FindControl<Control>("AnalisisGrid")!.IsEffectivelyVisible);
                Assert.False(inicio.FindControl<Control>("MoraPanel")!.IsEffectivelyVisible);
                var botones = header.GetVisualDescendants().OfType<Button>().ToArray();
                var institucion = Assert.Single(botones, b => AutomationProperties.GetName(b) == "Institución");
                Assert.True(institucion.IsEffectivelyVisible);
                var opciones = Assert.IsType<MenuFlyout>(institucion.Flyout).Items.OfType<MenuItem>().ToArray();
                Assert.False(Assert.Single(opciones, m => Equals(m.Header, "Socios")).IsVisible);
                Assert.True(Assert.Single(opciones, m => Equals(m.Header, "Caja")).IsVisible);
                Assert.False(Assert.Single(botones, b => AutomationProperties.GetName(b) == "Administración").IsEffectivelyVisible);
                Assert.False(Assert.Single(botones, b => AutomationProperties.GetName(b) == "Reportes").IsEffectivelyVisible);
            }
            finally { window.Close(); }
        });
}
