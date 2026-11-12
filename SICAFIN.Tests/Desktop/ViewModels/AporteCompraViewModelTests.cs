using MediatR;
using NSubstitute;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AporteCompraViewModelTests
{
    private static CuentaAporteDto Cuenta(string estado = "Activa") => new(
        Id: Guid.NewGuid(), NumeroCuenta: "APO-01-000001", ClienteId: Guid.NewGuid(),
        ProductoAporteId: Guid.NewGuid(), SucursalId: Guid.NewGuid(), ValorNominal: 10m,
        Certificados: 50, Total: 500m, Estado: estado,
        FechaApertura: new DateOnly(2026, 2, 1), Movimientos: []);

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static AporteCompraViewModel CrearCompra(
        IMediator mediador, NavigationStore navigationStore, CuentaAporteDto cuenta, TurnoCajaDto? turno)
    {
        var vm = new AporteCompraViewModel(mediador, AporteFase6Datos.Sesion(), navigationStore);
        vm.Cuenta = cuenta;
        vm.MediosPago.Add(Efectivo());
        vm.MedioPagoId = vm.MediosPago[0].Id;
        vm.TurnoActivo = turno;
        return vm;
    }

    private static TurnoCajaDto Turno() => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: 500m, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null, Movimientos: []);

    [Fact]
    public void TotalCalculado_MultiplicaCertificadosPorValorNominal()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCompra(mediador, navigationStore, Cuenta(), Turno());
        vm.Certificados = 5;

        Assert.Equal(50m, vm.TotalCalculado);
    }

    [Fact]
    public async Task Confirmar_SinCuenta_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = new AporteCompraViewModel(mediador, AporteFase6Datos.Sesion(), navigationStore);

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal("Sin cuenta de aportes cargada para operar.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Confirmar_CertificadosInvalidos_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCompra(mediador, navigationStore, Cuenta(), Turno());
        vm.Certificados = 0;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "El número de certificados a comprar debe ser mayor a cero.",
            Assert.Single(vm.GetErrors("Certificados")));
        Assert.False(vm.ConfirmarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Confirmar_EfectivoSinTurno_BloqueaPorReglaDeVentanilla()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCompra(mediador, navigationStore, Cuenta(), turno: null);
        vm.Certificados = 3;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Confirmar_Valida_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCompra(mediador, navigationStore, Cuenta(), Turno());
        vm.Certificados = 3;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task Inicializar_CargaCuentaMediosYTurno()
    {
        var cuenta = Cuenta();
        var efectivo = Efectivo();
        var turno = Turno();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([cuenta]));
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([efectivo]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        using var navigationStore = new NavigationStore();
        var vm = new AporteCompraViewModel(mediador, AporteFase6Datos.Sesion(), navigationStore);

        vm.Inicializar(new AporteCuentaParams(cuenta.NumeroCuenta, cuenta.ClienteId));
        for (int i = 0; i < 200 && vm.Cuenta is null; i++)
        {
            await Task.Delay(25);
        }

        Assert.NotNull(vm.Cuenta);
        Assert.Equal(efectivo.Id, vm.MedioPagoId);
        Assert.Equal("Turno de caja abierto", vm.TurnoTexto);
    }
}
