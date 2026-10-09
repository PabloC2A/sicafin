using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Domain.Common;
namespace SICAFIN.Tests.Desktop;
public sealed class CobroSeleccionTests
{
    [Fact]
    public async Task Selector_DosCreditos_NoEligeNiCobraAutomaticamente()
    {
        var mediator = Substitute.For<IMediator>();
        var dialogos = Substitute.For<IDialogService>();
        using var nav = new NavigationStore();
        var socio = Cliente();
        var primero = NavegacionNotificacionesTests.Credito(Guid.NewGuid()) with { ClienteId = socio.Id, NumeroCredito = "CRE-01-000001" };
        var segundo = primero with { Id = Guid.NewGuid(), NumeroCredito = "CRE-01-000002" };
        mediator.Send(new ListarCreditos(socio.Id), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([primero, segundo]));
        Action<ClienteDto>? seleccionar = null;
        dialogos.When(d => d.MostrarSelectorSocio(Arg.Any<Action<ClienteDto>>(), Arg.Any<string?>())).Do(c => seleccionar = c.Arg<Action<ClienteDto>>());
        var vm = new CreditoCobranzaViewModel(mediator, new SesionActual(), nav, dialogos);
        vm.ElegirSocioCommand.Execute(null);
        Assert.NotNull(seleccionar);
        seleccionar(socio);
        await vm.CargaActual;
        Assert.Equal(2, vm.CreditosParaCobro.Count);
        Assert.Null(vm.Credito);
        Assert.False(vm.PuedeRegistrarCobro);
        Assert.False(vm.SinCreditosDelSocio);
        var pago = new TaskCompletionSource<Resultado<CreditoDto>>();
        mediator.Send(new ObtenerCredito(segundo.Id), Arg.Any<CancellationToken>()).Returns(pago.Task);
        vm.ElegirCreditoCommand.Execute(segundo);
        Assert.True(vm.IsBusy);
        Assert.Null(vm.Credito);
        vm.Desactivar();
        pago.SetResult(Resultado<CreditoDto>.Exitoso(segundo));
        await vm.CargaActual;
        Assert.Null(vm.Credito);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CambiarSocio_VacioOFallo_NoConservaCreditoAnterior(bool exito)
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new CreditoCobranzaViewModel(mediator, new SesionActual(), nav) { Credito = NavegacionNotificacionesTests.Credito(Guid.NewGuid()), MostrarRecibo = true };
        mediator.Send(Arg.Any<ListarCreditos>(), Arg.Any<CancellationToken>()).Returns(exito ? Resultado<IReadOnlyList<CreditoDto>>.Exitoso([]) : Resultado<IReadOnlyList<CreditoDto>>.Fallido(DomainError.Invalid("Prueba")));
        vm.CargarPorSocio(Cliente());
        await vm.CargaActual;
        Assert.Null(vm.Credito);
        Assert.False(vm.MostrarRecibo);
        Assert.False(vm.PuedeRegistrarCobro);
        Assert.Equal(exito, vm.SinCreditosDelSocio);
        Assert.Equal(!exito, vm.HayErrorCarga);
    }

