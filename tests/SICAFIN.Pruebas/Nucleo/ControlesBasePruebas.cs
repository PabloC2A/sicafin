using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class ControlesBasePruebas
{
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

                var ruta = Assert.IsType<WrapPanel>(encabezado.FindControl<WrapPanel>("EnlacesRuta"));
                var enlaces = ruta.Children.OfType<Button>().ToArray();
                Assert.Equal(2, enlaces.Length);
                Assert.Equal("Inicio", enlaces[0].Content);
                Assert.Equal("Socios", enlaces[1].Content);
                Assert.Contains(ruta.Children.OfType<TextBlock>(), t => t.Text == "Personas");

                enlaces[1].Command!.Execute(enlaces[1].CommandParameter);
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
}
