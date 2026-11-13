using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoCarteraViewModelTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CargasDeAcciones_DescartanRespuestaTrasCambiarCreditoOVida(bool cancelar)
    {
        var mediador = Substitute.For<IMediator>();
        using var navegacion = new NavigationStore();
        var vm = CrearViewModel(mediador, navegacion);
        await vm.CargaActual;
        var credito = Credito();
        vm.Credito = credito;
        var gestion = new TaskCompletionSource<Resultado<GestionCarteraDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var solicitudes = new TaskCompletionSource<Resultado<IReadOnlyList<SolicitudReestructuraDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediador.Send(Arg.Any<ObtenerGestionCartera>(), Arg.Any<CancellationToken>()).Returns(gestion.Task);
        mediador.Send(Arg.Any<ListarSolicitudesReestructura>(), Arg.Any<CancellationToken>()).Returns(solicitudes.Task);
        using var vida = new CancellationTokenSource();
        var cargaGestion = vm.GestionCredito.CargarGestionAsync(vida.Token);
        var cargaSolicitudes = vm.Reestructura.CargarSolicitudesAsync(vida.Token);
        if (cancelar) vida.Cancel();
        else
        {
            vm.Credito = Credito();
            vm.Credito = credito;
        }
        gestion.SetResult(Resultado<GestionCarteraDto>.Exitoso(new(credito.Id, null, "Anterior", [], [], [], [])));
        solicitudes.SetResult(Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso(
            [new(Guid.NewGuid(), credito.Id, "ExtensionPlazo", 3, 0, null, "Anterior", "Pendiente", "operador", new DateOnly(2026, 10, 7))]));
        await Task.WhenAll(cargaGestion, cargaSolicitudes);
        Assert.Null(vm.GestionCredito.Gestion);
        Assert.Empty(vm.Reestructura.Solicitudes);
    }

    private static CreditoDto Credito(
        Guid? id = null,
        string estado = "Activo",
        IReadOnlyList<GaranteDto>? garantes = null) => new(
        Id: id ?? Guid.NewGuid(),
        NumeroCredito: "CRE-01-000123",
        ClienteId: Guid.NewGuid(),
        ProductoCreditoId: Guid.NewGuid(),
        MontoSolicitado: 5000m,
        MontoAprobado: 5000m,
        TasaAnual: 15.60m,
        PlazoMeses: 24,
        Estado: estado,
        FechaSolicitud: new DateOnly(2026, 3, 1),
        FechaAprobacion: new DateOnly(2026, 3, 5),
        FechaDesembolso: new DateOnly(2026, 3, 6),
        SaldoCapital: 4200m,
        Cuotas: [],
        Garantes: garantes ?? [],
        Garantias: [],
        Transacciones: []);

    private static GaranteDto Garante() => new(
        ClienteId: Guid.NewGuid(), Nombres: "Juan Garante", Cedula: "0923456784", MontoGarantia: 5000m);

    [Fact]
    public async Task ErroresDeAccion_NoSeCompartenEntreReestructuraGarantesYGestion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigation = new NavigationStore();
        var vm = CrearViewModel(mediador, navigation);
        vm.Credito = Credito(garantes: [Garante()]);

        await vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.True(vm.Reestructura.HasErrors);
        Assert.False(vm.Garantes.HasErrors);
        Assert.False(vm.GestionCredito.HasErrors);
        Assert.False(vm.HasErrors);
        await vm.Garantes.EjecutarGaranteCommand.ExecuteAsync(null);
        Assert.True(vm.Garantes.HasErrors);
        vm.Reestructura.MotivoReestructura = "Reducción temporal de ingresos";
        Assert.False(vm.Reestructura.HasErrors);
        Assert.True(vm.Garantes.HasErrors);
    }

    [Fact]
    public async Task AccionPendiente_ConservaBloqueoDePantalla_YLiberaAlFallar()
    {
        var mediador = Substitute.For<IMediator>();
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        mediador.Send(Arg.Any<SolicitarReestructura>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var navigation = new NavigationStore();
        var vm = CrearViewModel(mediador, navigation);
        await vm.CargaActual;
        vm.Credito = Credito();
        vm.Reestructura.MotivoReestructura = "Reducción temporal de ingresos";

        var solicitud = vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        pendiente.SetResult(Resultado<Guid>.Fallido(new DomainError("REESTRUCTURA", "Solicitud rechazada.")));
        await solicitud;
        Assert.False(vm.IsBusy);
        Assert.Equal("Reducción temporal de ingresos", vm.Reestructura.MotivoReestructura);
    }

    [Fact]
    public void Pestañas_EnlazanCamposAlPresentadorCorrecto()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var mediador = Substitute.For<IMediator>();
            using var navigation = new NavigationStore();
            var vm = CrearViewModel(mediador, navigation);
            vm.Credito = Credito(garantes: [Garante()]);
            var solicitudId = Guid.NewGuid();
            vm.Reestructura.Solicitudes.Add(new(solicitudId, vm.Credito.Id, "ExtensionPlazo", 3, 0, null,
                "Revisión técnica", "Pendiente", "operador", new DateOnly(2026, 10, 7)));
            vm.GestionCredito.Gestion = new(vm.Credito.Id, null, null,
                [new(0, "Cobranza", "GastoCobranza", "Vencimiento", 10, 0, 10, null, "Pendiente")], [], [], []);
            var vista = new SICAFIN.Desktop.Views.Creditos.CreditoCarteraView { DataContext = vm };
            var ventana = new Avalonia.Controls.Window { Content = vista };
            ventana.Show();
            try
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Same(vm.Reestructura, vista.SeccionReestructura.campoJustificacion.DataContext);
                vista.SeccionReestructura.campoJustificacion.SetCurrentValue(Avalonia.Controls.TextBox.TextProperty, "Revisión técnica");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal("Revisión técnica", vm.Reestructura.MotivoReestructura);
                Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(vista).OfType<Avalonia.Controls.Button>(),
                    b => ReferenceEquals(b.Command, vm.Reestructura.AprobarSolicitudCommand) && Equals(b.CommandParameter, solicitudId));
                var tabs = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(vista)
                    .OfType<Avalonia.Controls.TabControl>().Single();
                (Avalonia.Controls.Control Campo, object Presentador)[] campos =
                [
                    (vista.SeccionGarantes.montoEjecucionInput, vm.Garantes),
                    (vista.SeccionCargos.campoCargoCatalogo, vm.GestionCredito),
                    (vista.SeccionPausas.campoMotivoPausa, vm.GestionCredito),
                    (vista.SeccionBuro.campoFuente, vm.GestionCredito),
                    (vista.SeccionOficiales.campoMotivoReasignacion, vm.GestionCredito),
                    (vista.SeccionTraspasos.campoMotivoTraspaso, vm.GestionCredito),
                ];
                for (int i = 0; i < campos.Length; i++)
                {
                    tabs.SelectedIndex = i + 1;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Same(campos[i].Presentador, campos[i].Campo.DataContext);
                    if (i == 1)
                    {
                        Assert.Contains(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(vista).OfType<Avalonia.Controls.Button>(),
                            b => ReferenceEquals(b.Command, vm.GestionCredito.AnularCargoCreditoCommand) && Equals(b.CommandParameter, 0));
                    }
                }
            }
            finally
            {
                ventana.Close();
            }
        });
    }

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static CreditoCarteraViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore, MedioPagoDto[]? medios = null,
        FilaCarteraDto[]? cartera = null)
    {
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso(medios ?? []));
        mediador.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(cartera ?? []));
        return new CreditoCarteraViewModel(
            mediador, CreditoFase7Datos.Sesion(), Substitute.For<IServicioReportes>(), navigationStore);
    }

    private static async Task EsperarCargaAsync(CreditoCarteraViewModel vm, int mediosEsperados)
    {
        for (int i = 0; i < 200 && vm.MediosPago.Count != mediosEsperados; i++)
        {
            await Task.Delay(25);
        }
    }

    [Theory]
    [InlineData("Activo", true)]
    [InlineData("Vencido", false)]
    [InlineData("Cancelado", false)]
    public void PuedeReestructurar_SegunEstado_EvaluaCorrectamente(string estado, bool esperado)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(estado: estado);

        Assert.Equal(esperado, vm.PuedeReestructurar);
    }

    [Fact]
    public void TieneGarantes_SegunLista_EvaluaCorrectamente()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        Assert.False(vm.TieneGarantes);

        vm.Credito = Credito(garantes: [Garante()]);

        Assert.True(vm.TieneGarantes);
    }

    [Fact]
    public async Task SolicitarReestructura_SinCredito_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        await vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Consulte un crédito activo primero.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task SolicitarReestructura_CreditoNoActivo_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(estado: "Vencido");

        await vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("El crédito está en estado 'Vencido'. Solo se reestructuran créditos activos con saldo.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task SolicitarReestructura_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito();
        vm.Reestructura.MotivoReestructura = "  ";

        await vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Debe ingresar la justificación técnica de la reestructuración.",
            Assert.Single(vm.Reestructura.GetErrors("MotivoReestructura")));
        Assert.False(vm.Reestructura.SolicitarReestructuraCommand.CanExecute(null));
    }

    [Fact]
    public async Task SolicitarReestructura_Exito_MuestraExitoYLimpiaMotivo()
    {
        var credito = Credito();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SolicitarReestructura>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        mediador.Send(Arg.Any<ListarSolicitudesReestructura>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = credito;
        vm.Reestructura.MotivoReestructura = "Pérdida de empleo del socio";

        await vm.Reestructura.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).",
            navigationStore.MensajeNotificacion);
        Assert.Equal(string.Empty, vm.Reestructura.MotivoReestructura);
        Assert.Empty(vm.Reestructura.Solicitudes);
    }

    [Fact]
    public async Task EjecutarGarante_SinGarantes_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(garantes: []);

        await vm.Garantes.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El crédito no posee garantes solidarios para ejecutar.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task EjecutarGarante_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(garantes: [Garante()]);
        vm.Garantes.MontoEjecucionGarante = 0m;

        await vm.Garantes.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El monto a ejecutar debe ser mayor a $ 0.00.",
            Assert.Single(vm.Garantes.GetErrors("MontoEjecucionGarante")));
        Assert.False(vm.Garantes.EjecutarGaranteCommand.CanExecute(null));
    }

    [Fact]
    public async Task EjecutarGarante_EfectivoSinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, medios: [Efectivo()]);
        await EsperarCargaAsync(vm, 1);
        vm.Credito = Credito(garantes: [Garante()]);
        vm.Garantes.MontoEjecucionGarante = 500m;
        vm.Garantes.IndiceGarante = 0;
        vm.TurnoActivo = null;

        await vm.Garantes.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El cobro en efectivo necesita un turno de caja abierto.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task EjecutarGarante_Valido_ExigeConfirmacionAntesDeEnviarComando()
    {
        var mediador = Substitute.For<IMediator>();
        var transferencia = new MedioPagoDto(
            Guid.NewGuid(), "Transferencia", null, false, 2, true);
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, medios: [transferencia]);
        await EsperarCargaAsync(vm, 1);
        vm.Credito = Credito(garantes: [Garante()]);
        vm.Garantes.MontoEjecucionGarante = 500m;
        vm.Garantes.IndiceGarante = 0;

        await vm.Garantes.EjecutarGaranteCommand.ExecuteAsync(null);

        await mediador.DidNotReceive().Send(Arg.Any<EjecutarGarante>(), Arg.Any<CancellationToken>());
        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        Assert.Equal("Confirmar cobro al respaldo", confirmacion.Title);
        Assert.Equal("Confirmar cobro", confirmacion.ConfirmText);
        Assert.True(confirmacion.IsDanger);
        Assert.Contains(confirmacion.Details, detalle => detalle.Label == "Monto:" && detalle.Value.Contains("500", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RechazarSolicitud_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Reestructura.MotivoRechazo = "  ";

        await vm.Reestructura.RechazarSolicitudCommand.ExecuteAsync(Guid.NewGuid());

        Assert.Equal("Escriba el motivo del rechazo antes de rechazar la solicitud.",
            Assert.Single(vm.Reestructura.GetErrors("MotivoRechazo")));
        Assert.False(navigationStore.IsModalOpen);
        Assert.False(vm.Reestructura.RechazarSolicitudCommand.CanExecute(Guid.NewGuid()));
    }

    [Fact]
    public async Task RechazarSolicitud_ConMotivo_MuestraConfirmacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito();
        var solicitudId = Guid.NewGuid();
        vm.Reestructura.Solicitudes.Add(new(solicitudId, vm.Credito.Id, "ExtensionPlazo", 3, 0, null, "Revisión", "Solicitada", "otro", new(2026, 10, 3)));
        vm.Reestructura.MotivoRechazo = "Sin sustento técnico";

        await vm.Reestructura.RechazarSolicitudCommand.ExecuteAsync(solicitudId);

        Assert.True(navigationStore.IsModalOpen);
        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    private static FilaCarteraDto FilaMora(int i) => new(
        CreditoId: Guid.NewGuid(),
        NumeroCredito: $"CRE-01-{i:000000}",
        ClienteId: Guid.NewGuid(),
        SaldoCapital: 1000m + i,
        DiasMora: 30 + i,
        Rango: "31-60",
        TotalAdeudado: 1100m + i);

    private static async Task EsperarCarteraAsync(CreditoCarteraViewModel vm, int filasEsperadas)
    {
        for (int i = 0; i < 200 && vm.TotalItems != filasEsperadas; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task CarteraVencida_PaginaOchoFilas_DeDiez()
    {
        var filas = Enumerable.Range(1, 10).Select(FilaMora).ToArray();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 10);

        Assert.Equal(10, vm.TotalItems);
        Assert.Equal(2, vm.TotalPages);
        Assert.Equal(8, vm.DisplayedItems.Count);
        Assert.Equal("CRE-01-000001", vm.DisplayedItems[0].NumeroCredito);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(2, vm.DisplayedItems.Count);
        Assert.Equal("CRE-01-000009", vm.DisplayedItems[0].NumeroCredito);
    }

    [Fact]
    public async Task CarteraVencida_Busqueda_FiltraPorNumero()
    {
        var filas = Enumerable.Range(1, 10).Select(FilaMora).ToArray();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 10);

        vm.SearchText = "000002";

        Assert.Equal(1, vm.TotalItems);
        Assert.Single(vm.DisplayedItems);
    }

    [Fact]
    public async Task OrdenarPor_DiasMora_OrdenaAscendenteYDescendente()
    {
        var filas = new[]
        {
            FilaMora(3),
            FilaMora(1),
            FilaMora(2),
        };
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 3);

        vm.OrdenarPorCommand.Execute("DiasMora");

        Assert.Equal(31, vm.DisplayedItems[0].DiasMora);
        Assert.Equal(33, vm.DisplayedItems[2].DiasMora);

        vm.OrdenarPorCommand.Execute("DiasMora");

        Assert.Equal(33, vm.DisplayedItems[0].DiasMora);
        Assert.False(vm.OrdenAscendente);
    }
}
