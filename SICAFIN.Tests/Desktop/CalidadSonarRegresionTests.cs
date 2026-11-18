using System.Collections;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop;

public sealed class CalidadSonarRegresionTests
{
    private static readonly int[] UnEntero = [1];
    private static readonly string[] PermisoLectura = [Permisos.AdminUsuarios];
    private sealed class EnumerablePersonalizado(bool conElemento) : IEnumerable
    {
        public bool EnumeradorLiberado { get; private set; }

        public IEnumerator GetEnumerator() => new Enumerador(this, conElemento);

        private sealed class Enumerador(EnumerablePersonalizado padre, bool conElemento) : IEnumerator, IDisposable
        {
            private int _estado;
            public object Current => "elemento";
            public bool MoveNext() => conElemento && _estado++ == 0;
            public void Reset() => _estado = 0;
            public void Dispose() => padre.EnumeradorLiberado = true;
        }
    }

    private sealed class ServicioQueFallaAlLiberar : IServiceProvider, IDisposable
    {
        public object? GetService(Type serviceType) => null;
        public void Dispose() => throw new InvalidOperationException("Fallo simulado Services");
    }

    private sealed class LoggerQueFallaAlLiberar : Serilog.ILogger, IDisposable
    {
        public void Write(Serilog.Events.LogEvent logEvent) => throw new InvalidOperationException("Fallo simulado Logger.Write");
        public void Dispose() => throw new InvalidOperationException("Fallo simulado Logger.Dispose");
    }

    private sealed class ConfigQueFallaAlLiberar : IConfigurationRoot, IDisposable
    {
        public string? this[string key] { get => null; set { } }
        public IEnumerable<IConfigurationProvider> Providers => [];
        public IEnumerable<IConfigurationSection> GetChildren() => [];
        public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken() => Substitute.For<Microsoft.Extensions.Primitives.IChangeToken>();
        public IConfigurationSection GetSection(string key) => Substitute.For<IConfigurationSection>();
        public void Reload() { }
        public void Dispose() => throw new InvalidOperationException("Fallo simulado Config.Dispose");
    }

    [Fact]
    public void Colecciones_TieneElementos_CubreNullICollectionYEnumerableConDispose()
    {
        Assert.False(Colecciones.TieneElementos(null));
        Assert.False(Colecciones.TieneElementos(Array.Empty<int>()));
        Assert.True(Colecciones.TieneElementos(UnEntero));

        var vacio = new EnumerablePersonalizado(conElemento: false);
        Assert.False(Colecciones.TieneElementos(vacio));
        Assert.True(vacio.EnumeradorLiberado);

        var conUno = new EnumerablePersonalizado(conElemento: true);
        Assert.True(Colecciones.TieneElementos(conUno));
        Assert.True(conUno.EnumeradorLiberado);
    }

    [Fact]
    public void BootstrapResult_Dispose_NoPropagaExcepcionesAlLiberarRecursos()
    {
        var result = new BootstrapResult(
            new ConfigQueFallaAlLiberar(),
            "Development",
            new LoggerQueFallaAlLiberar(),
            new ServicioQueFallaAlLiberar());

        var ex = Record.Exception(result.Dispose);

        Assert.Null(ex);
        Assert.True(result.Disposed);
    }

    [Fact]
    public void EntidadBase_IEquatableTipado_ComparaPorIdentidad()
    {
        EntidadBase rol = Rol.Crear("Auditor", PermisoLectura);
        EntidadBase otroRol = Rol.Crear("Cajero", PermisoLectura);

        Assert.True(rol.Equals(rol));
        Assert.False(rol.Equals(otroRol));
        Assert.False(rol.Equals((EntidadBase?)null));
    }

