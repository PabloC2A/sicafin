using System.Net.Http;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Navegacion;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Convertidores;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class CarcasaPrincipalPruebas
{
    [Fact]
    public Task ErrorPermaneceHastaCerrarYLosDemasAvisosSeCierranAutomaticamente() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var reloj = new FakeTimeProvider();
            using var canal = new CanalServicio(new HttpClientHandler(), reloj: reloj);
            using var principal = new MainWindowViewModel(new CatalogoPantallas([]), canal);
            principal.MostrarNotificacion(TipoNotificacion.Error, "Error persistente.");
            reloj.Advance(TimeSpan.FromSeconds(4));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Error persistente.", principal.MensajeNotificacion);
            principal.CerrarNotificacionCommand.Execute(null);
            Assert.False(principal.HayNotificacionAbierta);

            foreach (var tipo in new[] { TipoNotificacion.Exito, TipoNotificacion.Informacion, TipoNotificacion.Advertencia })
            {
                var cerrado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void AlCambiar(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
                {
                    if (e.PropertyName == nameof(principal.HayNotificacionAbierta) && !principal.HayNotificacionAbierta)
                    {
                        cerrado.TrySetResult();
                    }
                }

                principal.MostrarNotificacion(tipo, "Aviso temporal.");
                principal.PropertyChanged += AlCambiar;
                try
                {
                    reloj.Advance(TimeSpan.FromSeconds(3));
                    await cerrado.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                    Assert.False(principal.HayNotificacionAbierta);
                }
                finally
                {
                    principal.PropertyChanged -= AlCambiar;
                }
            }
        });

    [Fact]
    public Task CtrlEnterNoRepublicaUnErrorAnteriorMientrasElComandoLoEstaProcesando() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var principal = new MainWindowViewModel();
            var finalizar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var formulario = new DialogoFormulario { MensajeError = "Error anterior" };
            var comando = new AsyncRelayCommand(async () =>
            {
                await finalizar.Task.WaitAsync(TestContext.Current.CancellationToken);
                formulario.MensajeError = string.Empty;
            });
            formulario.ComandoAceptar = comando;
            var ventana = new Window { Content = formulario, DataContext = principal, Width = 640, Height = 480 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                principal.LimpiarNotificacion();

                formulario.RaiseEvent(new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Enter,
                    KeyModifiers = KeyModifiers.Control,
                });
                Dispatcher.UIThread.RunJobs();
                Assert.True(comando.IsRunning);
                Assert.False(principal.HayNotificacionAbierta);
                finalizar.TrySetResult();
                await Assert.IsAssignableFrom<Task>(comando.ExecutionTask)
                    .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                Assert.False(principal.HayNotificacionAbierta);
            }
            finally
            {
                finalizar.TrySetResult();
                ventana.Close();
            }
        });

    [Fact]
    public Task CtrlEnterRespetaElEstadoDelBotonAceptarDelFormulario() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var ejecuciones = new List<object?>();
            var parametro = new object();
            var formulario = new DialogoFormulario
            {
                ComandoAceptar = new RelayCommand<object>(ejecuciones.Add),
                ParametroAceptar = parametro,
                Ocupado = true,
            };
            var ventana = new Window { Content = formulario, Width = 640, Height = 480 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                void Pulsar(KeyModifiers modificadores) =>
                    formulario.RaiseEvent(new KeyEventArgs
                    {
                        RoutedEvent = InputElement.KeyDownEvent,
                        Key = Key.Enter,
                        KeyModifiers = modificadores,
                    });

                Pulsar(KeyModifiers.Control);
                Assert.Empty(ejecuciones);
                formulario.Ocupado = false;
                formulario.MostrarBotonAceptar = false;
                Pulsar(KeyModifiers.Control);
                Assert.Empty(ejecuciones);
                formulario.MostrarBotonAceptar = true;
                Pulsar(KeyModifiers.None);
                Assert.Empty(ejecuciones);
                Pulsar(KeyModifiers.Control);
                Assert.Same(parametro, Assert.Single(ejecuciones));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Theory]
    [InlineData(Avalonia.Controls.WindowCloseReason.WindowClosing, true, true)]
    [InlineData(Avalonia.Controls.WindowCloseReason.WindowClosing, false, false)]
    [InlineData(Avalonia.Controls.WindowCloseReason.OSShutdown, true, false)]
    [InlineData(Avalonia.Controls.WindowCloseReason.ApplicationShutdown, true, false)]
    public void CierreVoluntarioSoloSePosponePorEscriturasSinResolver(
        Avalonia.Controls.WindowCloseReason motivo, bool escrituraSinResolver, bool debePosponer)
    {
        Assert.Equal(debePosponer, MainWindow.DebePosponerCierre(motivo, escrituraSinResolver));
    }


    [Fact]
    public Task Avisos_ConEditorDeAhorroAbierto_PublicaErrorSinCerrarElEditor() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new CanalServicio(new SocketsHttpHandler());
            using var normativa = new PantallaNormativaViewModel(canal);
            normativa.CambiarUsuario(Guid.CreateVersion7());
            using var principal = new MainWindowViewModel(new CatalogoPantallas([normativa]), canal);
            principal.PantallaActiva = normativa;

            normativa.PublicarAviso(TipoNotificacion.Error, "Falló la consulta.");
            Assert.Equal("Falló la consulta.", principal.MensajeNotificacion);
            principal.LimpiarNotificacion();

            normativa.NuevoProductoCommand.Execute(null);
            Assert.True(normativa.MostrarEditorProducto);
            normativa.PublicarAviso(TipoNotificacion.Error, "El código es obligatorio.", "E-AHO-CODIGO");
            Assert.Equal("El código es obligatorio.", normativa.MensajeErrorActual);
            Assert.Equal("El código es obligatorio. (E-AHO-CODIGO)", principal.MensajeNotificacion);
            Assert.True(normativa.MostrarEditorProducto);

            foreach (var tipo in new[] { TipoNotificacion.Exito, TipoNotificacion.Advertencia, TipoNotificacion.Informacion })
            {
                normativa.PublicarAviso(tipo, "Resultado de la operación.");
                Assert.Equal("Resultado de la operación.", principal.MensajeNotificacion);
                Assert.Equal(tipo, principal.TipoNotificacionActual);
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task MainWindow_RenderizaCarcasaInstitucionalYConservaInvariantesDeNavegacion()
    {
        var resultado = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = new MainWindow { DataContext = new MainWindowViewModel() };
            ventana.Show();

            var barraLateral = ventana.GetLogicalDescendants().OfType<BarraLateral>().SingleOrDefault();
            var barraSuperior = ventana.GetLogicalDescendants().OfType<BarraSuperior>().SingleOrDefault();
            var contenidoPantalla = Assert.Single(ventana.GetLogicalDescendants().OfType<ContentControl>(),
                contenido => contenido.Name == "ContenidoPantalla");
            var elementosMenu = ventana.GetLogicalDescendants().OfType<MenuItem>().ToArray();
            var menus = elementosMenu.Select(m => m.Header as string).ToArray();
            var acercaDe = elementosMenu.Single(m => m.Header as string == "_Acerca de SICAFIN");
            var colorAcercaDe = Assert.IsType<SolidColorBrush>(acercaDe.Foreground).Color;

            ventana.Close();
            return (barraLateral is not null, barraSuperior is not null, contenidoPantalla.Name, menus, colorAcercaDe);
        });

        Assert.True(resultado.Item1);
        Assert.True(resultado.Item2);
        Assert.Equal("ContenidoPantalla", resultado.Name);
        Assert.Contains("_Acerca de SICAFIN", resultado.menus);
        Assert.Equal(Color.Parse("#123042"), resultado.colorAcercaDe);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task BarraLateral_UsaNavegacionFluentYRespetaColapso() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var modelo = new MainWindowViewModel { EstaAutenticado = true };
            var ventana = new MainWindow { DataContext = modelo, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var navegacion = Assert.Single(ventana.GetLogicalDescendants().OfType<FANavigationView>());
                Assert.Equal(FANavigationViewPaneDisplayMode.Left, navegacion.PaneDisplayMode);
                Assert.Equal(240d, navegacion.OpenPaneLength);
                Assert.Equal(64d, navegacion.CompactPaneLength);
                Assert.False(navegacion.IsPaneToggleButtonVisible);
                Assert.True(navegacion.IsPaneOpen);

                modelo.AlternarBarraLateralCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();

                Assert.False(navegacion.IsPaneOpen);
                var botonInicio = Assert.Single(
                    ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "BotonInicioBarraLateral");
                Assert.True(botonInicio.IsEffectivelyVisible);
                Assert.Equal("Ir al inicio", AutomationProperties.GetName(botonInicio));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task BarraLateral_InvocaAccesosDirectosSinReemplazarContenedores() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var servidor = new ServidorGrpcSimulado();
            using var composicion = new Composicion(servidor);
            var modelo = composicion.ModeloPrincipal;
            var socios = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            var creditos = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaListadoCreditoViewModel>());
            modelo.Pantallas = [socios];
            modelo.EstaAutenticado = true;
            Assert.Equal(["Inicio", "Socios"], modelo.ElementosMenuLateral.Select(e => e.Titulo));
            modelo.Pantallas = [socios, creditos];

            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var navegacion = Assert.Single(ventana.GetLogicalDescendants().OfType<FANavigationView>());
                var items = navegacion.MenuItems;
                foreach (var pantalla in new IPantalla[] { socios, creditos, socios })
                {
                    var item = Assert.Single(navegacion.MenuItems.OfType<FANavigationViewItem>(),
                        candidato => candidato.Tag is ElementoMenuLateral elemento && ReferenceEquals(elemento.Pantalla, pantalla));
                    var punto = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), ventana);
                    Assert.NotNull(punto);
                    ventana.MouseMove(punto.Value);
                    ventana.MouseDown(punto.Value, MouseButton.Left);
                    ventana.MouseUp(punto.Value, MouseButton.Left);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Same(pantalla, modelo.PantallaActiva);
                    Assert.Same(items, navegacion.MenuItems);
                    Assert.True(navegacion.IsPaneOpen);
                    Assert.False(modelo.BarraLateralColapsada);
                }

                Assert.NotEmpty(modelo.ObtenerAccesosSeccion("Socios"));
                Assert.NotEmpty(modelo.ObtenerAccesosSeccion("Créditos"));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    public Task BarraLateral_RolRestringidoSoloVeAccesosAutorizados() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            const string permiso = SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona;
            using var servidor = new ServidorGrpcSimulado().Registrar<IniciarSesionSolicitud, IniciarSesionRespuesta>(
                "/IniciarSesion", _ => new IniciarSesionRespuesta
                {
                    Exito = true,
                    UsuarioId = "edb41fad-af40-4ac7-aa46-2c6c317a01ce",
                    SesionUsuarioId = "c25c1430-1967-496c-bd5d-da706ef48a2a",
                    NombreUsuario = "operador.padron",
                    TokenSesion = "sesion-prueba-accesos",
                    Roles = { "OPERADOR_PADRON" },
                    Permisos = { permiso },
                    Capacidades = { permiso },
                });
            using var composicion = new Composicion(servidor);
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "operador.padron";
            acceso.Contrasenia = "ClaveSintetica";
            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(modelo.EstaAutenticado);
            Assert.Equal(["Inicio", "Socios"], modelo.ElementosMenuLateral.Select(e => e.Titulo));
            Assert.IsType<PantallaSociosViewModel>(modelo.ElementosMenuLateral[1].Pantalla);
            Assert.DoesNotContain(modelo.Pantallas, p => p is PantallaListadoCreditoViewModel);
        });

    [Fact]
    public Task ResumenLinea_MantieneTextoCompletoEnTooltipYNombreAccesible() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var resumen = new TextoResumenLinea { Text = "Resumen extenso de la operación" };
            Assert.Equal(TextWrapping.NoWrap, resumen.TextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, resumen.TextTrimming);
            Assert.Equal(Avalonia.Layout.VerticalAlignment.Center, resumen.VerticalAlignment);
            Assert.Equal(resumen.Text, ToolTip.GetTip(resumen));
            Assert.Equal(resumen.Text, AutomationProperties.GetName(resumen));
            return true;
        });

    [Fact]
    public Task DetalleRegistro_RespetaViewportYDevuelveFocoAlCerrarConEscape() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var abrir = new Button { Content = "Abrir detalle", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            var ventana = new Window { Width = 480, Height = 400 };
            var panel = new Grid { Children = { abrir } };
            ventana.Content = panel;
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.True(abrir.Focus());

                var cerrado = false;
                CapaDialogo? capa = null;
                var modelo = new DetalleRegistroModal(
                    "Detalle del registro",
                    Enumerable.Range(1, 40).Select(i => new CampoDetalleRegistro($"Etiqueta {i}", new string('x', 500))).ToArray(),
                    () =>
                    {
                        cerrado = true;
                        if (capa is not null)
                        {
                            capa.IsVisible = false;
                        }
                    });
                var superficie = new SuperficieModal
                {
                    Child = new ContentControl
                    {
                        Content = modelo,
                        ContentTemplate = new LocalizadorVistas(),
                        HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
                    },
                };
                capa = new CapaDialogo
                {
                    IsVisible = false,
                    ComandoCerrar = modelo.CerrarCommand,
                    Children = { superficie },
                };
                panel.Children.Add(capa);
                Dispatcher.UIThread.RunJobs();
                capa.IsVisible = true;
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();

                var vista = Assert.IsType<DialogoDetalleRegistro>(superficie.GetVisualDescendants().OfType<DialogoDetalleRegistro>().Single());
                var origen = superficie.TranslatePoint(default, ventana);
                Assert.NotNull(origen);
                Assert.InRange(origen.Value.X + superficie.Bounds.Width, 1, ventana.ClientSize.Width);
                Assert.InRange(origen.Value.Y + superficie.Bounds.Height, 1, ventana.ClientSize.Height);
                var desplazamiento = Assert.IsType<ScrollViewer>(vista.FindControl<ScrollViewer>("DesplazamientoDetalle"));
                Assert.True(desplazamiento.Extent.Height > desplazamiento.Viewport.Height);
                Assert.False(abrir.IsFocused);

                ventana.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
                Dispatcher.UIThread.RunJobs();
                Assert.True(cerrado);
                Assert.False(modelo.Abierto);
                Assert.False(capa.IsVisible);
                Assert.True(abrir.IsFocused);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task BarraLateral_ReconstruirMenuConSeleccionActiva_NoLanzaNullReference() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var composicion = new Composicion(new SocketsHttpHandler());
            var modelo = composicion.ModeloPrincipal;
            modelo.Pantallas = [.. composicion.Catalogo.Pantallas.Where(p => p is not PantallaAdministracionViewModel)];
            modelo.EstaAutenticado = true;
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var navegacion = Assert.Single(ventana.GetLogicalDescendants().OfType<FANavigationView>());
                var primerElemento = modelo.ElementosMenuLateral[0];
                var contenedor = Assert.Single(navegacion.MenuItems.OfType<FANavigationViewItem>(),
                    item => item.Tag is ElementoMenuLateral elemento && elemento.Clave == primerElemento.Clave);
                modelo.AbrirElementoLateralCommand.Execute(primerElemento);
                Dispatcher.UIThread.RunJobs();

                Assert.Same(contenedor, navegacion.SelectedItem);

                // Cambiar de sección/pantalla y reconstruir la lista lateral con un ítem seleccionado no debe lanzar NullReferenceException.
                modelo.AbrirSeccionCommand.Execute("Socios");
                Dispatcher.UIThread.RunJobs();
                modelo.AbrirPantallaCommand.Execute(modelo.Pantallas[0]);
                Dispatcher.UIThread.RunJobs();
                modelo.AbrirSeccionCommand.Execute("Inicio");
                Dispatcher.UIThread.RunJobs();
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PantallasSocios_ReutilizanCabeceraYTarjetasInstitucionales() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var transporte = new SocketsHttpHandler();
            using var canal = new CanalServicio(transporte);
            using var socios = new PantallaSociosViewModel(canal);
            using var consentimiento = new PantallaConsentimientoViewModel(canal);

            var vistaSocios = new PantallaSocios { DataContext = socios };
            ComprobarEstructura(vistaSocios, "Socios");
            Assert.True(vistaSocios.FindControl<StackPanel>("VistaPadronSocios")!.IsVisible);
            Assert.Empty(vistaSocios.GetLogicalDescendants().OfType<TabItem>());
            using var ficha = new PantallaFichaSocioViewModel(canal);
            var vistaFicha = new PantallaFichaSocio { DataContext = ficha };
            ComprobarEstructura(vistaFicha, "Ficha de socio");
            Assert.False(vistaFicha.FindControl<Border>("IdentidadFichaSocio")!.IsEffectivelyVisible);
            Assert.Equal(
                ["Datos personales", "Direcciones", "Contactos", "Vínculos registrados"],
                vistaFicha.GetLogicalDescendants().OfType<TabItem>().Select(p => Assert.IsType<EtiquetaIcono>(p.Header).Texto));

            var vistaConsentimiento = new PantallaConsentimiento { DataContext = consentimiento };
            ComprobarEstructura(vistaConsentimiento, "Consentimiento de datos");
            Assert.Equal(3, ContarTarjetas(vistaConsentimiento));
            return true;

            static int ContarTarjetas(Control vista) => vista.GetLogicalDescendants().OfType<Border>()
                .Count(b => b.Classes.Contains("tarjeta") && !b.GetLogicalAncestors().OfType<EstadoVacio>().Any());

            static void ComprobarEstructura(Control vista, string titulo)
            {
                var encabezado = Assert.Single(vista.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal(titulo, encabezado.Titulo);
                Assert.NotEmpty(vista.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.NotEmpty(vista.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>());
            }
        });

    [Theory]
    [InlineData("ColorSobrePrimario", "ColorSuperficieMarca")]
    [InlineData("ColorSobrePrimarioAtenuado", "ColorSuperficieMarca")]
    [InlineData("ColorTextoSobreSecundario", "ColorAcentoBarraLateral")]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PaletaCarcasa_CumpleContrasteMinimoWcagAa(string claveTexto, string claveFondo) =>
        SesionAvalonia.Ejecutar(() =>
        {
            var aplicacion = Application.Current!;
            Assert.True(aplicacion.TryFindResource(claveTexto, ThemeVariant.Light, out var recursoTexto));
            Assert.True(aplicacion.TryFindResource(claveFondo, ThemeVariant.Light, out var recursoFondo));

            var texto = Assert.IsType<SolidColorBrush>(recursoTexto).Color;
            var fondo = Assert.IsType<SolidColorBrush>(recursoFondo).Color;
            var contraste = RelacionContraste(texto, fondo);

            Assert.True(contraste >= 4.5,
                $"El par {claveTexto} ({texto}) sobre {claveFondo} ({fondo}) obtuvo contraste {contraste:F2}:1 (< 4.5:1).");
            return true;
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void MainWindowViewModel_AlternarBarraLateral_ActualizaAnchoYTextoAccesible()
    {
        var modelo = new MainWindowViewModel();

        Assert.False(modelo.BarraLateralColapsada);
        Assert.True(modelo.BarraLateralExpandida);
        Assert.Equal(240, modelo.AnchoBarraLateral);
        Assert.Equal("Contraer menú lateral", modelo.TextoAlternarBarraLateral);
        Assert.Equal(IconoSicafin.Menu, modelo.IconoAlternarBarraLateral);

        modelo.AlternarBarraLateralCommand.Execute(null);

        Assert.True(modelo.BarraLateralColapsada);
        Assert.False(modelo.BarraLateralExpandida);
        Assert.Equal(64, modelo.AnchoBarraLateral);
        Assert.Equal("Expandir menú lateral", modelo.TextoAlternarBarraLateral);
        Assert.Equal(IconoSicafin.PanelExpandir, modelo.IconoAlternarBarraLateral);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public Task MainWindowViewModel_EstadoDeUsuarioYBanner_ReflejanPropiedadesDePresentacion() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var modelo = new MainWindowViewModel();

            Assert.Equal("S", modelo.InicialUsuario);
            Assert.Equal("Sin sesión activa", modelo.EtiquetaUsuario);
            Assert.Equal("Acceso al sistema", modelo.SubtituloUsuario);
            Assert.False(modelo.MostrarBannerEstado);

            modelo.EstaAutenticado = true;
            modelo.UsuarioAutenticado = "denis";
            modelo.MensajeEstado = "Verificación pendiente";

            Assert.Equal("D", modelo.InicialUsuario);
            Assert.Equal("denis", modelo.EtiquetaUsuario);
            Assert.Equal("Sesión vigente", modelo.SubtituloUsuario);
            Assert.True(modelo.MostrarBannerEstado);

            modelo.ManejarErrorSesion("E-SEG-SESION-VENCIDA");

            Assert.False(modelo.EstaAutenticado);
            Assert.False(modelo.MostrarBannerEstado);
            Assert.Equal(TipoNotificacion.Error, modelo.TipoNotificacionActual);
            Assert.Contains("Su sesión expiró", modelo.MensajeNotificacion);
            Assert.True(modelo.HayNotificacionAbierta);
            return true;
        });

    [Fact]
    public Task DialogoFormulario_ReemiteNotificacionSiElUsuarioReintentaConElMismoErrorTrasCerrarla() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var principal = new MainWindowViewModel();
            var dialogo = new DialogoFormulario
            {
                Titulo = "Validación",
                MensajeError = "Complete los campos obligatorios.",
                ComandoAceptar = new RelayCommand(() => { }),
            };
            var ventana = new Window
            {
                DataContext = principal,
                Content = dialogo,
                Width = 640,
                Height = 480,
            };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.True(principal.HayNotificacionAbierta);
                Assert.Equal("Complete los campos obligatorios.", principal.MensajeNotificacion);

                principal.LimpiarNotificacion();
                Assert.False(principal.HayNotificacionAbierta);

                var botonAceptar = Assert.IsType<Button>(dialogo.FindControl<Button>("BotonAceptar"));
                botonAceptar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                Assert.True(principal.HayNotificacionAbierta);
                Assert.Equal(TipoNotificacion.Error, principal.TipoNotificacionActual);
                Assert.Equal("Complete los campos obligatorios.", principal.MensajeNotificacion);
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task ModuloAIconoConverter_ResuelveGeometriaParaCadaModuloConocidoYRespaldo()
    {
        var modulos = new string?[]
        {
            "Institución",
            "Seguridad y acceso",
            "Socios",
            "Contabilidad",
            "Administración",
            "Otro",
            null,
        };

        var geometrias = await SesionAvalonia.Ejecutar(() =>
            modulos
                .Select(modulo => ModuloAIconoConverter.Instancia.Convert(
                    modulo,
                    typeof(Geometry),
                    null,
                    System.Globalization.CultureInfo.InvariantCulture))
                .ToArray());

        Assert.All(geometrias, geom => Assert.IsType<Geometry>(geom, exactMatch: false));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-10")]
    public async Task VentanaAcercaDe_RenderizaMarcaYUnicoBloqueDeAvisos()
    {
        var (titulo, texto) = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = new VentanaAcercaDe();
            ventana.Show();
            var avisos = ventana.GetLogicalDescendants().OfType<SelectableTextBlock>().Single().Text;
            ventana.Close();
            return (ventana.Title, avisos);
        });

        Assert.Equal("Acerca de SICAFIN", titulo);
        Assert.Contains("SICAFIN · Avisos de software de terceros", texto, StringComparison.Ordinal);
    }

    private static double RelacionContraste(Color primero, Color segundo)
    {
        var l1 = LuminanciaRelativa(primero);
        var l2 = LuminanciaRelativa(segundo);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double LuminanciaRelativa(Color color)
    {
        static double Canal(byte valor)
        {
            var srgb = valor / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Canal(color.R) + 0.7152 * Canal(color.G) + 0.0722 * Canal(color.B);
    }
}
