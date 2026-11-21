using System.Globalization;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoCobranzaViewModelTests
{
    [Theory]
    [InlineData("es-EC")]
    [InlineData("en-US")]
    public void AbonoParcial_ProponeSoloSaldoPendiente(string cultura)
    {
        var culturaAnterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultura);
            using var navigation = new NavigationStore();
            var credito = Credito() with { Cuotas = [new CuotaDto(1, new DateOnly(2026, 11, 3), 94.62m, 12m, 106.62m, "Pendiente")
                { CapitalPagado = 88m, InteresPagado = 12m }] };
            var vm = CrearCobro(Substitute.For<IMediator>(), navigation, credito, Turno());
            vm.NuevoCobroCommand.Execute(null);
            Assert.Equal(6.62m, vm.MontoCobro);
            Assert.Equal(6.62m, vm.CuotaCapital);
            Assert.Equal(0m, vm.CuotaInteres);
            Assert.Contains(6.62m.ToString("N2", CultureInfo.CurrentCulture), vm.ProximaCuotaTexto);
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaAnterior;
        }
    }

    [Fact]
    public void AbonoVariasCuotas_NoExigeAutorizarValorAFavor()
    {
        using var navigation = new NavigationStore();
        var vm = CrearCobro(Substitute.For<IMediator>(), navigation, Credito() with { TotalAdeudado = 1000m }, Turno());
        vm.MontoCobro = 500m;
        Assert.False(vm.MostrarAutorizacionExcedente);
        Assert.Contains("cuotas siguientes", vm.TextoCobertura);
        Assert.Equal("success", vm.KindCobertura);
        vm.MontoCobro = 1010m;
        Assert.True(vm.MostrarAutorizacionExcedente);
        Assert.Equal("error", vm.KindCobertura);
        vm.PermitirExcedente = true;
        Assert.True(vm.MostrarAutorizacionExcedente);
        Assert.Contains("Valor a favor", vm.TextoCobertura);
        Assert.Equal("success", vm.KindCobertura);
    }
    private static CuotaDto CuotaPendiente() => new(
        Numero: 1, Vencimiento: new DateOnly(2026, 10, 5),
        Capital: 200m, Interes: 25m, Total: 225m, Estado: "Pendiente");

    private static CreditoDto Credito(string estado = "Activo") => new(
        Id: Guid.NewGuid(), NumeroCredito: "CRE-01-000123", ClienteId: Guid.NewGuid(),
        ProductoCreditoId: Guid.NewGuid(), MontoSolicitado: 5000m, MontoAprobado: 5000m,
        TasaAnual: 15.60m, PlazoMeses: 24, Estado: estado,
        FechaSolicitud: new DateOnly(2026, 3, 1), FechaAprobacion: new DateOnly(2026, 3, 5),
        FechaDesembolso: new DateOnly(2026, 3, 6), SaldoCapital: 4200m,
        Cuotas: [CuotaPendiente()], Garantes: [], Garantias: [], Transacciones: [])
        {
            UltimoPagoReversible = estado == "Activo"
                ? new("Pago", 75m, 50m, 25m, 0m, new(2026, 9, 28), "cajero1", null) { Secuencia = 3 }
                : null,
        };

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static TurnoCajaDto Turno() => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: 500m, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null, Movimientos: []);

    private static CreditoCobranzaViewModel CrearCobro(
        IMediator mediador, NavigationStore navigationStore, CreditoDto credito, TurnoCajaDto? turno)
    {
        var vm = new CreditoCobranzaViewModel(mediador, CreditoFase7Datos.Sesion(), navigationStore);
        vm.Credito = credito;
        vm.MediosPago.Add(Efectivo());
        vm.MedioPagoId = vm.MediosPago[0].Id;
        vm.TurnoActivo = turno;
        return vm;
    }

    [Fact]
    public async Task ConfirmarCobro_SinCredito_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = new CreditoCobranzaViewModel(mediador, CreditoFase7Datos.Sesion(), navigationStore);

        await vm.ConfirmarCobroCommand.ExecuteAsync(null);

        Assert.Equal("Consulte un crédito activo primero.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task ConfirmarCobro_CreditoNoCobrable_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(estado: "Solicitado"), Turno());
        vm.MontoCobro = 225m;

        await vm.ConfirmarCobroCommand.ExecuteAsync(null);

        Assert.Contains("Solo se cobran cuotas a créditos activos", navigationStore.MensajeNotificacion,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfirmarCobro_EfectivoSinTurno_BloqueaPorReglaDeCaja()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), turno: null);
        vm.MontoCobro = 225m;

        await vm.ConfirmarCobroCommand.ExecuteAsync(null);

        Assert.Equal(
            "El pago en efectivo necesita un turno de caja abierto.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task ConfirmarCobro_Valido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), Turno());
        vm.MontoCobro = 225m;

        await vm.ConfirmarCobroCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public void ProximaCuotaTexto_ConCuotaPendiente_DescribeCuota()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), Turno());

        Assert.Contains("Cuota 1", vm.ProximaCuotaTexto, StringComparison.Ordinal);
        Assert.Contains("05/10/2026", vm.ProximaCuotaTexto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reversar_SinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), turno: null);
        vm.MotivoReversion = "Cobro duplicado";

        await vm.ReversarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Para devolver el pago se necesita un turno de caja abierto.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Reversar_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), Turno());
        vm.MotivoReversion = "   ";

        await vm.ReversarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Indique por qué se devuelve el pago.",
            Assert.Single(vm.GetErrors("MotivoReversion")));
        Assert.False(vm.ReversarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Reversar_BotonSeRehabilitaAlCorregirMotivo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), Turno());
        vm.MotivoReversion = "   ";

        await vm.ReversarCommand.ExecuteAsync(null);
        vm.MotivoReversion = "Cobro duplicado en ventanilla";

        Assert.True(vm.ReversarCommand.CanExecute(null));
        Assert.False(vm.HasErrors);
    }

    [Fact]
    public async Task Reversar_Valida_PideConfirmacionPeligrosa()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearCobro(mediador, navigationStore, Credito(), Turno());
        vm.MotivoReversion = "Cobro duplicado en ventanilla";

        await vm.ReversarCommand.ExecuteAsync(null);

        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        Assert.True(dialogo.IsDanger);
        Assert.Contains(dialogo.Details, d => d.Label == "Movimiento:" && d.Value == "Pago de cuota · N.º 3");
        Assert.Contains(dialogo.Details, d => d.Label == "Monto:" && d.Value == $"$ {75m:N2}");
    }
}
