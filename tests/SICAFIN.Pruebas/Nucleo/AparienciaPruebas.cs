using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Collection("TemaGlobalAvalonia")]
[Trait("Categoria", "Escritorio")]
public sealed class AparienciaPruebas
{
    [Fact]
    public void ServicioApariencia_PorDefectoUsaClaroYPersisteCambioDeModo()
    {
        var carpeta = CrearCarpetaTemporal();
        try
        {
            var ruta = Path.Combine(carpeta, "apariencia.json");
            using (var inicial = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Claro, inicial.Modo);
                Assert.Null(inicial.EstablecerModo(ModoApariencia.Oscuro));
            }

            using (var recargadoOscuro = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Oscuro, recargadoOscuro.Modo);
                Assert.Null(recargadoOscuro.EstablecerModo(ModoApariencia.Sistema));
            }

            using (var recargadoSistema = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Sistema, recargadoSistema.Modo);
            }

            File.WriteAllText(ruta, """{"Mode":"Dark"}""");
            using (var legadoOscuro = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Oscuro, legadoOscuro.Modo);
            }

            File.WriteAllText(ruta, """{"Mode":"System"}""");
            using (var legadoSistema = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Sistema, legadoSistema.Modo);
            }

            File.WriteAllText(ruta, "{json-invalido");
            using (var corrupto = new ServicioApariencia(ruta))
            {
                Assert.Equal(ModoApariencia.Claro, corrupto.Modo);
            }
        }
        finally
        {
            EliminarCarpetaTemporal(carpeta);
        }
    }

    [Theory]
    [InlineData(true, PlatformThemeVariant.Dark, "Light")]
    [InlineData(false, PlatformThemeVariant.Light, "Dark")]
    [InlineData(null, PlatformThemeVariant.Dark, "Dark")]
    [InlineData(null, PlatformThemeVariant.Light, "Light")]
    [InlineData(null, null, "Light")]
    public void ServicioApariencia_ResolverTemaSistema_PriorizaPreferenciaWindowsYRespaldaConPlataforma(
        bool? appsUsaTemaClaro,
        PlatformThemeVariant? plataforma,
        string esperado)
    {
        var temaEsperado = esperado == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var temaResuelto = ServicioApariencia.ResolverTemaSistema(appsUsaTemaClaro, plataforma);
        Assert.Equal(temaEsperado, temaResuelto);
    }

    [Fact]
    public void ServicioApariencia_ArchivoExcedeTamanoMaximo_UsaModoClaroSinFallar()
    {
        var carpeta = CrearCarpetaTemporal();
        try
        {
            var ruta = Path.Combine(carpeta, "apariencia.json");
            File.WriteAllText(ruta, new string(' ', ArchivoPreferencias.TamanoMaximoBytes + 64) + """{"Modo":"Oscuro"}""");

            using var servicio = new ServicioApariencia(ruta);
            Assert.Equal(ModoApariencia.Claro, servicio.Modo);
        }
        finally
        {
            EliminarCarpetaTemporal(carpeta);
        }
    }

    [Fact]
    public Task ServicioApariencia_CambioDeTemaDelSistemaPorEvento_ActualizaYSeDetieneAlLiberar() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var temaOriginal = aplicacion.RequestedThemeVariant;
            var detector = new DetectorTemaSistemaFalso(usaTemaClaro: false);
            var servicio = new ServicioApariencia(almacen: null, detector);
            try
            {
                Assert.Null(servicio.EstablecerModo(ModoApariencia.Sistema));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Dark, aplicacion.RequestedThemeVariant);
                Assert.True(detector.ObservacionActiva);

                detector.CambiarYNotificar(usaTemaClaro: true);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);

                servicio.Dispose();
                Assert.False(detector.ObservacionActiva);

                detector.CambiarYNotificar(usaTemaClaro: false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);
            }
            finally
            {
                servicio.Dispose();
                aplicacion.RequestedThemeVariant = temaOriginal ?? ThemeVariant.Light;
            }

            return true;
        });

    [Fact]
    public void ServicioApariencia_ErrorAlGuardar_AplicaTemaYRetornaAdvertencia()
    {
        var carpeta = CrearCarpetaTemporal();
        try
        {
            // Pasar la carpeta existente como destino de archivo fuerza IOException/UnauthorizedAccessException al reemplazar.
            using var servicio = new ServicioApariencia(carpeta);
            var advertencia = servicio.EstablecerModo(ModoApariencia.Oscuro);

            Assert.Equal(ModoApariencia.Oscuro, servicio.Modo);
            Assert.False(string.IsNullOrWhiteSpace(advertencia));
            Assert.Contains("no pudo guardarse", advertencia, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            EliminarCarpetaTemporal(carpeta);
        }
    }

    [Fact]
    public Task DialogoApariencia_EnVentanaPrincipal_CambiaTemaClaroOscuroYSistemaYConservaAccesoClaro() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            var temaOriginal = aplicacion.RequestedThemeVariant;
            var carpeta = CrearCarpetaTemporal();
            var ruta = Path.Combine(carpeta, "apariencia.json");
            var windowsUsaClaro = false;

            using var transporte = new SocketsHttpHandler();
            using var servicioApariencia = new ServicioApariencia(ruta, () => windowsUsaClaro);
            using var composicion = new Composicion(transporte, null, servicioApariencia);
            var modelo = composicion.ModeloPrincipal;
            var ventana = composicion.CrearVentanaPrincipal();

            try
            {
                servicioApariencia.Aplicar();
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                modelo.EstaAutenticado = true;
                modelo.Pantallas = composicion.Catalogo.Pantallas;
                modelo.AbrirSeccionCommand.Execute("Institución");
                modelo.AbrirAparienciaCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                var accesoPortada = ventana.GetVisualDescendants().OfType<Button>()
                    .First(b => b.Classes.Contains("acceso-portada"));
                Assert.False(accesoPortada.IsEffectivelyEnabled);
                Assert.Equal(1d, accesoPortada.Opacity);
                var presentadorPortada = accesoPortada.GetVisualDescendants().OfType<ContentPresenter>()
                    .First(p => p.Name == "PART_ContentPresenter");
                if (presentadorPortada.Background is not null)
                {
                    Assert.Equal(Colors.Transparent,
                        Assert.IsAssignableFrom<ISolidColorBrush>(presentadorPortada.Background).Color);
                }

                Assert.True(modelo.MostrarModalApariencia);
                Assert.True(modelo.AparienciaModal.EsClaro);
                Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);

                var dialogo = ventana.GetLogicalDescendants().OfType<DialogoApariencia>().Single();
                var opcionOscuro = Assert.IsType<RadioButton>(dialogo.FindControl<RadioButton>("OpcionOscuro"));
                var opcionSistema = Assert.IsType<RadioButton>(dialogo.FindControl<RadioButton>("OpcionSistema"));
                var opcionClaro = Assert.IsType<RadioButton>(dialogo.FindControl<RadioButton>("OpcionClaro"));

                var cerrarSesion = ventana.GetVisualDescendants().OfType<Button>()
                    .Single(b => b.Name == "BotonCerrarSesionBarraLateral");
                Assert.False(cerrarSesion.IsEffectivelyEnabled);
                Assert.Equal(1d, cerrarSesion.Opacity);
                var presentadorCerrarSesion = cerrarSesion.GetVisualDescendants().OfType<ContentPresenter>()
                    .First(p => p.Name == "PART_ContentPresenter");
                Assert.Equal(ObtenerColorRecurso(aplicacion, "ColorSuperficieError"),
                    Assert.IsType<SolidColorBrush>(presentadorCerrarSesion.Background).Color);

                foreach (var opcion in new[] { opcionClaro, opcionOscuro, opcionSistema })
                {
                    Assert.Equal(new Thickness(0), opcion.BorderThickness);
                    var indicador = opcion.GetVisualDescendants().OfType<Grid>()
                        .Single(g => g.Name == "PART_IndicadorRadio");
                    Assert.Equal(VerticalAlignment.Center, indicador.VerticalAlignment);
                }

                opcionOscuro.IsChecked = true;
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(ThemeVariant.Dark, aplicacion.RequestedThemeVariant);
                Assert.Equal(Color.Parse("#162633"), ObtenerColorSuperficie(aplicacion));

                var anilloOscuro = opcionOscuro.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>()
                    .Single(e => e.Name == "PART_AnilloRadio");
                var puntoOscuro = opcionOscuro.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>()
                    .Single(e => e.Name == "PART_PuntoRadio");
                var colorFocoOscuro = ObtenerColorRecurso(aplicacion, "ColorBordeFoco");
                Assert.Equal(colorFocoOscuro, Assert.IsType<SolidColorBrush>(anilloOscuro.Stroke).Color);
                Assert.True(puntoOscuro.IsVisible);
                Assert.Equal(colorFocoOscuro, Assert.IsType<SolidColorBrush>(puntoOscuro.Fill).Color);

                // La pantalla de acceso mantiene su alcance luminoso incluso cuando el tema global es oscuro.
                var acceso = new PantallaAdministracion();
                var alcance = acceso.GetLogicalDescendants().OfType<ThemeVariantScope>().Single();
                Assert.Equal(ThemeVariant.Light, alcance.RequestedThemeVariant);

                windowsUsaClaro = false;
                opcionSistema.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Dark, aplicacion.RequestedThemeVariant);

                windowsUsaClaro = true;
                servicioApariencia.Aplicar();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);

                opcionClaro.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(ThemeVariant.Light, aplicacion.RequestedThemeVariant);
                Assert.Equal(Color.Parse("#FFFFFF"), ObtenerColorSuperficie(aplicacion));

                modelo.AparienciaModal.CerrarCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(modelo.MostrarModalApariencia);
            }
            finally
            {
                ventana.Close();
                aplicacion.RequestedThemeVariant = temaOriginal ?? ThemeVariant.Light;
                EliminarCarpetaTemporal(carpeta);
            }

            return true;
        });

    private static Color ObtenerColorSuperficie(Application aplicacion) =>
        ObtenerColorRecurso(aplicacion, "ColorSuperficie");

    private static Color ObtenerColorRecurso(Application aplicacion, string clave)
    {
        var encontrado = aplicacion.TryFindResource(clave, aplicacion.ActualThemeVariant, out var valor);
        Assert.True(encontrado);
        return Assert.IsType<SolidColorBrush>(valor).Color;
    }

    private static string CrearCarpetaTemporal()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "sicafin-apariencia-pruebas", Guid.CreateVersion7().ToString("N"));
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    private static void EliminarCarpetaTemporal(string carpeta)
    {
        try
        {
            if (Directory.Exists(carpeta))
            {
                Directory.Delete(carpeta, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class DetectorTemaSistemaFalso(bool usaTemaClaro) : IDetectorTemaSistema
    {
        private bool _usaTemaClaro = usaTemaClaro;
        private Action? _alCambiar;

        public bool ObservacionActiva { get; private set; }

        public bool? LeerAppsUsaTemaClaro() => _usaTemaClaro;

        public IDisposable ObservarCambios(Action alCambiar)
        {
            _alCambiar = alCambiar;
            ObservacionActiva = true;
            return new Suscripcion(this);
        }

        public void CambiarYNotificar(bool usaTemaClaro)
        {
            _usaTemaClaro = usaTemaClaro;
            _alCambiar?.Invoke();
        }

        private sealed class Suscripcion(DetectorTemaSistemaFalso propietario) : IDisposable
        {
            public void Dispose()
            {
                propietario.ObservacionActiva = false;
                propietario._alCambiar = null;
            }
        }
    }
}
