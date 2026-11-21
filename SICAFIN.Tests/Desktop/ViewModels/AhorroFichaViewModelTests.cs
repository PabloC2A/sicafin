using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroFichaViewModelTests
{
    [Theory]
    [InlineData("PendienteAprobacion")]
    [InlineData("Aprobada")]
    [InlineData("Rechazada")]
    [InlineData("Desistida")]
    public void CuentaNoActiva_NoNavegaAOperaciones(string estado)
    {
        using var nav = new NavigationStore();
        var vm = CrearFicha(Substitute.For<IMediator>(), nav); vm.Cuenta = Cuenta(estado);
        var navegaciones = 0; nav.NavegacionSolicitada += (_, _) => navegaciones++;
        vm.DepositarCommand.Execute(null); vm.RetirarCommand.Execute(null); vm.TransferirCommand.Execute(null);
        Assert.Equal(0, navegaciones); Assert.False(vm.PuedeOperar);
    }

    [Fact]
    public void DpfNoVencido_NoOfreceTransferenciaNiRetiro()
    {
        using var nav = new NavigationStore(); var vm = CrearFicha(Substitute.For<IMediator>(), nav);
        vm.Cuenta = Cuenta(vencimiento: FechaFija.Defecto.Hoy.AddDays(30));
        Assert.True(vm.PuedeOperar); Assert.False(vm.PuedeTransferir); Assert.False(vm.PuedeRetirar);
        vm.Cuenta = Cuenta(vencimiento: FechaFija.Defecto.Hoy);
        Assert.True(vm.PuedeRetirar); Assert.False(vm.PuedeTransferir);
    }
    private static CuentaAhorroDto Cuenta(
        string estado = "Activa",
        DateOnly? vencimiento = null,
        IReadOnlyList<MovimientoAhorroDto>? movimientos = null) => new(
        Id: Guid.NewGuid(), NumeroCuenta: "AHO-01-000001", ClienteId: Guid.NewGuid(),
        ProductoAhorroId: Guid.NewGuid(), SucursalId: Guid.NewGuid(), TasaPactada: 3.5m,
        Saldo: 1000m, Estado: estado, FechaApertura: new DateOnly(2026, 1, 10),
        FechaUltimoInteres: new DateOnly(2026, 9, 1), PlazoDias: null,
        FechaVencimiento: vencimiento, Movimientos: movimientos ?? []);

    private static ClienteDto Titular() => new(
        Id: Guid.NewGuid(), NumeroCliente: "CLI-01-000042", NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula", Nombres: "María", Apellidos: "Pérez",
        NombreCompleto: "María Pérez", FechaNacimiento: null, Genero: null, Estado: "Activo",
        Calle: null, Numero: null, Ciudad: "Quito", Provincia: "Pichincha",
        Telefono: null, Email: null, Celular: null, SucursalId: Guid.NewGuid(), OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5), Observaciones: null,
        FechaAprobacion: null, AprobadoPorUsuarioId: null, FechaRechazo: null,
        RechazadoPorUsuarioId: null, MotivoRechazo: null, FechaCierre: null,
        CerradoPorUsuarioId: null, MotivoCierre: null, Historial: [],
        Identificadores: [], Direcciones: [], Familiares: [],
        CreadoEn: DateTime.UtcNow);

    private static AhorroFichaViewModel CrearFicha(
        IMediator mediador, NavigationStore navigationStore, IDialogService? dialogos = null)
        => new(mediador, AhorroFase5Datos.Sesion(), navigationStore, FechaFija.Defecto,
            dialogos ?? Substitute.For<IDialogService>());

    private static void ConfigurarCargaExitosa(IMediator mediador, CuentaAhorroDto cuenta)
    {
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        mediador.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<SocioOperativoDto>.Exitoso(Titular().AOperativo()));
        mediador.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([]));
    }

    [Fact]
    public async Task Buscar_NumeroVacio_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.BusquedaNumeroCuenta = "   ";

        await vm.BuscarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Ingrese un número de cuenta (ej: AHO-01-000001) para consultar.",
            Assert.Single(vm.GetErrors("BusquedaNumeroCuenta")));
        Assert.False(vm.BuscarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Buscar_Exito_CargaCuentaMovimientosYTitular()
    {
        var cuenta = Cuenta(movimientos:
        [
            new MovimientoAhorroDto("Depósito", 200m, new DateTime(2026, 9, 20), "cajero1", null, null, null, null, null),
        ]);
        var mediador = Substitute.For<IMediator>();
        ConfigurarCargaExitosa(mediador, cuenta);
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.BusquedaNumeroCuenta = cuenta.NumeroCuenta;

        await vm.BuscarCommand.ExecuteAsync(null);

        Assert.NotNull(vm.Cuenta);
        Assert.Single(vm.Movimientos);
        Assert.Equal("María Pérez", vm.SocioTitular?.NombreCompleto);
        Assert.Equal("success", vm.BadgeKind);
    }

    [Fact]
    public void LiquidarDpf_NoVencido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.Cuenta = Cuenta(vencimiento: FechaFija.Defecto.Hoy.AddDays(30));

        vm.LiquidarDpfCommand.Execute(null);

        Assert.Contains("aún no vence", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
        Assert.Null(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public void LiquidarDpf_Vencido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.Cuenta = Cuenta(vencimiento: FechaFija.Defecto.Hoy.AddDays(-1));

        vm.LiquidarDpfCommand.Execute(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public void Depositar_NavegaAOperacionConParametros()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.Cuenta = Cuenta();
        (string Ruta, object? Parametro)? navegacion = null;
        navigationStore.NavegacionSolicitada += (ruta, parametro) => navegacion = (ruta, parametro);

        vm.DepositarCommand.Execute(null);

        Assert.NotNull(navegacion);
        Assert.Equal("DepositoAhorro", navegacion.Value.Ruta);
        var parametros = Assert.IsType<AhorroOperacionParams>(navegacion.Value.Parametro);
        Assert.True(parametros.EsDeposito);
    }

    [Fact]
    public void AbrirSelectorSocio_PideDialogoAlServicio()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var dialogos = Substitute.For<IDialogService>();
        var vm = CrearFicha(mediador, navigationStore, dialogos);

        vm.AbrirSelectorSocioCommand.Execute(null);

        dialogos.Received(1).MostrarSelectorSocio(Arg.Any<Action<SocioOperativoDto>>(), Arg.Any<string>());
    }
}
