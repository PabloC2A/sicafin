using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop;

public sealed class SocioEdicionUiTests
{
    [Fact]
    public void DialogoSocio_BloqueaConfirmacionConFechaInvalidaYConservaComandoOriginal()
    {
        using var nav = new NavigationStore();
        var ficha = new SocioFichaViewModel(Substitute.For<IMediator>(), new SesionActual(), nav, Substitute.For<IDialogService>());
        var ejecutado = false;
        var confirmar = new CommunityToolkit.Mvvm.Input.RelayCommand(() => ejecutado = true);
        var dialogo = new SocioDialogViewModel(ficha, "Familiar", "", ModoDialogoSocio.Familiar, confirmar, confirmar);
        dialogo.FechaFamiliarInvalida = true;
        Assert.False(dialogo.ConfirmarFechasCommand.CanExecute(null));
        dialogo.FechaFamiliarInvalida = false;
        Assert.True(dialogo.ConfirmarFechasCommand.CanExecute(null));
        dialogo.ConfirmarFechasCommand.Execute(null);
        Assert.True(ejecutado);
    }
    [Fact]
    public async Task EditarFamiliarConservaIdYTraduceParentescoDelFormulario()
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", Guid.NewGuid(), new DateOnly(2026,10,5), "operador");
        var familiar = cliente.AgregarFamiliar("Ana", Parentesco.ReferenciaPersonal);
        var med = Substitute.For<IMediator>(); var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "operador", "Operador", Guid.NewGuid(), "Administrador", [SICAFIN.Domain.Seguridad.Permisos.ClientesEditar], DateTime.UtcNow));
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(med,sesion,nav,Substitute.For<IDialogService>()) { Detalle=ClienteMapper.ADto(cliente) };
        vm.EditarFamiliarCommand.Execute(vm.Detalle.Familiares.Single());
        Assert.Equal("Referencia", vm.DlgFamParentesco);
        vm.DlgFamNombres="María";
        med.Send(Arg.Any<ActualizarFamiliar>(),Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Prueba")));
        await vm.ConfirmarFamiliarCommand.ExecuteAsync(null);
        await med.Received(1).Send(Arg.Is<ActualizarFamiliar>(c=>c.FamiliarId==familiar.Id && c.Nombres=="María" && c.Parentesco=="ReferenciaPersonal"),Arg.Any<CancellationToken>());
        await med.DidNotReceive().Send(Arg.Any<AgregarFamiliar>(),Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GuardarEdicion_EnviaActualizarEnLugarDeAgregar(bool direccion)
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez",
            Guid.NewGuid(), new DateOnly(2026, 10, 5), "operador", new Direccion("Calle Uno", null, "Loja", "Loja"));
        var mediator = Substitute.For<IMediator>(); var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "operador", "Operador", Guid.NewGuid(), "Administrador",
            [SICAFIN.Domain.Seguridad.Permisos.ClientesEditar], DateTime.UtcNow));
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(mediator, sesion, nav, Substitute.For<IDialogService>()) { Detalle = ClienteMapper.ADto(cliente) };
        if (direccion)
        {
            var dato = vm.Detalle.Direcciones.Single(); vm.EditarDireccionCommand.Execute(dato);
            Assert.Equal(dato.Calle, vm.DlgDirCalle); vm.DlgDirCalle = "Calle Dos";
            mediator.Send(Arg.Any<ActualizarDireccion>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Validación simulada")));
            await vm.ConfirmarDireccionCommand.ExecuteAsync(null);
            await mediator.Received(1).Send(Arg.Is<ActualizarDireccion>(c => c.DireccionId == dato.Id && c.Calle == "Calle Dos"), Arg.Any<CancellationToken>());
        }
        else
        {
            var dato = vm.Detalle.Identificadores.Single(); vm.EditarIdentificadorCommand.Execute(dato);
            Assert.Equal("Cédula", vm.DlgIdTipo); vm.DlgIdNumero = "1701234567";
            mediator.Send(Arg.Any<ActualizarIdentificador>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Validación simulada")));
            await vm.ConfirmarIdentificadorCommand.ExecuteAsync(null);
            await mediator.Received(1).Send(Arg.Is<ActualizarIdentificador>(c => c.IdentificadorId == dato.Id && c.TipoDocumento == "Cedula" && c.Numero == "1701234567"), Arg.Any<CancellationToken>());
        }
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().Any(a => a is AgregarDireccion or AgregarIdentificador));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DomicilioAnterior_SePresentaUnaVezYSeEditaEnModal(bool referenciaExistente)
    {
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez",
            Guid.NewGuid(), new DateOnly(2026,10,5), "operador", new Direccion("Av. Loja", null, "Loja", "Loja"));
        var dto = ClienteMapper.ADto(cliente);
        var direccion = dto.Direcciones.Single() with { Tipo = "Referencia" };
        var session = new SesionActual();
        session.Iniciar(new SesionDto(Guid.NewGuid(),"operador","Operador",Guid.NewGuid(),"Administrador",
            [SICAFIN.Domain.Seguridad.Permisos.ClientesEditar],DateTime.UtcNow));
        using var nav = new NavigationStore();
        var dialogs = Substitute.For<IDialogService>();
        var vm = new SocioFichaViewModel(Substitute.For<IMediator>(),session,nav,dialogs)
        { Detalle = dto with { Direcciones = referenciaExistente ? [direccion] : [] } };
        var domicilio = Assert.Single(vm.DireccionesFicha);
        Assert.Equal("Domicilio",domicilio.Tipo);
        Assert.Equal(referenciaExistente ? direccion.Id : Guid.Empty,domicilio.Id);
        vm.EditarDireccionCommand.Execute(domicilio);
        Assert.Equal("Av. Loja",vm.DlgDirCalle);
        Assert.Equal("Domicilio",vm.DlgDirTipo);
        Assert.Contains(dialogs.ReceivedCalls(),c=>c.GetMethodInfo().Name=="MostrarDialogoSocio");
        vm.AbrirDireccionCommand.Execute(null);
        Assert.Null(vm.DlgDirCalle);
        Assert.Equal("Referencia",vm.DlgDirTipo);
    }

    [Fact]
    public async Task Historial_OchoPorPagina_TodoSinPaginacion_YLimpiarRestauraPagina()
    {
        var cliente = Cliente.Crear("CLI-01-000001","1101010104",TipoDocumento.Cedula,"Juan","Pérez",Guid.NewGuid(),new DateOnly(2026,10,5),"operador");
        var mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<SICAFIN.Application.Clientes.Consultas.ConsultarActividadSocio>(),Arg.Any<CancellationToken>())
            .Returns(call => {
                var query = call.Arg<SICAFIN.Application.Clientes.Consultas.ConsultarActividadSocio>();
                var items = Enumerable.Range(0,query.TamanoPagina ?? 24).Select(i=>new SICAFIN.Domain.Auditoria.ActividadSocioRegistro(DateTime.UtcNow,"Editar","operador","Completado",i.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                return Resultado<SICAFIN.Application.Clientes.Consultas.ActividadSocioPagina>.Exitoso(new(items,24));
            });
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(mediator,new SesionActual(),nav,Substitute.For<IDialogService>()) { Detalle=ClienteMapper.ADto(cliente) };
        await vm.ConsultarHistorialCommand.ExecuteAsync(null);
        Assert.Equal(8,vm.ActividadSocio.Count);
        Assert.True(vm.HayHistorialSiguiente);
        await vm.TodoHistorialCommand.ExecuteAsync(null);
        Assert.Equal(24,vm.ActividadSocio.Count);
        Assert.False(vm.MostrarPaginacionHistorial);
        vm.HistorialDesde=DateTime.Today;
        await vm.LimpiarHistorialCommand.ExecuteAsync(null);
        Assert.Null(vm.HistorialDesde);
        Assert.True(vm.MostrarPaginacionHistorial);
        Assert.Equal(8,vm.ActividadSocio.Count);
    }
}