    [Fact]
    public void CreditoPagado_NoCargaFormularioDeCobro()
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new CreditoCobranzaViewModel(mediator, new SesionActual(), nav);
        vm.ElegirCreditoCommand.Execute(NavegacionNotificacionesTests.Credito(Guid.NewGuid(), "Pagado"));
        Assert.Null(vm.Credito);
        Assert.Empty(mediator.ReceivedCalls());
    }
    [Fact]
    public async Task DosCreditosActivos_ElegirSegundo_CargaEseIdSinRegistrarPago()
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var socio = Cliente();
        var primero = NavegacionNotificacionesTests.Credito(Guid.NewGuid()) with { ClienteId = socio.Id, NumeroCredito = "CRE-01-000001" };
        var segundo = primero with { Id = Guid.NewGuid(), NumeroCredito = "CRE-01-000002" };
        mediator.Send(new ListarCreditos(socio.Id), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([primero, segundo]));
        mediator.Send(new ObtenerCredito(segundo.Id), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(segundo));
        mediator.Send(Arg.Any<SICAFIN.Application.Catalogos.Consultas.ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SICAFIN.Application.Catalogos.Dtos.MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<SICAFIN.Application.Caja.Dtos.TurnoCajaDto?>.Exitoso(null));
        var vm = new CreditoCobranzaViewModel(mediator, new SesionActual(), nav);
        vm.CargarPorSocio(socio); await vm.CargaActual;
        vm.ElegirCreditoCommand.Execute(segundo); await vm.CargaActual;
        Assert.Equal(segundo.Id, vm.Credito?.Id);
        Assert.False(vm.MostrarSelectorCredito);
        Assert.True(vm.PuedeElegirOtroCredito);
        Assert.Equal(2, vm.CreditosParaCobro.Count);
        Assert.False(vm.MostrarRecibo);
        vm.ElegirOtroCreditoCommand.Execute(null);
        Assert.True(vm.MostrarSelectorCredito);
        Assert.Null(vm.Credito);
        Assert.All(mediator.ReceivedCalls().Where(c => c.GetMethodInfo().Name == "Send"), c => Assert.DoesNotContain("Comandos", c.GetArguments()[0]!.GetType().Namespace!));
    }
    [Fact]
    public void UnSoloCredito_NoOfreceCambiarPorOtro()
    {
        using var nav=new NavigationStore();var vm=new CreditoCobranzaViewModel(Substitute.For<IMediator>(),new SesionActual(),nav);
        var credito=NavegacionNotificacionesTests.Credito(Guid.NewGuid());
        vm.CreditosParaCobro.Add(credito);vm.Credito=credito;
        Assert.False(vm.PuedeElegirOtroCredito);Assert.False(vm.MostrarSelectorCredito);
        vm.ElegirOtroCreditoCommand.Execute(null);Assert.Equal(credito,vm.Credito);
    }
    [Fact]
    public async Task EntradaDesdeFicha_ConsultaOtrosCreditosDelMismoSocio()
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var credito = NavegacionNotificacionesTests.Credito(Guid.NewGuid());
        var otro = credito with { Id = Guid.NewGuid(), NumeroCredito = "CRE-01-000999" };
        mediator.Send(new ObtenerCredito(credito.Id), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(credito));
        mediator.Send(new ListarCreditos(credito.ClienteId), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CreditoDto>>.Exitoso([credito, otro]));
        mediator.Send(Arg.Any<SICAFIN.Application.Catalogos.Consultas.ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<SICAFIN.Application.Catalogos.Dtos.MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<SICAFIN.Application.Caja.Dtos.TurnoCajaDto?>.Exitoso(null));
        var vm = new CreditoCobranzaViewModel(mediator, new SesionActual(), nav);
        vm.Inicializar(new CreditoParams(credito.Id));
        await vm.CargaActual;
        Assert.Equal(credito.Id, vm.Credito?.Id);
        Assert.True(vm.PuedeElegirOtroCredito);
        vm.ElegirOtroCreditoCommand.Execute(null);
        Assert.Null(vm.Credito);
        Assert.True(vm.MostrarSelectorCredito);
        Assert.Equal(2, vm.CreditosParaCobro.Count);
    }
    private static ClienteDto Cliente(
        Guid? id = null,
        string estado = "Pendiente",
        string nombres = "María",
        string apellidos = "Pérez",
        string numeroCliente = "CLI-01-000042") => new(
        Id: id ?? Guid.NewGuid(),
        NumeroCliente: numeroCliente,
        NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula",
        Nombres: nombres,
        Apellidos: apellidos,
        NombreCompleto: $"{nombres} {apellidos}",
        FechaNacimiento: new DateOnly(1990, 5, 12),
        Genero: null,
        Estado: estado,
        Calle: null,
        Numero: null,
        Ciudad: null,
        Provincia: null,
        Telefono: null,
        Email: null,
        Celular: null,
        SucursalId: Guid.NewGuid(),
        OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5),
        Observaciones: null,
        FechaAprobacion: null,
        AprobadoPorUsuarioId: null,
        FechaRechazo: null,
        RechazadoPorUsuarioId: null,
        MotivoRechazo: null,
        FechaCierre: null,
        CerradoPorUsuarioId: null,
        MotivoCierre: null,
        Historial: [],
        Identificadores: [],
        Direcciones: [],
        Familiares: [],
        CreadoEn: DateTime.UtcNow);

}
