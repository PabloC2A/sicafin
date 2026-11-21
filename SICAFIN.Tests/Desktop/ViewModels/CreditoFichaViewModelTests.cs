using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.Views.Creditos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoFichaViewModelTests
{
    [Fact]
    public void NuevaSolicitud_SeOcultaYNoNavegaSinPermiso_TrasCambiarSesion()
        => HeadlessAvalonia.Ejecutar(() =>
        {
            var sesion = CreditoFase7Datos.Sesion(Permisos.CreditosConsultar);
            var soloConsulta = sesion.Sesion!;
            using var nav = new NavigationStore();
            var rutas = new List<string>();
            nav.NavegacionSolicitada += (ruta, _) => rutas.Add(ruta);
            var vm = new CreditoFichaViewModel(Substitute.For<IMediator>(), sesion,
                Substitute.For<IServicioReportes>(), nav, Substitute.For<IDialogService>());
            var vista = new CreditoFichaView { DataContext = vm };
            var ventana = new Window { Content = vista, Width = 900, Height = 700 };
            vm.Activar();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var encabezado = vista.GetVisualDescendants().OfType<PageHeader>().Single();
                var boton = encabezado.FindControl<Button>("PrimaryButton")!;

                Assert.False(boton.IsEffectivelyVisible);
                vm.IrSolicitudCommand.Execute(null);
                Assert.Empty(rutas);

                sesion.Iniciar(soloConsulta with { Permisos = [Permisos.CreditosConsultar, Permisos.CreditosSolicitar] });
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsEffectivelyVisible);
                vm.IrSolicitudCommand.Execute(null);
                Assert.Equal(Rutas.SolicitudCredito, Assert.Single(rutas));

                sesion.Iniciar(soloConsulta);
                Dispatcher.UIThread.RunJobs();
                Assert.False(boton.IsEffectivelyVisible);
                vm.IrSolicitudCommand.Execute(null);
                Assert.Single(rutas);
            }
            finally
            {
                ventana.Close();
                vm.Desactivar();
            }
        });

    [Fact]
    public void Desembolso_SolicitaSuRutaConPermisoDeDesembolsarAunqueNoPuedaAprobar()
    {
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.CreditosConsultar, Permisos.CreditosDesembolsar);
        var vm = new CreditoFichaViewModel(Substitute.For<IMediator>(), sesion,
            Substitute.For<IServicioReportes>(), nav, Substitute.For<IDialogService>())
        {
            Credito = Credito("Aprobado")
        };
        var rutas = new List<(string Ruta, object? Parametro)>();
        nav.NavegacionSolicitada += (ruta, parametro) => rutas.Add((ruta, parametro));
        vm.IrAprobacionCommand.Execute(null);
        vm.IrDesembolsoCommand.Execute(null);
        var destino = Assert.Single(rutas);
        Assert.Equal(Rutas.DesembolsoCredito, destino.Ruta);
        Assert.Equal(vm.Credito.Id, Assert.IsType<CreditoParams>(destino.Parametro).CreditoId);
    }

    [Fact]
    public void CreditoPagado_AbreLosAjustesDesdeFicha_ConConsultaYAprobacion()
    {
        using var nav = new NavigationStore();
        var sesion = CreditoFase7Datos.Sesion(Permisos.CreditosConsultar, Permisos.CreditosAprobar);
        var vm = new CreditoFichaViewModel(Substitute.For<IMediator>(), sesion,
            Substitute.For<IServicioReportes>(), nav, Substitute.For<IDialogService>())
        {
            Credito = Credito("Pagado") with
            {
                UltimoPagoReversible = new("Pago", 25m, 25m, 0m, 0m, new(2026, 10, 3), sesion.UsuarioId, null) { Secuencia = 2 },
            }
        };
        var rutas = new List<(string Ruta, object? Parametro)>();
        nav.NavegacionSolicitada += (ruta, parametro) => rutas.Add((ruta, parametro));

        Assert.False(vm.PuedeCobrar);
        Assert.True(vm.PuedeAbrirCobranza);
        vm.CobrarCommand.Execute(null);

        var destino = Assert.Single(rutas);
        Assert.Equal(Rutas.AjustesCobranzaCredito, destino.Ruta);
        Assert.Equal(vm.Credito.Id, Assert.IsType<CreditoParams>(destino.Parametro).CreditoId);

        sesion.Iniciar(sesion.Sesion! with { Permisos = [Permisos.CreditosConsultar] });
        Assert.False(vm.PuedeAbrirCobranza);
        vm.CobrarCommand.Execute(null);
        Assert.Single(rutas);
    }

    private static CreditoDto Credito(string estado = "Activo") => new(
        Id: Guid.NewGuid(), NumeroCredito: "CRE-01-000123", ClienteId: Guid.NewGuid(),
        ProductoCreditoId: Guid.NewGuid(), MontoSolicitado: 5000m, MontoAprobado: 5000m,
        TasaAnual: 15.60m, PlazoMeses: 24, Estado: estado,
        FechaSolicitud: new DateOnly(2026, 3, 1), FechaAprobacion: new DateOnly(2026, 3, 5),
        FechaDesembolso: new DateOnly(2026, 3, 6), SaldoCapital: 4200m,
        Cuotas:
        [
            new CuotaDto(1, new DateOnly(2026, 4, 5), 200m, 25m, 225m, "Pagada"),
            new CuotaDto(2, new DateOnly(2026, 5, 5), 200m, 25m, 225m, "Pendiente"),
        ],
        Garantes: [], Garantias: [], Transacciones: []);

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

    private static CreditoFichaViewModel CrearFicha(
        IMediator mediador, NavigationStore navigationStore, IDialogService? dialogos = null)
        => new(mediador, CreditoFase7Datos.Sesion(), Substitute.For<IServicioReportes>(),
            navigationStore, dialogos ?? Substitute.For<IDialogService>());

    private static void ConfigurarCargaExitosa(IMediator mediador, CreditoDto credito)
    {
        mediador.Send(Arg.Any<ObtenerCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CreditoDto>.Exitoso(credito));
        mediador.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<SocioOperativoDto>.Exitoso(Titular().AOperativo()));
        mediador.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso([]));
    }

    private static async Task EsperarCreditoAsync(CreditoFichaViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Credito is null; i++)
        {
            await Task.Delay(25);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Buscar_FallaLaConsulta_ConservaFichaYBloqueaCobro(bool excepcion)
    {
        var credito = Credito();
        var mediador = Substitute.For<IMediator>();
        if (excepcion)
            mediador.Send(Arg.Any<ObtenerCreditoPorNumero>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<Resultado<CreditoDto>>(new InvalidOperationException("Consulta no disponible")));
        else
            mediador.Send(Arg.Any<ObtenerCreditoPorNumero>(), Arg.Any<CancellationToken>())
                .Returns(Resultado<CreditoDto>.Fallido(DomainError.NotFound("Crédito", "CRE-01-999999")));
        using var nav = new NavigationStore();
        var vm = CrearFicha(mediador, nav);
        vm.Credito = credito;
        vm.BusquedaNumeroCredito = "CRE-01-999999";
        await vm.BuscarCommand.ExecuteAsync(null);
        Assert.Equal(credito.Id, vm.Credito?.Id);
        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.PuedeCobrar);
    }

    [Fact]
    public async Task Buscar_SinConsultaPrevia_RecuperaCreditoPorNumero()
    {
        var credito = Credito();
        var mediador = Substitute.For<IMediator>();
        ConfigurarCargaExitosa(mediador, credito);
        mediador.Send(Arg.Any<ObtenerCreditoPorNumero>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CreditoDto>.Exitoso(credito));
        using var nav = new NavigationStore();
        var vm = CrearFicha(mediador, nav);
        vm.BusquedaNumeroCredito = " cre-01-000123 ";
        await vm.BuscarCommand.ExecuteAsync(null);
        Assert.Equal(credito.Id, vm.Credito?.Id);
        Assert.Equal(credito.ClienteId, vm.Credito?.ClienteId);
        Assert.Equal("María Pérez", vm.EncabezadoNombre);
        await mediador.Received(1).Send(Arg.Is<ObtenerCreditoPorNumero>(q => q.NumeroCredito == "cre-01-000123"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Buscar_NumeroVacio_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.BusquedaNumeroCredito = "   ";

        await vm.BuscarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Ingrese un número de operación de crédito (ej: CRE-01-000001).",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task CargarPorId_Exito_PueblaFichaCuotasYAccesos()
    {
        var credito = Credito();
        var mediador = Substitute.For<IMediator>();
        ConfigurarCargaExitosa(mediador, credito);
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.CargarPorId(credito.Id);
        await EsperarCreditoAsync(vm);

        Assert.NotNull(vm.Credito);
        Assert.Equal(2, vm.Cuotas.Count);
        Assert.Equal("María Pérez", vm.EncabezadoNombre);
        Assert.Equal("success", vm.BadgeKind);
        Assert.True(vm.PuedeCobrar);
        Assert.False(vm.PuedeAprobar);
    }

    [Theory]
    [InlineData("Solicitado", "pending")]
    [InlineData("Aprobado", "active")]
    [InlineData("Activo", "success")]
    [InlineData("Rechazado", "cancelled")]
    public void BadgeKind_SegunEstado_EvaluaCorrectamente(string estado, string esperado)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.Credito = Credito(estado);

        Assert.Equal(esperado, vm.BadgeKind);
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

    [Fact]
    public async Task ExportarTablaPdf_SinCredito_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);

        await vm.ExportarTablaPdfCommand.ExecuteAsync(null);

        Assert.Equal(
            "Consulte un crédito primero para generar su tabla de amortización.",
            navigationStore.MensajeNotificacion);
    }
    [Fact]
    public void VolverAFicha_DevuelveElContextoDelSocio()
    {
        using var nav = new NavigationStore();
        var vm = new CreditoFichaViewModel(Substitute.For<IMediator>(), CreditoFase7Datos.Sesion(),
            Substitute.For<IServicioReportes>(), nav, Substitute.For<IDialogService>());
        var contexto = new SICAFIN.Desktop.Navigation.Models.SocioFichaContext(Guid.NewGuid(), 1);
        string? ruta = null; object? parametro = null;
        nav.NavegacionSolicitada += (r, p) => { ruta = r; parametro = p; };
        vm.EstablecerOrigenSocio(contexto); vm.VolverAFichaSocioCommand.Execute(null);
        Assert.True(vm.TieneOrigenSocio);
        Assert.Equal(SICAFIN.Desktop.Navigation.Routes.Rutas.FichaSocio, ruta);
        Assert.Equal(contexto, parametro);
    }
}
