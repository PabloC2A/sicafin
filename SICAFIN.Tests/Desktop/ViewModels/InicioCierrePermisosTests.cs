using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Seeds;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class InicioCierrePermisosTests
{
    [Theory]
    [InlineData("Administrador", true, true)]
    [InlineData("Gerente", true, false)]
    [InlineData("Contador", true, false)]
    [InlineData("Cajero", false, false)]
    public async Task RolesIniciales_ConsultanSoloSusBloques_UnaVezPorCarga(string nombre, bool institucional, bool ranking)
    {
        var permisos = SeedRoles.Roles.Single(r => r.Nombre == nombre).Permisos;
        await ComprobarConsultas(permisos, true, true, true, institucional, ranking);
    }

    [Fact]
    public Task RolMixto_SinOperacion_NoConsultaCajaNiIndicadoresInstitucionales()
        => ComprobarConsultas([Permisos.ClientesConsultar, Permisos.ReportesVer], true, false, false, false, false);

    [Fact]
    public Task SoloReportes_NoEnviaConsultasDeInicio()
        => ComprobarConsultas([Permisos.ReportesVer], false, false, false, false, false);

    [Fact]
    public async Task ProyeccionPendiente_PublicaResumenYTurnoAntesDelHistorialAnual()
    {
        var m = InicioFinancieroViewModelTests.Mediador();
        var turno = new TurnoCajaDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FechaFija.Defecto.Hoy.ToDateTime(TimeOnly.MinValue), "camila", 100m, 125m,
            "Abierto", null, null, null, null, []);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        var proyeccion = new TaskCompletionSource<Resultado<IReadOnlyList<FlujoDiarioInicioDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerHistorialProyeccionInicio>(), Arg.Any<CancellationToken>()).Returns(proyeccion.Task);
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto,
            CreditoFase7Datos.Sesion(Permisos.AhorrosOperar, Permisos.InicioInstitucional));
        try
        {
            Assert.Same(turno, vm.TurnoActivo);
            Assert.Equal("$150.00", vm.Complementarios.AhorroTotal);
            Assert.False(vm.IsBusy);
            Assert.True(vm.CargandoProyeccion);
            Assert.True(vm.CargandoFlujo);
            Assert.True(vm.RecargarCommand.CanExecute(null));
            await m.DidNotReceive().Send(Arg.Any<ObtenerFlujoCajaInicio>(), Arg.Any<CancellationToken>());

            proyeccion.SetResult(Resultado<IReadOnlyList<FlujoDiarioInicioDto>>.Exitoso([]));
            await vm.CargaActual;

            Assert.False(vm.CargandoProyeccion);
            Assert.False(vm.CargandoFlujo);
            Assert.Equal("$125.00", vm.Complementarios.SaldoBaseProyeccion);
            await m.Received(1).Send(Arg.Any<ObtenerFlujoCajaInicio>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            vm.Desactivar();
            proyeccion.TrySetCanceled();
        }
    }

    [Theory]
    [InlineData("Socios")]
    [InlineData("Caja")]
    [InlineData("Cobro")]
    public void AtajosDeRolMinimo_NoAbrenDestinosDenegados(string accion) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        using var shell = InicioShellCalidadFase12Datos.Shell(InicioFinancieroViewModelTests.Mediador(), nav,
            CreditoFase7Datos.Sesion(Permisos.ReportesVer));
        var inicial = shell.CurrentViewModel;
        Assert.False(shell.ExecuteShortcut(accion));
        Assert.Same(inicial, shell.CurrentViewModel);
        Assert.False(nav.IsModalOpen);
    });

    private static async Task ComprobarConsultas(string[] permisos, bool socios, bool mora, bool caja, bool institucional, bool ranking)
    {
        var m = InicioFinancieroViewModelTests.Mediador();
        var turno = new TurnoCajaDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            FechaFija.Defecto.Hoy.ToDateTime(TimeOnly.MinValue), "camila.mendoza", 1000m, 1000m,
            "Abierto", null, null, null, null, []);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        m.Send(Arg.Any<ObtenerHistorialProyeccionInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FlujoDiarioInicioDto>>.Exitoso([]));
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(m, nav, FechaFija.Defecto, CreditoFase7Datos.Sesion(permisos));
        try
        {
            await vm.CargaActual;
            Assert.Empty(vm.ErroresBloques);
            List<Type> esperadas = [];
            if (caja) esperadas.AddRange([typeof(ObtenerTurnoDelOperador), typeof(ObtenerHistorialProyeccionInicio)]);
            if (socios) esperadas.Add(typeof(ObtenerAltasSociosInicio));
            if (mora) esperadas.AddRange([typeof(ListarCarteraVencida), typeof(ObtenerVencimientosCreditoInicio)]);
            if (permisos.Contains(Permisos.InicioSupervisionCaja)) esperadas.Add(typeof(ObtenerSupervisionCajaInicio));
            if (institucional) esperadas.AddRange([typeof(ObtenerResumenInicio), typeof(ObtenerFlujoCajaInicio)]);
            if (ranking) esperadas.Add(typeof(ListarMayoresAhorrosInicio));
            var recibidas = m.ReceivedCalls().Select(c => c.GetArguments()[0]!.GetType()).ToArray();
            Assert.Equal(esperadas.Select(t => t.Name).Order(), recibidas.Select(t => t.Name).Order());
            Assert.Equal(esperadas.Count, vm.BloquesVisibles.Count);
            m.ClearReceivedCalls();
            await vm.RecargarCommand.ExecuteAsync(null);
            Assert.Equal(esperadas.Select(t => t.Name).Order(),
                m.ReceivedCalls().Select(c => c.GetArguments()[0]!.GetType().Name).Order());
        }
        finally { vm.Desactivar(); }
    }
}
