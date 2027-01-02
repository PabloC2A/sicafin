using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed partial class ControlesBasePruebas
{
    [Fact]
    public Task EntradaDeUnaLinea_CentraElValorPrecargadoYRespetaMultilinea() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var entrada = new TextBox { Text = "Valor cargado", Height = 54 };
            var multilinea = new TextBox { Text = "Primera línea", AcceptsReturn = true, Height = 74 };
            var combo = new ComboBox { Height = 54, Items = { "Selección" } };
            combo.SelectedIndex = 0;
            var contenido = new StackPanel { Children = { entrada, combo, multilinea } };
            var ventana = new Window { Content = contenido, Width = 420, Height = 230 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var presentador = Assert.Single(entrada.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.TextPresenter>());
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, presentador.VerticalAlignment);
                var elegido = Assert.Single(combo.GetVisualDescendants().OfType<TextBlock>(), bloque => bloque.Text == "Selección");
                var posicion = elegido.TranslatePoint(default, combo);
                Assert.NotNull(posicion);
                Assert.InRange(posicion.Value.Y + (elegido.Bounds.Height / 2), (combo.Bounds.Height / 2) - 4, (combo.Bounds.Height / 2) + 4);
                Assert.Equal(Avalonia.Layout.VerticalAlignment.Top, multilinea.VerticalContentAlignment);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task IconosSicafin_ProveeGeometriaValidaParaCadaIconoRegistrado() =>
        SesionAvalonia.Ejecutar(() =>
        {
            Assert.Null(IconosSicafin.ObtenerGeometria(IconoSicafin.Ninguno));

            foreach (var icono in Enum.GetValues<IconoSicafin>())
            {
                if (icono == IconoSicafin.Ninguno)
                {
                    continue;
                }

                var geometria = IconosSicafin.ObtenerGeometria(icono);
                Assert.NotNull(geometria);
            }

            return true;
        });

    [Theory]
    [InlineData("activa", "insignia-activa")]
    [InlineData("aprobada", "insignia-aprobada")]
    [InlineData("pagada", "insignia-pagada")]
    [InlineData("pendiente", "insignia-pendiente")]
    [InlineData("rechazada", "insignia-rechazada")]
    [InlineData("vencida", "insignia-vencida")]
    [InlineData("anulada", "insignia-anulada")]
    [InlineData("inactiva", "insignia-inactiva")]
    [Trait("Criterio", "U-00/CA-6")]
    public Task InsigniaEstado_MapeaEstadosALasClasesInstitucionales(string tipo, string claseEsperada) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var insignia = new InsigniaEstado
            {
                Texto = "Estado de prueba",
                Tipo = tipo,
            };

            var ventana = new Window { Width = 320, Height = 160, Content = insignia };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var borde = Assert.IsType<Border>(insignia.FindControl<Border>("BordeInsignia"));
                var etiqueta = Assert.IsType<TextBlock>(insignia.FindControl<TextBlock>("EtiquetaInsignia"));
                Assert.Contains("insignia", borde.Classes);
                Assert.Contains(claseEsperada, borde.Classes);
                Assert.Equal("Estado de prueba", etiqueta.Text);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task EstadoVacio_OcultaAccionSinComandoYLaEjecutaCuandoEstaConfigurada() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var ejecutado = 0;
            var control = new EstadoVacio
            {
                Titulo = "Sin socios",
                Mensaje = "No existen coincidencias.",
                TextoAccion = "Registrar socio",
            };

            var ventana = new Window { Width = 600, Height = 420, Content = control };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var boton = Assert.IsType<Button>(control.FindControl<Button>("BotonAccion"));
                Assert.False(boton.IsVisible);

                control.ComandoAccion = new RelayCommand(() => ejecutado++);
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsVisible);

                boton.Command!.Execute(boton.CommandParameter);
                Assert.Equal(1, ejecutado);

                control.MostrarAccion = false;
                Dispatcher.UIThread.RunJobs();
                Assert.False(boton.IsVisible);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task CampoBusquedaYBarraFiltros_EjecutanBusquedaYLimpiezaCorrectamente() =>
        SesionAvalonia.Ejecutar(() =>
        {
            string? consulta = null;
            var limpiezas = 0;

            var campo = new CampoBusqueda
            {
                Modo = ModoBusqueda.Explicito,
                ComandoBuscar = new RelayCommand<string?>(texto => consulta = texto),
                ComandoLimpiar = new RelayCommand(() => limpiezas++),
            };

            var filtroExtra = new ComboBox { PlaceholderText = "Estado" };
            var barra = new BarraFiltros
            {
                Modo = ModoBusqueda.Explicito,
                ComandoBuscar = new RelayCommand<string?>(texto => consulta = texto),
                ComandoLimpiar = new RelayCommand(() => limpiezas++),
                Filtros = filtroExtra,
            };

            var contenedor = new StackPanel { Spacing = 12 };
            contenedor.Children.Add(campo);
            contenedor.Children.Add(barra);

            var ventana = new Window { Width = 960, Height = 360, Content = contenedor };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var botonBuscar = Assert.IsType<Button>(campo.FindControl<Button>("BotonBuscar"));
                var botonLimpiar = Assert.IsType<Button>(campo.FindControl<Button>("BotonLimpiar"));
                var entrada = Assert.IsType<TextBox>(campo.FindControl<TextBox>("EntradaBusqueda"));

                Assert.True(botonBuscar.IsVisible);
                Assert.False(botonLimpiar.IsVisible);
                var lupaInterior = Assert.IsType<PathIcon>(entrada.InnerLeftContent);
                Assert.False(lupaInterior.IsVisible);

                campo.MostrarBotonBuscar = false;
                Dispatcher.UIThread.RunJobs();
                Assert.False(botonBuscar.IsVisible);
                Assert.True(lupaInterior.IsVisible);
                campo.MostrarBotonBuscar = true;

                campo.TextoBusqueda = "1710034065";
                Dispatcher.UIThread.RunJobs();
                Assert.True(botonLimpiar.IsVisible);

                entrada.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Enter,
                });
                Assert.Equal("1710034065", consulta);

                botonLimpiar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(string.Empty, campo.TextoBusqueda);
                Assert.Equal(1, limpiezas);

                var contenedorFiltros = Assert.IsType<ScrollViewer>(barra.FindControl<ScrollViewer>("ContenedorFiltros"));
                var estadoFiltros = Assert.IsType<TextBlock>(barra.FindControl<TextBlock>("EstadoFiltros"));
                Assert.True(contenedorFiltros.IsVisible);

                barra.TextoBusqueda = "SEPS";
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Búsqueda: «SEPS»", estadoFiltros.Text, StringComparison.Ordinal);

                barra.Filtros = null;
                Dispatcher.UIThread.RunJobs();
                Assert.False(contenedorFiltros.IsVisible);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task EncabezadoPagina_RenderizaRutaNavegableYAccionesSinAcoplamiento() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var segmentoPulsado = string.Empty;
            var primariaEjecutada = 0;

            var encabezado = new EncabezadoPagina
            {
                Titulo = "Personas y contactos",
                Subtitulo = "Registro y mantenimiento de contactos",
                RutaNavegacion = "Inicio › Socios › Personas",
                ComandoRuta = new RelayCommand<string?>(nivel => segmentoPulsado = nivel ?? string.Empty),
                TextoAccionPrimaria = "Nueva persona",
                ComandoAccionPrimaria = new RelayCommand(() => primariaEjecutada++),
                TextoAccionSecundaria = "Actualizar",
                ComandoAccionSecundaria = new RelayCommand(() => { }),
                MostrarAccionSecundaria = true,
            };

            var ventana = new Window { Width = 960, Height = 260, Content = encabezado };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var ruta = Assert.IsType<FABreadcrumbBar>(encabezado.FindControl<FABreadcrumbBar>("EnlacesRuta"));
                Assert.Equal(["Inicio", "Socios", "Personas"],
                    Assert.IsAssignableFrom<IEnumerable<string>>(ruta.ItemsSource));
                Assert.False(ruta.IsLastItemClickEnabled);

                var itemSocios = Assert.Single(ruta.GetVisualDescendants().OfType<FABreadcrumbBarItem>(),
                    item => item.IsEffectivelyVisible && Equals(item.Content, "Socios"));
                var enlaceSocios = Assert.Single(itemSocios.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible);
                enlaceSocios.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Socios", segmentoPulsado);

                var botonPrimario = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonPrimario"));
                var botonSecundario = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonSecundario"));
                Assert.True(botonPrimario.IsVisible);
                Assert.True(botonSecundario.IsVisible);

                botonPrimario.Command!.Execute(botonPrimario.CommandParameter);
                Assert.Equal(1, primariaEjecutada);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task TarjetaKpi_MuestraEtiquetaValorYColorDeTendencia() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            Assert.True(aplicacion.TryFindResource("ColorExitoOscuro", ThemeVariant.Light, out var recursoExito));
            Assert.True(aplicacion.TryFindResource("ColorTextoError", ThemeVariant.Light, out var recursoError));
            var pincelExito = Assert.IsType<SolidColorBrush>(recursoExito);
            var pincelError = Assert.IsType<SolidColorBrush>(recursoError);

            var tarjeta = new TarjetaKpi
            {
                Etiqueta = "SOCIAS Y SOCIOS ACTIVOS",
                Valor = "1 240",
                Subtexto = "Corte operativo",
                TextoTendencia = "+12 en el mes",
                TipoTendencia = "positiva",
            };

            var ventana = new Window { Width = 380, Height = 220, Content = tarjeta };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var tendencia = Assert.IsType<TextBlock>(tarjeta.FindControl<TextBlock>("TextoTendenciaBloque"));
                Assert.Equal(pincelExito.Color, Assert.IsType<SolidColorBrush>(tendencia.Foreground).Color);

                tarjeta.TipoTendencia = "negativa";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(pincelError.Color, Assert.IsType<SolidColorBrush>(tendencia.Foreground).Color);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task CampoBusquedaYBarraFiltros_EnlazanTextoBusquedaTwoWayPorDefecto() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var modelo = new ModeloFiltroPrueba();
            var campo = new CampoBusqueda();
            campo.Bind(CampoBusqueda.TextoBusquedaProperty, new ReflectionBinding(nameof(ModeloFiltroPrueba.FiltroCampo)));

            var barra = new BarraFiltros();
            barra.Bind(BarraFiltros.TextoBusquedaProperty, new ReflectionBinding(nameof(ModeloFiltroPrueba.FiltroBarra)));

            var contenedor = new StackPanel
            {
                DataContext = modelo,
                Children = { campo, barra },
            };

            var ventana = new Window { Width = 920, Height = 320, Content = contenedor };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var entradaCampo = Assert.IsType<TextBox>(campo.FindControl<TextBox>("EntradaBusqueda"));
                entradaCampo.Text = "0102030405";
                barra.TextoBusqueda = "Activo";
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("0102030405", modelo.FiltroCampo);
                Assert.Equal("Activo", modelo.FiltroBarra);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task CampoBusqueda_ConComandoLimpiarDeshabilitado_NoBorraTextoNiDisparaBuscar() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var busquedas = 0;
            var limpiezas = 0;

            var campo = new CampoBusqueda
            {
                Modo = ModoBusqueda.Explicito,
                TextoBusqueda = "1710034065",
                ComandoBuscar = new RelayCommand<string?>(_ => busquedas++),
                ComandoLimpiar = new RelayCommand(() => limpiezas++, () => false),
            };

            var ventana = new Window { Width = 640, Height = 200, Content = campo };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var botonLimpiar = Assert.IsType<Button>(campo.FindControl<Button>("BotonLimpiar"));
                Assert.True(botonLimpiar.IsVisible);
                Assert.False(botonLimpiar.IsEnabled);

                botonLimpiar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("1710034065", campo.TextoBusqueda);
                Assert.Equal(0, limpiezas);
                Assert.Equal(0, busquedas);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Theory]
    [InlineData("en_mora")]
    [InlineData("desconocido")]
    [Trait("Criterio", "U-00/CA-6")]
    public Task InsigniaEstado_EstadoDesconocidoUsaRespaldoNeutroInactivo(string tipoDesconocido) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var insignia = new InsigniaEstado { Texto = "Sin clasificar", Tipo = tipoDesconocido };
            var ventana = new Window { Width = 320, Height = 160, Content = insignia };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var borde = Assert.IsType<Border>(insignia.FindControl<Border>("BordeInsignia"));
                Assert.Contains("insignia-inactiva", borde.Classes);
                Assert.DoesNotContain("insignia-activa", borde.Classes);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task EncabezadoPagina_MuestraRecargarSoloConComandoYRespetaEstadoOcupado() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var ejecuciones = 0;
            var encabezado = new EncabezadoPagina
            {
                Titulo = "Actualizar datos",
                ComandoRuta = new RelayCommand<string?>(_ => { }),
            };
            var ventana = new Window { Width = 960, Height = 260, Content = encabezado };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var boton = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonRecargarPagina"));
                Assert.False(boton.IsVisible);
                Assert.Null(boton.Command);

                var comando = new RelayCommand(() => ejecuciones++);
                encabezado.ComandoRecargar = comando;
                encabezado.EstaRecargando = true;
                Dispatcher.UIThread.RunJobs();

                Assert.True(boton.IsVisible);
                Assert.Same(comando, boton.Command);
                Assert.False(boton.IsEffectivelyEnabled);
                Assert.Equal("Actualizar datos", AutomationProperties.GetName(boton));
                Assert.Equal("Actualizar datos", ToolTip.GetTip(boton));

                encabezado.EstaRecargando = false;
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsEffectivelyEnabled);

                boton.Command!.Execute(null);
                Assert.Equal(1, ejecuciones);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task EncabezadoPagina_OcultaBotonesSinComandoYSeAdaptaAAnchoCompacto() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var encabezado = new EncabezadoPagina
            {
                Titulo = "Catálogos",
                Subtitulo = "Consulta general",
                RutaNavegacion = "Inicio › Administración › Catálogos",
                ComandoRuta = new RelayCommand<string?>(_ => { }),
                TextoAccionPrimaria = "Guardar",
                MostrarAccionPrimaria = true,
                TextoAccionSecundaria = "Recargar",
                MostrarAccionSecundaria = true,
            };

            var ventana = new Window { Width = 640, Height = 260, Content = encabezado };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var primario = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonPrimario"));
                var secundario = Assert.IsType<Button>(encabezado.FindControl<Button>("BotonSecundario"));
                var adicionales = Assert.IsType<ContentControl>(encabezado.FindControl<ContentControl>("ContenedorAccionesAdicionales"));
                var disposicion = Assert.IsType<Grid>(encabezado.FindControl<Grid>("DisposicionEncabezado"));
                var ruta = Assert.IsType<FABreadcrumbBar>(encabezado.FindControl<FABreadcrumbBar>("EnlacesRuta"));

                Assert.False(primario.IsVisible);
                Assert.False(secundario.IsVisible);
                Assert.False(adicionales.IsVisible);
                Assert.Single(disposicion.ColumnDefinitions);
                Assert.Equal(2, disposicion.RowDefinitions.Count);

                var segmentosIniciales = ruta.ItemsSource;
                encabezado.Subtitulo = "Subtítulo actualizado";
                Dispatcher.UIThread.RunJobs();
                Assert.Same(segmentosIniciales, ruta.ItemsSource);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task BarraFiltros_EnAnchoAngostoReubicaFiltrosEnSegundaFila() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var barra = new BarraFiltros
            {
                Filtros = new ComboBox { PlaceholderText = "Estado" },
            };

            var ventana = new Window { Width = 680, Height = 240, Content = barra };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var cuadricula = Assert.IsType<Grid>(barra.FindControl<Grid>("DisposicionBarra"));
                var filtros = Assert.IsType<ScrollViewer>(barra.FindControl<ScrollViewer>("ContenedorFiltros"));
                Assert.Equal(2, cuadricula.RowDefinitions.Count);
                Assert.Equal(1, Grid.GetRow(filtros));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task TarjetaKpi_OcultaCadenasVaciasYActualizaTendenciaSinError() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var tarjeta = new TarjetaKpi
            {
                Etiqueta = "CARTERA",
                Valor = "0",
                Subtexto = string.Empty,
                TextoTendencia = string.Empty,
            };

            var ventana = new Window { Width = 380, Height = 220, Content = tarjeta };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var subtexto = Assert.IsType<TextBlock>(tarjeta.FindControl<TextBlock>("TextoSubtextoBloque"));
                var tendencia = Assert.IsType<TextBlock>(tarjeta.FindControl<TextBlock>("TextoTendenciaBloque"));
                Assert.False(subtexto.IsVisible);
                Assert.False(tendencia.IsVisible);

                tarjeta.TipoTendencia = "positiva";
                tarjeta.TipoTendencia = "advertencia";
                tarjeta.Acento = Brushes.SteelBlue;
                tarjeta.Acento = null;
                Dispatcher.UIThread.RunJobs();
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    private sealed partial class ModeloFiltroPrueba : ObservableObject
    {
        [ObservableProperty]
        public partial string FiltroCampo { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string FiltroBarra { get; set; } = string.Empty;
    }
}
