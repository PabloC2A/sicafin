using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class BusquedaGlobalPermisosTests
{
    [Theory]
    [InlineData("cerrar", false)]
    [InlineData("cerrar", true)]
    [InlineData("reportes", false)]
    [InlineData("reportes", true)]
    [InlineData("otroUsuario", false)]
    [InlineData("otroUsuario", true)]
    public async Task CambioDeSesion_DescartaResultadosYErroresAnteriores(string cambio, bool excepcion)
    {
        var m = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<ListaPaginada<ClienteDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.ClientesConsultar);
        var vm = new BusquedaGlobalViewModel(m, nav, sesion);
        vm.Activar();
        try
        {
            var carga = vm.BuscarCommand.ExecuteAsync("Camila");
            Assert.True(vm.IsBusy);
            if (cambio == "cerrar") sesion.Cerrar();
            else sesion.Iniciar(sesion.Sesion! with
            {
                UsuarioId = Guid.NewGuid(), Codigo = "diego.salas",
                Permisos = cambio == "reportes" ? [Permisos.ReportesVer] : [Permisos.ClientesConsultar]
            });
            Assert.False(vm.BusquedaEnCurso);
            Assert.Equal(cambio == "otroUsuario" ? 1 : 0, vm.AccesosRapidos.Count);
            if (excepcion) pendiente.SetException(new InvalidOperationException("respuesta de la sesión anterior"));
            else pendiente.SetResult(Resultado<ListaPaginada<ClienteDto>>.Exitoso(new([SociosFase6Datos.Cliente()], 1, 1, 8, 1)));
            await carga;
            Assert.Empty(vm.Resultados);
            Assert.False(vm.HayErrorBusqueda);
            Assert.False(nav.HayNotificacionAbierta);
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task RevocarConsulta_RetiraResultadosYAccesos_YBloqueaUnaAccionAnterior()
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(new([SociosFase6Datos.Cliente()], 1, 1, 8, 1)));
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.ClientesConsultar);
        var vm = new BusquedaGlobalViewModel(m, nav, sesion);
        vm.Activar();
        try
        {
            await vm.BuscarCommand.ExecuteAsync("Camila");
            var anterior = Assert.Single(vm.Resultados, r => r.Grupo == "Socio");
            var rutas = new List<string>();
            nav.NavegacionSolicitada += (ruta, _) => rutas.Add(ruta);
            sesion.Iniciar(sesion.Sesion! with { Permisos = [Permisos.AhorrosOperar] });
            Assert.Empty(vm.Resultados);
            Assert.DoesNotContain(vm.AccesosRapidos, a => a.RouteKey == Rutas.Socios);
            vm.ElegirCommand.Execute(anterior);
            Assert.Empty(rutas);
            vm.ElegirCommand.Execute(vm.AccesosRapidos.Single(a => a.RouteKey == Rutas.TurnoCaja));
            Assert.Equal(Rutas.TurnoCaja, Assert.Single(rutas));
        }
        finally { vm.Desactivar(); }
    }

    [Fact]
    public async Task CerrarBusqueda_DescartaRespuestaTardia_YReabrirRecuperaAccesosVigentes()
    {
        var m = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<ListaPaginada<ClienteDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore();
        var vm = new BusquedaGlobalViewModel(m, nav, CreditoFase7Datos.Sesion(Permisos.ClientesConsultar));
        vm.Activar();
        var carga = vm.BuscarCommand.ExecuteAsync("Camila");
        vm.Desactivar();
        pendiente.SetResult(Resultado<ListaPaginada<ClienteDto>>.Exitoso(new([SociosFase6Datos.Cliente()], 1, 1, 8, 1)));
        await carga;
        Assert.Empty(vm.Resultados);
        Assert.False(vm.BusquedaEnCurso);
        vm.Activar();
        try { Assert.Equal(Rutas.Socios, Assert.Single(vm.AccesosRapidos).RouteKey); }
        finally { vm.Desactivar(); }
    }
}
