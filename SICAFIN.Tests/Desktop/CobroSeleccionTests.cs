using SICAFIN.Desktop.Presentation;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Desktop.ViewModels;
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
        Action<SocioOperativoDto>? seleccionar = null;
        dialogos.When(d => d.MostrarSelectorSocio(Arg.Any<Action<SocioOperativoDto>>(), Arg.Any<string?>())).Do(c => seleccionar = c.Arg<Action<SocioOperativoDto>>());
        var sesion = CreditoFase7Datos.Sesion(Permisos.AhorrosOperar, Permisos.CreditosConsultar);
        var vm = new CreditoCobranzaViewModel(mediator, sesion, nav, dialogos);
        vm.ElegirSocioCommand.Execute(null);
        Assert.NotNull(seleccionar);
        Assert.True(vm.MostrarAyudaSocio);
        seleccionar(socio.AOperativo());
        await vm.CargaActual;
        Assert.False(vm.MostrarAyudaSocio);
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
        vm.CargarPorSocio(Cliente().AOperativo());
        await vm.CargaActual;
        Assert.Null(vm.Credito);
        Assert.False(vm.MostrarRecibo);
        Assert.False(vm.PuedeRegistrarCobro);
        Assert.Equal(exito, vm.SinCreditosDelSocio);
        Assert.Equal(!exito, vm.HayErrorCarga);
    }

    [Fact]
    public async Task SoloPermisoDeVentanilla_NoOfreceCobrarUnCreditoCargado()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new CreditoCobranzaViewModel(mediador, CreditoFase7Datos.Sesion(Permisos.AhorrosOperar), nav)
        {
            Credito = NavegacionNotificacionesTests.Credito(Guid.NewGuid()),
        };

        Assert.False(vm.MostrarFormularioCobro);
        Assert.False(vm.ConfirmarCobroCommand.CanExecute(null));
        await vm.ConfirmarCobroCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel);
    }

    [Fact]
    public void CreditoPagado_NoCargaFormularioDeCobro()
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.AhorrosOperar, Permisos.CreditosConsultar);
        var vm = new CreditoCobranzaViewModel(mediator, sesion, nav);
        var pagado = NavegacionNotificacionesTests.Credito(Guid.NewGuid(), "Pagado");
        Assert.False(vm.ElegirCreditoCommand.CanExecute(pagado));
        vm.ElegirCreditoCommand.Execute(pagado);
        Assert.Null(vm.Credito);
        Assert.Empty(mediator.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Selector_CreditoPagadoPermiteReembolsoBancarioYExigeTurnoEnEfectivo(bool efectivo)
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.CreditosConsultar, Permisos.CreditosAprobar);
        var resumen = NavegacionNotificacionesTests.Credito(Guid.NewGuid(), "Pagado") with { SaldoCapital = 0m, SaldoAFavor = 25m };
        var detalle = resumen with
        {
            Transacciones = [new("Reversion", 10m, 0m, 0m, 0m, new(2026, 10, 5), sesion.UsuarioId, null)],
            UltimoPagoReversible = new("Pago", 10m, 10m, 0m, 0m, new(2026, 10, 4), sesion.UsuarioId, null) { Secuencia = 2 },
        };
        var medio = new MedioPagoDto(Guid.NewGuid(), efectivo ? "Efectivo" : "Transferencia", null, efectivo, 1, true);
        mediator.Send(new ObtenerCredito(resumen.Id), Arg.Any<CancellationToken>()).Returns(Resultado<CreditoDto>.Exitoso(detalle));
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([medio]));
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediator.Send(Arg.Any<ReembolsarFavor>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(resumen.Id));
        var vm = new CreditoCobranzaViewModel(mediator, sesion, nav);

        Assert.True(vm.ElegirCreditoCommand.CanExecute(resumen));
        vm.ElegirCreditoCommand.Execute(resumen);
        await vm.CargaActual;

        Assert.Same(detalle, vm.Credito);
        Assert.True(vm.MostrarReembolso);
        Assert.True(vm.MostrarReversion);
        Assert.False(vm.MostrarFormularioCobro);
        Assert.False(vm.ConfirmarCobroCommand.CanExecute(null));
        Assert.False(vm.PuedeNavegarACaja);

        vm.MedioPagoId = medio.Id;
        await vm.ReembolsarFavorCommand.ExecuteAsync(null);
        if (efectivo)
        {
            Assert.Null(nav.CurrentModalViewModel);
            Assert.Equal("El reembolso en efectivo necesita un turno de caja abierto.", nav.MensajeNotificacion);
            await mediator.DidNotReceive().Send(Arg.Any<ReembolsarFavor>(), Arg.Any<CancellationToken>());
        }
        else
        {
            var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
            dialogo.ConfirmCommand.Execute(null);
            await mediator.Received(1).Send(new ReembolsarFavor(resumen.Id, 25m, medio.Id, sesion.UsuarioId), Arg.Any<CancellationToken>());
        }

        await mediator.DidNotReceive().Send(Arg.Any<PagarCuota>(), Arg.Any<CancellationToken>());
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
        var sesion = CreditoFase7Datos.Sesion(Permisos.AhorrosOperar, Permisos.CreditosConsultar);
        var vm = new CreditoCobranzaViewModel(mediator, sesion, nav);
        vm.CargarPorSocio(socio.AOperativo()); await vm.CargaActual;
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
