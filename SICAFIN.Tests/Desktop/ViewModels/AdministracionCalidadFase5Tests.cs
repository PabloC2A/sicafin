using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Cajas;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.ViewModels.Configuracion.Sucursales;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class AdministracionFase5Datos
{
    public static SesionActual Sesion() => ContabilidadFase8Datos.Sesion(Permisos.CatalogosGestionar, Permisos.AdminUsuarios);
    public static SucursalDto Sucursal(int i = 1) => new(Guid.NewGuid(), $"Agencia {i}", i.ToString(System.Globalization.CultureInfo.InvariantCulture), null, "Loja", "Loja", true, null, true);
    public static void Productos(IMediator m, IReadOnlyList<ProductoCreditoDto>? creditos = null)
    {
        m.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso(creditos ?? []));
        m.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarProductosPendientesDeHabilitar>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoPendienteDto>>.Exitoso([]));
    }
}

public sealed class AdministracionCalidadFase5Tests
{
    private sealed class DialogoPosterior : SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase;
    [Fact]
    public async Task CargaDeSucursalesDelEquipo_AlCambiarSesionNoPublicaNiNotificaCancelacion()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var sesion = AdministracionFase5Datos.Sesion();
        m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([]));
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<SucursalDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var vm = new ConfiguracionCajasViewModel(m, sesion, nav, new DialogService(m, nav));
        sesion.Iniciar(sesion.Sesion! with { });
        respuesta.SetResult(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([AdministracionFase5Datos.Sucursal()]));
        await vm.CargaActual;
        Assert.Empty(vm.Sucursales); Assert.False(nav.HayNotificacionAbierta); Assert.False(vm.Ocupado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sucursales_RecargaTardiaNoPublicaDespuesDeCambiarSesion(bool excepcion)
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
        using var nav = new NavigationStore(); var sesion = AdministracionFase5Datos.Sesion();
        var vm = new SucursalesViewModel(m, sesion, nav, new DialogService(m, nav)); await vm.CargaActual;
        var respuesta = new TaskCompletionSource<Resultado<IReadOnlyList<SucursalDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var carga = vm.RefrescarCommand.ExecuteAsync(null);
        sesion.Iniciar(sesion.Sesion! with { });
        if (excepcion) respuesta.SetException(new InvalidOperationException("fallo tardío"));
        else respuesta.SetResult(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([AdministracionFase5Datos.Sucursal()]));
        await carga;
        Assert.Empty(vm.Sucursales); Assert.False(nav.HayNotificacionAbierta); Assert.False(vm.Ocupado);
    }

    [Theory]
    [InlineData("sucursal")]
    [InlineData("caja")]
    [InlineData("credito")]
    [InlineData("ahorro")]
    [InlineData("aporte")]
    public async Task GuardadoTardio_NoCierraUnModalPosterior(string tipo)
    {
        var m = Substitute.For<IMediator>(); var sesion = AdministracionFase5Datos.Sesion();
        using var nav = new NavigationStore(); var dialogos = new DialogService(m, nav);
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task guardar;
        if (tipo == "sucursal")
        {
            m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([]));
            m.Send(Arg.Any<CrearSucursal>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
            var vm = new SucursalesViewModel(m, sesion, nav, dialogos); await vm.CargaActual;
            vm.AbrirCrearCommand.Execute(null); vm.NuevaNombre = "Agencia El Valle"; vm.NuevaCodigo = "VAL";
            guardar = vm.CrearCommand.ExecuteAsync(null);
        }
        else if (tipo == "caja")
        {
            m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([]));
            m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso([AdministracionFase5Datos.Sucursal()]));
            m.Send(Arg.Any<CrearCaja>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
            var vm = new ConfiguracionCajasViewModel(m, sesion, nav, dialogos); await vm.CargaActual;
            vm.AbrirFormularioCommand.Execute(null); vm.NombreNuevaCaja = "Ventanilla principal";
            guardar = vm.CrearCajaCommand.ExecuteAsync(null);
        }
        else
        {
            AdministracionFase5Datos.Productos(m);
            var vm = new ProductosViewModel(m, sesion, nav, dialogos); await vm.CargaActual;
            if (tipo == "credito")
            {
                m.Send(Arg.Any<CrearProductoCredito>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
                vm.NuevoProductoCreditoCommand.Execute(null); vm.EditorCredito.NuevoCreditoNombre = "Capital de trabajo";
                guardar = vm.EditorCredito.GuardarProductoCreditoCommand.ExecuteAsync(null);
            }
            else if (tipo == "ahorro")
            {
                m.Send(Arg.Any<CrearProductoAhorro>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
                vm.NuevoProductoAhorroCommand.Execute(null); vm.EditorAhorro.NuevoAhorroNombre = "Ahorro familiar";
                guardar = vm.EditorAhorro.GuardarProductoAhorroCommand.ExecuteAsync(null);
            }
            else
            {
                m.Send(Arg.Any<CrearProductoAporte>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
                vm.NuevoProductoAporteCommand.Execute(null); vm.EditorAporte.NuevoAporteNombre = "Aporte ordinario";
                guardar = vm.EditorAporte.GuardarProductoAporteCommand.ExecuteAsync(null);
            }
        }
        Assert.False(guardar.IsCompleted);
        nav.CloseModal(); var siguiente = new DialogoPosterior(); nav.ShowModal(siguiente);
        respuesta.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await guardar;
        Assert.Same(siguiente, nav.CurrentModalViewModel); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmacionProducto_AnteriorNoDesactivaEnOtraVidaOSesion(bool cambiarSesion)
    {
        var m = Substitute.For<IMediator>(); AdministracionFase5Datos.Productos(m);
        using var nav = new NavigationStore(); var sesion = AdministracionFase5Datos.Sesion();
        var vm = new ProductosViewModel(m, sesion, nav, new DialogService(m, nav)); await vm.CargaActual;
        vm.DesactivarProductoCreditoCommand.Execute(Guid.NewGuid());
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (cambiarSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        confirmacion.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is DesactivarProductoCredito);
    }

    [Fact]
    public async Task RecargaProductos_ConservaPaginasDeOtrasFamiliasYFiltroReinicia()
    {
        var m = Substitute.For<IMediator>();
        var productos = Enumerable.Range(1, 18).Select(i => new ProductoCreditoDto(Guid.NewGuid(), $"Crédito {i}", "Detalle", 15, 3, 500, 20000, 36, true, true, 365)).ToArray();
        AdministracionFase5Datos.Productos(m, productos);
        using var nav = new NavigationStore(); var vm = new ProductosViewModel(m, AdministracionFase5Datos.Sesion(), nav, new DialogService(m, nav)); await vm.CargaActual;
        vm.PaginadorCredito.GoToPageCommand.Execute(2);
        await vm.CargarProductosAhorroCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.PaginadorCredito.CurrentPage);
        await vm.CargarProductosCreditoCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.PaginadorCredito.CurrentPage);
        vm.SearchText = "Crédito 1"; Assert.Equal(1, vm.PaginadorCredito.CurrentPage);
    }

    [Fact]
    public async Task Sucursales_ActualizarConservaPaginaYRecortaSiSeReducenResultados()
    {
        var m = Substitute.For<IMediator>(); var sucursales = Enumerable.Range(1, 18).Select(AdministracionFase5Datos.Sucursal).ToArray();
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso(sucursales));
        using var nav = new NavigationStore(); var vm = new SucursalesViewModel(m, AdministracionFase5Datos.Sesion(), nav, new DialogService(m, nav)); await vm.CargaActual;
        vm.PaginadorSucursales.GoToPageCommand.Execute(3); await vm.RefrescarCommand.ExecuteAsync(null);
        Assert.Equal(3, vm.PaginadorSucursales.CurrentPage);
        m.Send(Arg.Any<ListarSucursales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SucursalDto>>.Exitoso(sucursales.Take(9).ToArray()));
        await vm.RefrescarCommand.ExecuteAsync(null); Assert.Equal(2, vm.PaginadorSucursales.CurrentPage);
    }
}
