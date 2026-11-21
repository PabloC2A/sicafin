using CommunityToolkit.Mvvm.Input;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class SociosFase6Datos
{
    public static ClienteDto Cliente(string nombres = "Lucía", string estado = "Activo") => new(
        Guid.NewGuid(), "CLI-01-000042", "1710034065", "Cédula", nombres, "Santillán Torres", nombres + " Santillán Torres",
        new DateOnly(1990, 5, 12), "Femenino", estado, "Av. Universitaria", null, "Loja", "Loja", null,
        "lucia.santillan@correo.local", "0994628731", Guid.NewGuid(), null, new DateOnly(2026, 1, 5), null,
        null, null, null, null, null, null, null, null, [], [], [], [], DateTime.UtcNow);

    public static SesionActual Sesion() => ContabilidadFase8Datos.Sesion(Permisos.ClientesConsultar, Permisos.ClientesEditar, Permisos.ClientesAprobar, Permisos.ClientesCerrar);

    public static void Preparar(IMediator m, ClienteDto socio)
    {
        m.Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>()).Returns(Resultado<ClienteDto>.Exitoso(socio));
        m.Send(Arg.Any<ListarCargosCliente>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CargoClienteDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCreditos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([]));
    }
}

public sealed class SociosCalidadFase6Tests
{
    [Fact]
    public async Task Selector_ErrorDePaginaConservaContextoYRecargaLaPaginaSolicitada()
    {
        var m = Substitute.For<IMediator>();
        var socio = SociosFase6Datos.Cliente();
        var operativo = new SocioOperativoDto(socio.Id, socio.NumeroCliente, socio.NumeroDocumento, socio.NombreCompleto, socio.Estado);
        var pendiente = new TaskCompletionSource<Resultado<ListaPaginada<SocioOperativoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var llamadasPaginaDos = 0;
        m.Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var consulta = call.Arg<BuscarSociosOperativos>();
            if (consulta.Pagina == 1)
                return Task.FromResult(Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(new([operativo], 7, 1, 6, 2)));
            if (++llamadasPaginaDos == 1) return pendiente.Task;
            return Task.FromResult(Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(new([operativo], 7, 2, 6, 2)));
        });
        using var nav = new NavigationStore();
        var vm = new SocioSelectorDialogViewModel(m, nav, _ => { });
        await vm.CargaActual;
        vm.NextPageCommand.Execute(null);
        Assert.True(vm.IsBusy);
        Assert.Equal(1, vm.CurrentPage);
        Assert.Equal(1, vm.ShowingFrom);
        Assert.Single(vm.DisplayedItems);
        pendiente.SetResult(Resultado<ListaPaginada<SocioOperativoDto>>.Fallido(DomainError.Invalid("Error de consulta")));
        await vm.CargaActual;
        Assert.Equal(1, vm.CurrentPage);
        Assert.Equal("Error de consulta", vm.ErrorMessage);
        Assert.Single(vm.DisplayedItems);
        await vm.CargarCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.CurrentPage);
        Assert.Equal(7, vm.ShowingFrom);
        Assert.Empty(vm.ErrorMessage);
    }

    [Fact]
    public async Task VolverALaMismaFicha_NoRestauraLaPestanaDeUnaConsultaAnterior()
    {
        var m = Substitute.For<IMediator>(); var socio = SociosFase6Datos.Cliente(); SociosFase6Datos.Preparar(m, socio);
        var pendiente = new TaskCompletionSource<Resultado<ClienteDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ConsultarCliente>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task, Task.FromResult(Resultado<ClienteDto>.Exitoso(socio)));
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.CargarDesdeContexto(new(socio.Id, 3)); var anterior = vm.CargaActual;
        vm.CargarDesdeContexto(new(socio.Id, 1)); await vm.CargaActual;
        pendiente.SetResult(Resultado<ClienteDto>.Exitoso(socio)); await anterior;
        Assert.Equal(1, vm.SelectedTabIndex);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsultaAuxiliarRechazada_NoAbreEditorVacioYMuestraElMotivo(bool oficial)
    {
        var m = Substitute.For<IMediator>(); var socio = SociosFase6Datos.Cliente(); SociosFase6Datos.Preparar(m, socio);
        var error = DomainError.BusinessRule("Consulta temporalmente no disponible.");
        m.Send(Arg.Any<SICAFIN.Application.Personal.Consultas.ListarPersonal>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SICAFIN.Application.Personal.Dtos.PersonalDto>>.Fallido(error));
        m.Send(Arg.Any<SICAFIN.Application.Catalogos.Consultas.ListarCargos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SICAFIN.Application.Catalogos.Dtos.CargoDto>>.Fallido(error));
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(socio.Id); await vm.CargaActual;
        if (oficial) await vm.AbrirAsignarOficialCommand.ExecuteAsync(null);
        else await vm.AbrirAplicarCargoCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel); Assert.Contains("temporalmente", nav.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CambiarSocio_CierraElFormularioYRechazaSuConfirmacionEncolada()
    {
        var m = Substitute.For<IMediator>(); var primero = SociosFase6Datos.Cliente(); SociosFase6Datos.Preparar(m, primero);
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(primero.Id); await vm.CargaActual;
        vm.AbrirFamiliarCommand.Execute(null); vm.DlgFamNombres = "Cecilia";
        var dialogo = Assert.IsType<SocioDialogViewModel>(nav.CurrentModalViewModel);
        var segundo = SociosFase6Datos.Cliente("Diego"); SociosFase6Datos.Preparar(m, segundo);
        vm.Cargar(segundo.Id); await vm.CargaActual;
        Assert.Null(nav.CurrentModalViewModel); Assert.False(dialogo.ConfirmarFechasCommand.CanExecute(null));
        dialogo.ConfirmarFechasCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AgregarFamiliar);
    }

    [Fact]
    public async Task Selector_CerrarDuranteLaCargaNoPublicaNiEjecutaUnaSeleccionAntigua()
    {
        var m = Substitute.For<IMediator>(); var cliente = SociosFase6Datos.Cliente();
        var socio = new SocioOperativoDto(cliente.Id, cliente.NumeroCliente, cliente.NumeroDocumento, cliente.NombreCompleto, cliente.Estado);
        var pendiente = new TaskCompletionSource<Resultado<ListaPaginada<SocioOperativoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var seleccionados = 0;
        var vm = new SocioSelectorDialogViewModel(m, nav, _ => seleccionados++); nav.ShowModal(vm);
        vm.SelectedSocio = socio; nav.CloseModal();
        pendiente.SetResult(Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(new([socio], 1, 1, 6, 1))); await vm.CargaActual;
        Assert.Empty(vm.DisplayedItems); Assert.False(vm.SeleccionarCommand.CanExecute(socio));
        vm.SeleccionarCommand.Execute(socio); Assert.Equal(0, seleccionados);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ficha_RespuestaDeOtroSocioNoSustituyeLaIdentidadActual(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); var primero = SociosFase6Datos.Cliente(); var segundo = SociosFase6Datos.Cliente("Diego");
        SociosFase6Datos.Preparar(m, segundo);
        var pendiente = new TaskCompletionSource<Resultado<ClienteDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        m.Send(Arg.Is<ConsultarCliente>(q => q.ClienteId == primero.Id), Arg.Any<CancellationToken>()).Returns(info => { token = info.Arg<CancellationToken>(); return pendiente.Task; });
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(primero.Id); var anterior = vm.CargaActual;
        vm.Cargar(segundo.Id); await vm.CargaActual;
        Assert.True(token.IsCancellationRequested);
        if (excepcion) pendiente.SetException(new InvalidOperationException("fallo tardío"));
        else pendiente.SetResult(Resultado<ClienteDto>.Exitoso(primero));
        await anterior;
        Assert.Equal(segundo.Id, vm.Detalle?.Id); Assert.False(vm.HayErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task Ficha_CargaSecundariaAnteriorNoContinuaConCuentasDelSocioNuevo()
    {
        var m = Substitute.For<IMediator>(); var primero = SociosFase6Datos.Cliente(); var segundo = SociosFase6Datos.Cliente("Diego");
        SociosFase6Datos.Preparar(m, primero);
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CargoClienteDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Is<ListarCargosCliente>(q => q.ClienteId == primero.Id), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(primero.Id); var anterior = vm.CargaActual;
        SociosFase6Datos.Preparar(m, segundo);
        vm.Cargar(segundo.Id); await vm.CargaActual;
        pendiente.SetResult(Resultado<IReadOnlyList<CargoClienteDto>>.Exitoso([])); await anterior;
        Assert.Equal(segundo.Id, vm.Detalle?.Id);
        await m.DidNotReceive().Send(Arg.Is<ListarCuentasAhorro>(q => q.ClienteId == primero.Id), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("aprobar")]
    [InlineData("suspender")]
    [InlineData("cerrar")]
    public async Task ConfirmacionDeOtraFicha_NoEnviaNingunaMutacion(string accion)
    {
        var m = Substitute.For<IMediator>(); var primero = SociosFase6Datos.Cliente(estado: accion == "aprobar" ? "Pendiente" : "Activo");
        SociosFase6Datos.Preparar(m, primero);
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(primero.Id); await vm.CargaActual;
        if (accion == "aprobar") await vm.AprobarCommand.ExecuteAsync(null);
        else if (accion == "suspender") vm.SuspenderCommand.Execute(null);
        else vm.CerrarCommand.Execute(null);
        var confirmar = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        var segundo = SociosFase6Datos.Cliente("Diego"); SociosFase6Datos.Preparar(m, segundo);
        vm.Cargar(segundo.Id); await vm.CargaActual;
        confirmar.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AprobarCliente or SuspenderCliente or CerrarCliente);
    }

    [Fact]
    public async Task Familiar_GuardadoTardioNoCierraElEditorPosterior()
    {
        var m = Substitute.For<IMediator>(); var socio = SociosFase6Datos.Cliente(); SociosFase6Datos.Preparar(m, socio);
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<AgregarFamiliar>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(socio.Id); await vm.CargaActual;
        vm.AbrirFamiliarCommand.Execute(null); vm.DlgFamNombres = "Cecilia";
        var guardar = vm.ConfirmarFamiliarCommand.ExecuteAsync(null);
        nav.CloseModal(); vm.AbrirDireccionCommand.Execute(null); var siguiente = nav.CurrentModalViewModel;
        pendiente.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await guardar;
        Assert.Same(siguiente, nav.CurrentModalViewModel); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task Edicion_ConsultaAnteriorNoCargaCamposDeOtraIdentidad()
    {
        var m = Substitute.For<IMediator>(); var primero = SociosFase6Datos.Cliente(); var segundo = SociosFase6Datos.Cliente("Diego");
        SociosFase6Datos.Preparar(m, segundo);
        var pendiente = new TaskCompletionSource<Resultado<ClienteDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Is<ConsultarCliente>(q => q.ClienteId == primero.Id), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = new SocioEditarViewModel(m, SociosFase6Datos.Sesion(), nav);
        vm.Cargar(primero.Id); var anterior = vm.CargaActual;
        vm.Cargar(segundo.Id); await vm.CargaActual;
        pendiente.SetResult(Resultado<ClienteDto>.Exitoso(primero)); await anterior;
        Assert.Equal(segundo.Id, vm.SocioId); Assert.Equal("Diego", vm.Nombres);
    }

    [Fact]
    public async Task Ficha_SalirEnmascaraDatosYUnaRecargaDelMismoSocioSigueFuncionando()
    {
        var m = Substitute.For<IMediator>(); var socio = SociosFase6Datos.Cliente(); SociosFase6Datos.Preparar(m, socio);
        using var nav = new NavigationStore(); var vm = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        vm.Cargar(socio.Id); await vm.CargaActual; vm.MostrarDatosSensibles = true;
        vm.Desactivar(); Assert.False(vm.MostrarDatosSensibles);
        vm.Activar(); vm.Cargar(socio.Id); await vm.CargaActual;
        Assert.Equal(socio.Id, vm.Detalle?.Id); Assert.False(vm.HayErrorConsulta);
    }

    [Fact]
    public void Dialogo_SeDesuscribeSinDuplicarElAvisoAlReactivar()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var padre = new SocioFichaViewModel(m, SociosFase6Datos.Sesion(), nav, new DialogService(m, nav));
        var comando = new RelayCommand(() => { });
        var dialogo = new SocioDialogViewModel(padre, "Familiar", "", ModoDialogoSocio.Familiar, comando, comando);
        var avisos = 0; dialogo.ConfirmarFechasCommand.CanExecuteChanged += (_, _) => avisos++;
        comando.NotifyCanExecuteChanged(); Assert.Equal(1, avisos);
        dialogo.Desactivar(); comando.NotifyCanExecuteChanged(); Assert.Equal(1, avisos);
        dialogo.Activar(); dialogo.Activar(); comando.NotifyCanExecuteChanged(); Assert.Equal(2, avisos);
        dialogo.Desactivar();
    }
}