    [Fact]
    public void ExportadorReportes_ResolverCarpetaDestino_UsaDescargasOCarpetaPropiaSinTemp()
    {
        var raiz = Path.Combine(CarpetasPrueba.Raiz, "exportador-" + Guid.NewGuid().ToString("N"));
        var descargasExistente = Path.Combine(raiz, "Downloads");
        var descargasAusente = Path.Combine(raiz, "NoExiste");
        var localAppData = Path.Combine(raiz, "LocalAppData");
        try
        {
            Directory.CreateDirectory(descargasExistente);

            Assert.Equal(descargasExistente, ExportadorReportes.ResolverCarpetaDestino(descargasExistente, localAppData));

            var fallback = ExportadorReportes.ResolverCarpetaDestino(descargasAusente, localAppData);
            Assert.Equal(Path.Combine(localAppData, "Sicafin", "Reportes"), fallback);
            Assert.True(Directory.Exists(fallback));
        }
        finally
        {
            CarpetasPrueba.Liberar(raiz);
        }
    }

    [Fact]
    public async Task CreditoSolicitudViewModel_ValidadorPaso_EvaluaTodosLosCamposSinCortocircuito()
    {
        var producto = new ProductoCreditoDto(
            Id: Guid.NewGuid(), Nombre: "Microcrédito", Descripcion: null,
            TasaInteresAnual: 15.60m, TasaMoraAnual: 3m, MontoMinimo: 500m,
            MontoMaximo: 20000m, PlazoMaximoMeses: 36, RequiereGarante: false, Activo: true,
            BaseMoraAnualDias: 365);
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso([producto]));
        using var nav = new NavigationStore();
        var vm = new CreditoSolicitudViewModel(mediador, CreditoFase7Datos.Sesion(), nav, Substitute.For<IDialogService>());
        for (int i = 0; i < 100 && vm.Productos.Count == 0; i++) await Task.Delay(20);

        vm.ProductoId = Guid.Empty;
        Assert.False(vm.ValidadorPaso(0));
        Assert.False(vm.ValidadorPaso(1));
        Assert.NotEmpty(vm.GetErrors("ProductoId"));

        vm.ProductoId = producto.Id;
        vm.MontoSolicitado = 0m;
        vm.PlazoMeses = 0;
        Assert.False(vm.ValidadorPaso(1));
        Assert.NotEmpty(vm.GetErrors("MontoSolicitado"));
        Assert.NotEmpty(vm.GetErrors("PlazoMeses"));

        Assert.True(vm.ValidadorPaso(2));
        Assert.True(vm.ValidadorPaso(3));
    }

    [Fact]
    public void VentanillaViewModel_ValidadorPaso_EvaluaMontoYDescripcionSimultaneamente()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        using var nav = new NavigationStore();
        var vm = new VentanillaViewModel(mediador, CajaCalidadFase10Datos.Sesion(), nav);
        vm.TipoMovimiento = "Ajuste";
        vm.MontoMovimiento = 0m;
        vm.DescripcionMovimiento = string.Empty;

        Assert.True(vm.ValidadorPaso(0));
        Assert.False(vm.ValidadorPaso(1));
        Assert.NotEmpty(vm.GetErrors("MontoMovimiento"));
        Assert.NotEmpty(vm.GetErrors("DescripcionMovimiento"));
    }

    [Fact]
    public Task SetupGuide_RenderMenuYNavegacionDePasos_RecorreYFinalizaSinErrores() => HeadlessAvalonia.EjecutarAsync(() =>
    {
        var guide = new SetupGuide();
        var window = new Window { Width = 1200, Height = 800, Content = guide };
        try
        {
            window.Show();
            guide.IsVisible = true;
            Dispatcher.UIThread.RunJobs();

            var botonesInicio = guide.GetVisualDescendants().OfType<Button>().ToList();
            var botonPrincipal = botonesInicio.First(b => Equals(b.Tag, "main"));
            Assert.True(botonPrincipal.IsEnabled);

            botonPrincipal.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            var siguiente = guide.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Siguiente →"));
            siguiente.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            var atras = guide.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Atrás"));
            atras.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            var salir = guide.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, "Salir"));
            salir.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.False(guide.IsVisible);
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;
    });
}
