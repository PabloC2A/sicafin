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
}
