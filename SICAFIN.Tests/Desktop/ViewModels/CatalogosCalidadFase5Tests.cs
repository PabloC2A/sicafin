using CommunityToolkit.Mvvm.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Configuracion.Productos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CatalogosCalidadFase5Tests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Configuracion_GuardadoAnteriorNoCierraOtroEditorNiPublicaErrores(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(m, AdministracionFase5Datos.Sesion(), nav, FechaFija.Defecto, new DialogService(m, nav)); await vm.CargaActual;
        var config = new ConfiguracionDto(Guid.NewGuid(), "DIAS_GRACIA_MORA", "10", null, true);
        vm.EditarConfiguracionCommand.Execute(new ConfiguracionPresentacion(config, "Días de gracia", "10"));
        vm.ValorConfiguracion = "30";
        var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ActualizarConfiguracion>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        var anterior = nav.MensajeNotificacion;
        var guardar = vm.ConfirmarConfiguracionCommand.ExecuteAsync(null);
        nav.CloseModal(); vm.EditarConfiguracionCommand.Execute(new ConfiguracionPresentacion(config, "Días de gracia", "10"));
        var segundo = nav.CurrentModalViewModel; vm.ValorConfiguracion = "60";
        if (excepcion) respuesta.SetException(new InvalidOperationException("fallo tardío"));
        else respuesta.SetResult(Resultado<Guid>.Exitoso(config.Id));
        await guardar;
        Assert.Same(segundo, nav.CurrentModalViewModel); Assert.Equal("60", vm.ValorConfiguracion); Assert.Equal(anterior, nav.MensajeNotificacion);
    }

    [Fact]
    public void CierreExternoDePropiedadServicio_RetiraSuValorSecreto()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(m, AdministracionFase5Datos.Sesion(), nav, FechaFija.Defecto, new DialogService(m, nav));
        vm.AbrirPropiedadServicioCommand.Execute(new ServicioExternoDto(Guid.NewGuid(), "Correo institucional", "Correo", "smtp.institucion.local", null, true, []));
        vm.ClavePropiedadServicio = "password"; vm.PropiedadServicioSecreta = true; vm.ValorPropiedadServicio = "ValorSoloEnMemoria1!";
        nav.CloseModal();
        Assert.Empty(vm.ValorPropiedadServicio); Assert.Empty(vm.ClavePropiedadServicio); Assert.False(vm.PropiedadServicioSecreta);
    }

    [Fact]
    public async Task ConfirmacionCompartida_SoloSeEjecutaUnaVez()
    {
        var veces = 0;
        var comando = ConfirmacionVigente.Crear(AdministracionFase5Datos.Sesion(), _ => { veces++; return Task.CompletedTask; }, () => true, CancellationToken.None);
        await comando.ExecuteAsync(null); await comando.ExecuteAsync(null);
        Assert.Equal(1, veces);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dialogos_SeDesuscribenDeLaConfirmacionAlCerrar(bool personal)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var padre = new ConfiguracionCatalogosViewModel(m, AdministracionFase5Datos.Sesion(), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        var confirmar = new RelayCommand(() => { });
        var cancelar = new RelayCommand(() => { });
        ViewModelBase dialogo;
        IRelayCommand validado;
        if (personal)
        {
            var persona = new SICAFIN.Desktop.ViewModels.Personal.PersonalViewModel(m, AdministracionFase5Datos.Sesion(), nav, Substitute.For<IDialogService>());
            var formulario = new SICAFIN.Desktop.ViewModels.Personal.PersonalDialogViewModel(persona, "Nuevo integrante", "", confirmar, cancelar);
            dialogo = formulario; validado = formulario.ConfirmarFechasCommand;
        }
        else
        {
            var formulario = new CatalogoDialogViewModel(padre, "Nuevo medio", "", ModoDialogoCatalogo.Medio, confirmar, cancelar);
            dialogo = formulario; validado = formulario.ConfirmarFechasCommand;
        }
        var avisos = 0; validado.CanExecuteChanged += (_, _) => avisos++;
        confirmar.NotifyCanExecuteChanged(); Assert.Equal(1, avisos);
        dialogo.Desactivar(); confirmar.NotifyCanExecuteChanged(); Assert.Equal(1, avisos);
        dialogo.Activar(); dialogo.Activar(); confirmar.NotifyCanExecuteChanged(); Assert.Equal(2, avisos);
        dialogo.Desactivar();
    }

    [Fact]
    public async Task QuitarCargo_ConfirmaDesdeElDrawerYRetiraUnaSolaAsociacion()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var cargo = new CargoDto(Guid.NewGuid(), "Mantenimiento mensual", 1m, "Ahorro", "Mensual", false, null, true);
        m.Send(Arg.Any<ListarCargos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CargoDto>>.Exitoso([cargo]));
        m.Send(Arg.Any<QuitarCargoDeProductoAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(cargo.Id));
        var producto = new ProductoAhorroDto(Guid.NewGuid(), "Ahorro familiar", null, "Vista", 1m, 0m, null, false, CargoIds: [cargo.Id]);
        var recargas = 0;
        var vm = new CargosProductoAhorroViewModel(m, AdministracionFase5Datos.Sesion(), nav, producto, _ => { recargas++; return Task.CompletedTask; });
        nav.ShowModal(vm); await vm.CargaActual;
        vm.QuitarCargoCommand.Execute(cargo);
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        confirmacion.ConfirmCommand.Execute(null);
        Assert.Empty(vm.CargosAsociados); Assert.Same(vm, nav.CurrentModalViewModel); Assert.Equal(1, recargas);
        await m.Received(1).Send(Arg.Is<QuitarCargoDeProductoAhorro>(c => c.ProductoId == producto.Id && c.CargoId == cargo.Id), Arg.Any<CancellationToken>());
    }
}
