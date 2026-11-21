using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.ViewModels;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Presentation.Converters;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.Views.Socios;
using SICAFIN.Desktop.Views.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

/// <summary>
/// P1 entity-list: converters de avatar/rail/orden y orden client-side del padrón.
/// </summary>
public sealed class SociosEntityListTests
{
    [Fact]
    public Task Padron_AvisoDeConsultaFallidaEsLegibleEnVentanaEstrecha() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var nav = new NavigationStore();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Fallido(DomainError.Invalid("Consulta de prueba")));
        var vm = new SociosListViewModel(mediador, SociosFase6Datos.Sesion(), nav);
        var vista = new SociosListView { DataContext = vm };
        var ventana = new Window { Content = vista, Width = 560, Height = 600 };
        try
        {
            ventana.Show();
            await vm.CargaActual;
            Dispatcher.UIThread.RunJobs();
            ventana.UpdateLayout();

            var aviso = vista.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.Text?.StartsWith("No se pudo actualizar el padrón", StringComparison.Ordinal) == true);
            Assert.True(vm.ConsultaFallida);
            Assert.True(aviso.IsEffectivelyVisible);
            Assert.Equal(TextWrapping.Wrap, aviso.TextWrapping);
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(aviso));
            Assert.InRange(aviso.Bounds.Right, 0, vista.Bounds.Width);
        }
        finally { ventana.Close(); }
    });

    [Fact]
    public async Task SelectorSocios_ConsultaSoloLaPaginaYBuscaEnApplication()
    {
        var mediador = Substitute.For<IMediator>();
        var socios = Enumerable.Range(1, 13).Select(i => new SocioOperativoDto(Guid.NewGuid(), $"CLI-{i:D3}", $"{i}", $"Socio {i}", "Activo")).ToArray();
        mediador.Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var q = call.Arg<BuscarSociosOperativos>();
            var filtrados = socios.Where(s => string.IsNullOrEmpty(q.Busqueda) || s.NumeroCliente.Contains(q.Busqueda)).ToArray();
            return Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(new(filtrados.Skip((q.Pagina - 1) * 6).Take(6).ToArray(), filtrados.Length, q.Pagina, 6, (int)Math.Ceiling(filtrados.Length / 6d)));
        });
        using var nav = new NavigationStore();
        SocioOperativoDto? seleccionado = null;
        var vm = new SocioSelectorDialogViewModel(mediador, nav, s => seleccionado = s);
        await vm.CargaActual;
        Assert.Equal(6, vm.DisplayedItems.Count);
        await mediador.Received(1).Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>());
        vm.NextPageCommand.Execute(null); await vm.CargaActual;
        Assert.Equal(2, vm.CurrentPage); Assert.Equal(7, vm.ShowingFrom);
        vm.SearchText = "CLI-013"; await vm.CargaActual;
        Assert.Equal(1, vm.CurrentPage);
        vm.SeleccionarCommand.Execute(Assert.Single(vm.DisplayedItems));
        Assert.Equal("CLI-013", seleccionado?.NumeroCliente);
    }

    [Fact]
    public async Task SelectorSocios_DescartaRespuestaAnteriorYPermiteReintentarError()
    {
        var mediador = Substitute.For<IMediator>();
        var anterior = new TaskCompletionSource<Resultado<ListaPaginada<SocioOperativoDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var socio = new SocioOperativoDto(Guid.NewGuid(), "CLI-2", "2", "Socio actual", "Activo");
        mediador.Send(Arg.Any<BuscarSociosOperativos>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var q = call.Arg<BuscarSociosOperativos>();
            if (string.IsNullOrEmpty(q.Busqueda)) return anterior.Task;
            return Task.FromResult(Resultado<ListaPaginada<SocioOperativoDto>>.Exitoso(new([socio], 1, 1, 6, 1)));
        });
        using var nav = new NavigationStore();
        var vm = new SocioSelectorDialogViewModel(mediador, nav, _ => { });
        var cargaAnterior = vm.CargaActual;
        vm.SearchText = "actual"; await vm.CargaActual;
        anterior.SetResult(Resultado<ListaPaginada<SocioOperativoDto>>.Fallido(DomainError.Invalid("Error antiguo")));
        await cargaAnterior;
        Assert.Equal(socio, Assert.Single(vm.DisplayedItems));
        Assert.Empty(vm.ErrorMessage);
    }

    [Fact]
    public Task Pantalla_AdaptaTarjetasYConservaPaginacionDentroDeLaTabla()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediador = Substitute.For<IMediator>();
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000001");
        var conteos = new Dictionary<string, int> { ["Activo"] = 15, ["Pendiente"] = 1, ["Suspendido"] = 1, ["Retirado"] = 1 };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(call => ResultadoPaginado(call.Arg<ListarClientes>(), socio, 18, conteos));
        mediador.Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ResumenSociosDto>.Exitoso(new(18, 15, 1, 1, 0, 0, 1)));
        using var nav = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), nav);
        await vm.CargaActual;
        var view = new SociosListView { DataContext = vm };
        var window = new Window { Width = 1500, Height = 850, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var tarjetas = view.FindControl<UniformGrid>("ResumenGrid")!;
            Assert.Equal(4, tarjetas.Columns);
            Assert.Equal(4, tarjetas.Children.Count);
            Assert.Equal(1, ((Border)tarjetas.Children[0]).BorderThickness.Right);
            Assert.Equal(0, ((Border)tarjetas.Children[3]).BorderThickness.Right);
            var tabla = view.FindControl<StandardTable>("SociosTable")!;
            var pie = Assert.IsType<PaginationControl>(tabla.Footer);
            Assert.True(pie.IsEffectivelyVisible);
            Assert.Same(vm, pie.DataContext);
            window.Width = 600; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(2, tarjetas.Columns);
            Assert.Equal(1, ((Border)tarjetas.Children[0]).BorderThickness.Bottom);
            var siguiente = pie.GetVisualDescendants().OfType<Button>().Single(b => ReferenceEquals(b.Command, vm.NextPageCommand));
            siguiente.Command!.Execute(null);
            await vm.NextPageCommand.ExecutionTask!;
            Assert.Equal(2, vm.CurrentPage);
            window.Width = 1500; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(4, tarjetas.Columns);
        }
        finally { window.Close(); }
    });

    [Fact]
    public async Task Resumen_CuentaTodoElPadronYNoCambiaAlPasarDePagina()
    {
        var mediador = Substitute.For<IMediator>();
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000001");
        var conteos = new Dictionary<string, int> { ["Activo"] = 300, ["Pendiente"] = 1, ["Suspendido"] = 1,
            ["Rechazado"] = 1, ["Cerrado"] = 1, ["Retirado"] = 1 };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(call => ResultadoPaginado(call.Arg<ListarClientes>(), socio, 305, conteos));
        mediador.Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ResumenSociosDto>.Exitoso(new(305, 300, 1, 1, 1, 1, 1)));
        using var nav = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), nav);
        await vm.CargaActual;

        Assert.Equal("305", vm.TotalPadron);
        Assert.Equal("300", vm.TotalActivos);
        Assert.Equal("1", vm.TotalRetirados);
        await vm.NextPageCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.CurrentPage);
        Assert.Equal("305", vm.TotalPadron);
        Assert.Equal("300", vm.TotalActivos);
        Assert.Single(vm.Socios);
        await mediador.Received(1).Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Is<ListarClientes>(q => q.TamanoPagina == 1), Arg.Any<CancellationToken>());

        vm.Busqueda = "Ana";
        await vm.BuscarCommand.ExecuteAsync(null);
        Assert.Equal("305", vm.TotalPadron);
        await mediador.Received(2).Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResumenConTotalesIncoherentes_NoPublicaCifrasParciales()
    {
        var mediador = Substitute.For<IMediator>();
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000001");
        var conteos = new Dictionary<string, int> { ["Activo"] = 300, ["Pendiente"] = 1 };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(call => ResultadoPaginado(call.Arg<ListarClientes>(), socio, 305, conteos));
        mediador.Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ResumenSociosDto>.Exitoso(new(305, 300, 1, 0, 0, 0, 0)));
        using var nav = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), nav);
        await vm.CargaActual;

        Assert.True(vm.ResumenNoDisponible);
        Assert.Equal("—", vm.TotalPadron);
        Assert.True(vm.MostrarResultados);
    }

    [Fact]
    public async Task ResumenFallido_NoImpideConsultarLaListaNiMuestraCerosFalsos()
    {
        var mediador = Substitute.For<IMediator>();
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000001");
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(new ListaPaginada<ClienteDto>([socio], 1, 1, 8, 1)));
        mediador.Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ResumenSociosDto>.Fallido(DomainError.Invalid("No disponible")));
        using var nav = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), nav);
        await vm.CargaActual;

        Assert.True(vm.ResumenNoDisponible);
        Assert.Equal("—", vm.TotalPadron);
        Assert.True(vm.MostrarResultados);
        Assert.Single(vm.Socios);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public async Task Ficha_RegresaAlFiltroYPaginaVigentes(bool breadcrumb, bool cambiaSesion, bool yaNoCoincide)
    {
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000012");
        var otro = Cliente("Ana", "Acosta", "CLI-01-000011");
        var mediador = Substitute.For<IMediator>();
        SociosFase6Datos.Preparar(mediador, socio);
        var ocultarSocio = false;
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var consulta = call.Arg<ListarClientes>();
            ClienteDto[] filas = consulta.Pagina == 2 && !ocultarSocio ? [otro, socio] : [otro];
            return Resultado<ListaPaginada<ClienteDto>>.Exitoso(new(filas, 12, consulta.Pagina, consulta.TamanoPagina, 2));
        });
        mediador.Send(Arg.Any<ObtenerResumenSocios>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ResumenSociosDto>.Exitoso(new(12, 12, 0, 0, 0, 0, 0)));

        var sesion = SociosFase6Datos.Sesion();
        using var navegacion = new NavigationStore();
        var fabrica = Substitute.For<IViewModelFactory>();
        fabrica.Crear<SociosListViewModel>().Returns(_ => new SociosListViewModel(mediador, sesion, navegacion, iniciarCarga: false));
        fabrica.Crear<SocioFichaViewModel>().Returns(_ => new SocioFichaViewModel(mediador, sesion, navegacion, new DialogService(mediador, navegacion)));
        var panel = new SidebarViewModel(sesion.Codigo, sesion.Rol, ruta => PermisosPorRuta.PuedeNavegar(ruta, sesion.Tiene));
        var navegador = new ShellNavigator(navegacion, panel, fabrica, sesion.Codigo, sesion.Rol, sesion.Tiene);
        navegacion.NavegacionSolicitada += (ruta, parametro) => Assert.True(navegador.NavegarA(ruta, parametro, out _));

        Assert.True(navegador.NavegarA(Rutas.PadronClientes, null, out _));
        var padron = Assert.IsType<SociosListViewModel>(navegacion.CurrentViewModel);
        await padron.CargaActual;
        padron.Busqueda = "Ana";
        padron.EstadoFiltro = "Activo";
        await padron.BuscarCommand.ExecuteAsync(null);
        await padron.NextPageCommand.ExecuteAsync(null);
        padron.OrdenarPorCommand.Execute(nameof(ClienteDto.NumeroCliente));
        padron.OrdenarPorCommand.Execute(nameof(ClienteDto.NumeroCliente));
        padron.Seleccionado = socio;
        padron.VerFichaCommand.Execute(null);
        var ficha = Assert.IsType<SocioFichaViewModel>(navegacion.CurrentViewModel);
        await ficha.CargaActual;
        Assert.Equal(socio.Id, ficha.Detalle?.Id);

        if (cambiaSesion) sesion.Iniciar(sesion.Sesion! with { });
        ocultarSocio = yaNoCoincide;
        mediador.ClearReceivedCalls();
        if (breadcrumb) ficha.NavegarRutaCommand.Execute("Socios");
        else ficha.VolverCommand.Execute(null);

        var retorno = Assert.IsType<SociosListViewModel>(navegacion.CurrentViewModel);
        await retorno.CargaActual;
        var consultaRetorno = Assert.Single(mediador.ReceivedCalls()
            .Select(c => c.GetArguments().FirstOrDefault()).OfType<ListarClientes>());

        Assert.Equal(cambiaSesion ? null : "Ana", consultaRetorno.Busqueda);
        Assert.Equal(cambiaSesion ? null : "Activo", consultaRetorno.Estado);
        Assert.Equal(cambiaSesion ? 1 : 2, consultaRetorno.Pagina);
        Assert.Equal(cambiaSesion ? null : nameof(ClienteDto.NumeroCliente), retorno.ColumnaOrden);
        Assert.Equal(cambiaSesion, retorno.OrdenAscendente);
        Assert.Equal(cambiaSesion || yaNoCoincide ? null : socio.Id, retorno.Seleccionado?.Id);
    }

    private static Resultado<ListaPaginada<ClienteDto>> ResultadoPaginado(
        ListarClientes consulta, ClienteDto socio, int total, IReadOnlyDictionary<string, int> conteos)
    {
        var cantidad = consulta.Estado is null ? total : conteos.GetValueOrDefault(consulta.Estado);
        return Resultado<ListaPaginada<ClienteDto>>.Exitoso(new ListaPaginada<ClienteDto>(
            cantidad == 0 ? [] : [socio], cantidad, consulta.Pagina, consulta.TamanoPagina,
            (int)Math.Ceiling(cantidad / (double)consulta.TamanoPagina)));
    }

    private static ClienteDto Cliente(string nombres, string apellidos, string numeroCliente) => new(
        Id: Guid.NewGuid(),
        NumeroCliente: numeroCliente,
        NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula",
        Nombres: nombres,
        Apellidos: apellidos,
        NombreCompleto: $"{nombres} {apellidos}",
        FechaNacimiento: new DateOnly(1990, 5, 12),
        Genero: null,
        Estado: "Activo",
        Calle: null,
        Numero: null,
        Ciudad: "Cuenca",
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

    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    [InlineData(1600)]
    public Task PadronConNombresLargosAlineaColumnasYAprovechaElAncho(int ancho) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>();
        var socio = Cliente("María Fernanda del Carmen", "Benalcázar Villavicencio", "CLI-01-000100") with { Celular = "0994440100", Ciudad = "Samborondón" };
        m.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>()).Returns(call => ResultadoPaginado(call.Arg<ListarClientes>(), socio, 1,
            new Dictionary<string, int> { ["Activo"] = 1 }));
        var sesion = new SesionActual();
        sesion.Iniciar(new SICAFIN.Application.Seguridad.Dtos.SesionDto(
            Guid.NewGuid(), "test", "Usuario", Guid.NewGuid(), "Oficial",
            [SICAFIN.Domain.Seguridad.Permisos.ClientesCrear], DateTime.UtcNow));
        using var nav = new NavigationStore(); var vm = new SociosListViewModel(m, sesion, nav); await vm.CargaActual;
        var view = new SociosListView { DataContext = vm };
        var w = new Window { Width = ancho, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            w.Show(); Dispatcher.UIThread.RunJobs(); w.UpdateLayout();
            var header = view.FindControl<Grid>("PadronHeader")!;
            var row = Assert.Single(view.GetVisualDescendants().OfType<Grid>(), g => g.Name == "PadronRow");
            for (var i = 0; i < 7; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.Equal(16, row.ColumnSpacing); Assert.True(row.ColumnDefinitions[1].ActualWidth > 270);
            var title = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == socio.NombreCompleto);
            Assert.Equal(Avalonia.Media.TextWrapping.Wrap, title.TextWrapping);
            var pageHeader = Assert.Single(view.GetVisualDescendants().OfType<SICAFIN.Desktop.Controls.Layout.PageHeader>());
            Assert.Equal(pageHeader.FindControl<Button>("PrimaryButton")!.Bounds.Height, pageHeader.FindControl<Button>("SecondaryButton")!.Bounds.Height);
            Assert.InRange(view.Bounds.Width, 1, w.ClientSize.Width + 1);
        }
        finally { w.Close(); vm.Desactivar(); }
    });

    [Fact]
    public void Iniciales_NombreCompleto_DevuelveDosLetras()
    {
        var resultado = InicialesConverter.Instancia.Convert("María Pérez", typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("MP", resultado);
    }

    [Fact]
    public void Iniciales_Vacio_DevuelveInterrogante()
    {
        var resultado = InicialesConverter.Instancia.Convert("   ", typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("?", resultado);
    }

    [Fact]
    public void OrdenColumna_MismaColumnaAscendente_MuestraFlechaArriba()
    {
        var resultado = OrdenColumnaConverter.Instancia.Convert(
            ["NombreCompleto", true], typeof(bool), "NombreCompleto:Asc", CultureInfo.InvariantCulture);

        Assert.Equal(true, resultado);
    }

    [Fact]
    public void OrdenColumna_OtraColumna_OcultaFlecha()
    {
        var resultado = OrdenColumnaConverter.Instancia.Convert(
            ["NumeroCliente", true], typeof(bool), "NombreCompleto:Asc", CultureInfo.InvariantCulture);

        Assert.Equal(false, resultado);
    }

    [Fact]
    public async Task OrdenarPor_Nombre_OrdenaPaginaAscendenteYDescendente()
    {
        var mediador = Substitute.For<IMediator>();
        var socios = new[]
        {
            Cliente("Carlos", "Zambrano", "CLI-01-000003"),
            Cliente("Ana", "Aguilar", "CLI-01-000001"),
            Cliente("Bruno", "Mora", "CLI-01-000002"),
        };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>(socios, 3, 1, 12, 1)));
        using var navigationStore = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), navigationStore);
        await vm.BuscarCommand.ExecuteAsync(null);

        vm.OrdenarPorCommand.Execute("NombreCompleto");

        Assert.Equal("Ana Aguilar", vm.Socios[0].NombreCompleto);
        Assert.Equal("Bruno Mora", vm.Socios[1].NombreCompleto);

        vm.OrdenarPorCommand.Execute("NombreCompleto");

        Assert.Equal("Carlos Zambrano", vm.Socios[0].NombreCompleto);
        Assert.False(vm.OrdenAscendente);
    }

    [Fact]
    public async Task VerFicha_ClicsRepetidos_SolicitanUnaSolaNavegacion()
    {
        var socio = Cliente("Ana", "Aguilar", "CLI-01-000001");
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>([socio], 1, 1, 8, 1)));
        using var navigationStore = new NavigationStore();
        var navegaciones = 0;
        navigationStore.NavegacionSolicitada += (_, _) => navegaciones++;
        var vm = new SociosListViewModel(mediador, new SesionActual(), navigationStore);
        await vm.CargaActual;
        vm.Seleccionado = socio;

        vm.VerFichaCommand.Execute(null);
        vm.VerFichaCommand.Execute(null);
        vm.VerFichaCommand.Execute(null);

        Assert.Equal(1, navegaciones);
        Assert.False(vm.VerFichaCommand.CanExecute(null));
    }
}
