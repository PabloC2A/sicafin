using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ContextoCajaFase3Tests
{
    private sealed class Pago : MediosPagoBase;

    [Fact]
    public void CambiarAEfectivo_LimpiaReferenciaYBancoOcultos()
    {
        var vm = new Pago();
        var efectivo = new MedioPagoDto(Guid.NewGuid(), "Efectivo", null, true, 1, true);
        var banco = new MedioPagoDto(Guid.NewGuid(), "Transferencia", null, false, 2, true);
        vm.MediosPago.Add(efectivo);
        vm.MediosPago.Add(banco);
        vm.MedioPagoId = banco.Id;
        vm.Referencia = "REF-123";
        vm.Banco = "Banco de prueba";
        Assert.True(vm.RequiereBancoYReferencia);
        vm.MedioPagoId = efectivo.Id;
        Assert.Null(vm.Referencia);
        Assert.Null(vm.Banco);
        Assert.False(vm.RequiereBancoYReferencia);
    }
    private sealed class Pantalla : TurnoCajaBase
    {
        public Task Cargar(IMediator mediator) => CargarTurnoAsync(mediator, CancellationToken.None);
        public Guid? TurnoPara(bool efectivo) => TurnoIdParaEfectivo(efectivo);
    }

    private static TurnoCajaDto Turno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        DateTime.UtcNow, "supervisor", 100m, 100m, "Abierto", null, null, null, null, [])
        { OperadorUsuario = "cajero" };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Recarga_NoReutilizaTurnoAnterior_SiSeCerroOFallaConsulta(bool fallo)
    {
        var mediator = Substitute.For<IMediator>();
        var turno = Turno();
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        var vm = new Pantalla();
        await vm.Cargar(mediator);
        Assert.Equal(turno.Id, vm.TurnoPara(true));
        Assert.Null(vm.TurnoPara(false));
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(fallo ? Resultado<TurnoCajaDto?>.Fallido(new DomainError("CONSULTA", "Sin conexión"))
                : Resultado<TurnoCajaDto?>.Exitoso(null));
        await vm.Cargar(mediator);
        Assert.Null(vm.TurnoPara(true));
        Assert.Equal(fallo, vm.ErrorConsultaTurno);
        Assert.Contains(fallo ? "No se pudo consultar" : "Sin turno", vm.TurnoTexto);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CobrarCargo_PropagaSoloDatosDelMedio_YRecargaTurno(bool efectivo)
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(mediator, SesionCobrador(), nav, Substitute.For<IDialogService>());
        // La ficha ya está consultada; el cobro usa su identidad sin cambiar de socio.
        var cliente = Cliente();
        vm.Detalle = cliente;
        var cargo = new CargoClienteDto(Guid.NewGuid(), cliente.Id, Guid.NewGuid(), "Inscripción", 5m,
            false, null, 0m, 0m, 5m, "Pendiente", []);
        vm.Cargos.Add(cargo);
        vm.DlgCobroCargoId = cargo.Id;
        vm.DlgCobroMonto = 5m;
        vm.DlgCobroSaldo = 5m;
        var medio = new MedioPagoDto(Guid.NewGuid(), "Medio", null, efectivo, 1, true);
        vm.MediosPagoCobro.Add(medio);
        vm.DlgCobroMedioId = medio.Id;
        vm.DlgCobroReferencia = "  REF-123  ";
        vm.DlgCobroBanco = "  Banco de prueba  ";
        var turno = Turno();
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        mediator.Send(Arg.Any<PagarCargo>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(cargo.Id));
        mediator.Send(Arg.Any<ListarCargosCliente>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CargoClienteDto>>.Exitoso([cargo with { MontoPagado = 5m, SaldoPendiente = 0m }]));
        await vm.ConfirmarCobroCargoCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<PagarCargo>(c => c.CargoClienteId == cargo.Id
            && c.TurnoId == (efectivo ? turno.Id : null)
            && c.Referencia == (efectivo ? null : "REF-123")
            && c.Banco == (efectivo ? null : "Banco de prueba")), Arg.Any<CancellationToken>());
        Assert.Equal(0m, Assert.Single(vm.Cargos).SaldoPendiente);
        Assert.Equal(turno.Id, vm.TurnoCobro!.Id);
    }

    private static ClienteDto Cliente() => new(
        Guid.NewGuid(), "CLI-01-000001", "1710034065", "Cédula", "María", "Pérez", "María Pérez",
        null, null, "Activo", null, null, null, null, null, null, null, Guid.NewGuid(), null,
        new DateOnly(2026, 1, 1), null, null, null, null, null, null, null, null, null, [], [], [], [], DateTime.UtcNow);

    private static SesionActual SesionCobrador()
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SICAFIN.Application.Seguridad.Dtos.SesionDto(
            Guid.NewGuid(), "cajero", "Cajero Prueba", Guid.NewGuid(), "Cajero",
            [SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar], DateTime.UtcNow));
        return sesion;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CobroEfectivo_NoEnviaPagoConTurnoAnterior(bool fallo)
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new SocioFichaViewModel(mediator, SesionCobrador(), nav, Substitute.For<IDialogService>())
        {
            Detalle = Cliente(), DlgCobroMonto = 5m, DlgCobroSaldo = 5m, TurnoCobro = Turno()
        };
        var medio = new MedioPagoDto(Guid.NewGuid(), "Efectivo", null, true, 1, true);
        vm.MediosPagoCobro.Add(medio);
        vm.DlgCobroMedioId = medio.Id;
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(fallo ? Resultado<TurnoCajaDto?>.Fallido(new DomainError("CONSULTA", "No disponible"))
                : Resultado<TurnoCajaDto?>.Exitoso(null));
        await vm.ConfirmarCobroCargoCommand.ExecuteAsync(null);
        Assert.Null(vm.TurnoCobro);
        await mediator.DidNotReceive().Send(Arg.Any<PagarCargo>(), Arg.Any<CancellationToken>());
        Assert.True(nav.HayNotificacionAbierta);
        Assert.Equal(5m, vm.DlgCobroMonto);
    }
}
