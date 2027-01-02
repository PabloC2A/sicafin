using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
[Trait("Historia", "U-00")]
public sealed class AccesoInstitucionEscritorioPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task PantallaAdministracion_ConservaControlesUnicosYEstilosInstitucionales()
    {
        using var manejador = new SocketsHttpHandler();
        using var canal = new CanalServicio(manejador);

        await SesionAvalonia.Ejecutar(() =>
        {
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 760, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var imagen = Assert.Single(vista.GetLogicalDescendants().OfType<Image>());
                Assert.NotNull(imagen.Source);

                var expansor = Assert.Single(vista.GetLogicalDescendants().OfType<Expander>());
                expansor.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                var botonConexion = Assert.Single(expansor.GetLogicalDescendants().OfType<Button>());
                Assert.Same(modelo.Conexion.VerificarConexionCommand, botonConexion.Command);

                Assert.Single(vista.GetLogicalDescendants().OfType<TextBox>(), c => c.PlaceholderText == "Nombre de usuario");
                Assert.Single(vista.GetLogicalDescendants().OfType<TextBox>(), c => c.PlaceholderText == "Contraseña");

                var botonIngreso = Assert.Single(vista.GetLogicalDescendants().OfType<Button>(), c => Equals(c.Content, "Iniciar sesión"));
                Assert.Contains("accent", botonIngreso.Classes);
                Assert.Contains("enviar-acceso", botonIngreso.Classes);
                Assert.True(botonIngreso.IsDefault);
                Assert.Contains(vista.GetLogicalDescendants().OfType<Border>(), b => b.Classes.Contains("formulario-acceso"));
                Assert.Equal(4, vista.GetLogicalDescendants().OfType<Border>().Count(b => b.Classes.Contains("tarjeta-modulo-acceso")));

                var marca = Assert.Single(vista.GetLogicalDescendants().OfType<Viewbox>(), v => v.Name == "PresentacionMarca");
                Assert.Equal(new Thickness(0, 0, 40, 0), marca.Margin);

                var enlaceAcercaDe = Assert.Single(vista.GetLogicalDescendants().OfType<Button>(), b => b.Name == "EnlaceAcercaDe");
                Assert.Equal("Acerca de SICAFIN", enlaceAcercaDe.Content);
                Assert.Contains("enlace-acceso", enlaceAcercaDe.Classes);
                Assert.True(enlaceAcercaDe.IsVisible);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task PantallaInstitucion_RenderizaEncabezadoEstadoVacioYCamposNombrados()
    {
        using var manejador = new SocketsHttpHandler();
        using var canal = new CanalServicio(manejador);

        await SesionAvalonia.Ejecutar(() =>
        {
            using var modelo = new PantallaInstitucionViewModel(canal);
            var vista = new PantallaInstitucion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 820, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var encabezado = Assert.Single(vista.GetLogicalDescendants().OfType<EncabezadoPagina>());
                Assert.Equal("Institución y oficina", encabezado.Titulo);
                Assert.True(vista.GetLogicalDescendants().OfType<GrillaCamposAdaptativa>().Count() >= 3);

                var botonEncabezado = encabezado.FindControl<Button>("BotonRecargarPagina");
                Assert.NotNull(botonEncabezado);
                Assert.True(botonEncabezado.IsVisible);
                Assert.Same(modelo.ConsultarCommand, botonEncabezado.Command);

                var estadoVacio = Assert.Single(vista.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.True(estadoVacio.IsVisible);

                modelo.Consultado = true;
                Dispatcher.UIThread.RunJobs();
                Assert.False(estadoVacio.IsVisible);

                Assert.Single(vista.GetLogicalDescendants().OfType<InsigniaEstado>());
                Assert.NotNull(vista.FindControl<TextBox>("RucCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoEntidadCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoJuridicoCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoRegularizacionCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("ReglaSocioGaranteCaja"));
                Assert.NotNull(vista.FindControl<TextBox>("DireccionOficina"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoVinculoCaja"));
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });
    }

    [Theory]
    [InlineData(false, false, false, false, TipoNotificacion.Informacion, "Ingrese los datos para configurar la caja.")]
    [InlineData(true, false, false, false, TipoNotificacion.Error, "El servidor indicó que la caja está configurada sin devolver sus datos. Consulte nuevamente.")]
    [InlineData(true, true, false, true, TipoNotificacion.Advertencia, "El servidor devolvió una configuración sin oficina o sin vínculo vigente. Esas actualizaciones requieren los datos registrados.")]
    [InlineData(true, true, true, false, TipoNotificacion.Advertencia, "El servidor devolvió una configuración sin oficina o sin vínculo vigente. Esas actualizaciones requieren los datos registrados.")]
    [InlineData(true, true, true, true, null, null)]
    [Trait("Criterio", "U-00/CA-6")]
    public Task PantallaInstitucion_DistingueLaPrimeraConfiguracionDeUnaRespuestaIncompleta(
        bool configurada, bool institucion, bool oficina, bool vinculo, TipoNotificacion? tipo, string? mensaje) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteConsultaInstitucion(configurada, institucion, oficina, vinculo);
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaInstitucionViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.Mensaje = "Resultado anterior";
            var avisos = new List<AvisoPantalla>();
            modelo.AvisoEmitido += (_, aviso) => avisos.Add(aviso);

            await modelo.ConsultarCommand.ExecuteAsync(null);

            Assert.Equal(mensaje, modelo.Mensaje);
            Assert.Equal(configurada && institucion, modelo.Configurada);
            Assert.Equal(!configurada || institucion, modelo.Consultado);
            if (tipo is null)
            {
                Assert.Empty(avisos);
            }
            else
            {
                var aviso = Assert.Single(avisos);
                Assert.Equal(tipo.Value, aviso.Tipo);
                Assert.Equal(mensaje, aviso.Mensaje);
            }
        });


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public Task PantallaAdministracion_DistingueLosEstadosDeConexionYPermiteReintentar(bool oscuro) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteDiagnostico();
            using var canal = new CanalServicio(transporte);
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window
            {
                Width = 1200,
                Height = 760,
                Content = vista,
                RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
            };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var expansor = Assert.Single(vista.GetLogicalDescendants().OfType<Expander>());
                Assert.Equal("Conexión al servidor", AutomationProperties.GetName(expansor));
                Assert.False(expansor.IsExpanded);
                var etiqueta = Assert.IsType<TextBlock>(vista.FindControl<TextBlock>("TextoEstadoConexion"));
                var punto = Assert.IsType<Ellipse>(vista.FindControl<Ellipse>("PuntoEstadoConexion"));
                Assert.Equal(9d, punto.Width);
                Assert.Equal(9d, punto.Height);
                AfirmarEstado("Sin comprobar", "#546A76");

                expansor.IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                var detalle = Assert.IsType<TextBlock>(vista.FindControl<TextBlock>("DetalleConexion"));
                var direccion = Assert.Single(expansor.GetLogicalDescendants().OfType<SelectableTextBlock>());
                var boton = Assert.Single(expansor.GetLogicalDescendants().OfType<Button>());
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(detalle));
                Assert.Equal(modelo.Conexion.DireccionServidor, direccion.Text);
                Assert.Equal("Comprobar conexión", AutomationProperties.GetName(boton));
                Assert.Equal("Conexión sin comprobar.", detalle.Text);

                var comando = modelo.Conexion.VerificarConexionCommand;
                var fallo = comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(comando.IsRunning);
                Assert.False(boton.IsEnabled);
                Assert.Equal("Comprobando la conexión…", detalle.Text);
                AfirmarEstado("Comprobando…", "#92400E");

                transporte.Responder("14");
                await fallo;
                Dispatcher.UIThread.RunJobs();
                Assert.False(comando.IsRunning);
                Assert.True(boton.IsEnabled);
                AfirmarEstado("Sin conexión", "#C5221F");
                Assert.Equal("No se pudo confirmar la conexión. Revise la red y que el servicio esté iniciado.", detalle.Text);

                transporte.PrepararOtraRespuesta();
                var reintento = comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.True(comando.IsRunning);
                AfirmarEstado("Comprobando…", "#92400E");

                transporte.Responder("16", "E-SEG-SESION");
                await reintento;
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsEnabled);
                AfirmarEstado("Conectado", "#137333");
                Assert.Equal("El servidor respondió mediante gRPC sobre TLS.", detalle.Text);

                transporte.PrepararOtraRespuesta();
                var cancelada = comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                AfirmarEstado("Comprobando…", "#92400E");
                comando.Cancel();
                await cancelada;
                Dispatcher.UIThread.RunJobs();
                Assert.False(comando.IsRunning);
                Assert.True(boton.IsEnabled);
                AfirmarEstado("Conectado", "#137333");

                void AfirmarEstado(string texto, string color)
                {
                    Assert.True(etiqueta.IsVisible);
                    Assert.Equal(texto, etiqueta.Text);
                    Assert.Equal(Color.Parse(color), Assert.IsAssignableFrom<ISolidColorBrush>(etiqueta.Foreground).Color);
                    Assert.Equal(Color.Parse(color), Assert.IsAssignableFrom<ISolidColorBrush>(punto.Fill).Color);
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public Task PantallaAdministracion_UsaCampoDeContraseniaConRevelacionYProteccion() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var manejador = new SocketsHttpHandler();
            using var canal = new CanalServicio(manejador);
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 760, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var campo = Assert.Single(vista.GetLogicalDescendants().OfType<CampoContrasenia>());
                var entrada = Assert.IsType<TextBox>(campo.FindControl<TextBox>("EntradaContrasenia"));
                var revelar = Assert.IsType<Button>(campo.FindControl<Button>("BotonRevelar"));
                Assert.Equal("Contraseña", entrada.PlaceholderText);
                Assert.Equal("Contraseña", AutomationProperties.GetName(entrada));

                modelo.Contrasenia = "secreta";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("secreta", entrada.Text);
                Assert.Equal('\u2022', entrada.PasswordChar);
                Assert.Equal("Mostrar contraseña", AutomationProperties.GetName(revelar));

                campo.Revelada = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal('\0', entrada.PasswordChar);
                Assert.Equal("Ocultar contraseña", AutomationProperties.GetName(revelar));

                modelo.Contrasenia = string.Empty;
                Dispatcher.UIThread.RunJobs();
                Assert.False(campo.Revelada);
                Assert.Equal(string.Empty, entrada.Text);
                Assert.Equal('\u2022', entrada.PasswordChar);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public Task PantallaAdministracion_MuestraProgresoYErrorConComponentesFluent() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var manejador = new SocketsHttpHandler();
            using var canal = new CanalServicio(manejador);
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 760, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var anillo = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                var aviso = Assert.Single(vista.GetLogicalDescendants().OfType<FAInfoBar>());
                Assert.False(aviso.IsOpen);

                modelo.Ocupado = true;
                modelo.MensajeError = "No se pudo iniciar sesión.";
                Dispatcher.UIThread.RunJobs();

                Assert.True(anillo.IsActive);
                Assert.True(anillo.IsVisible);
                var texto = Assert.Single(vista.GetLogicalDescendants().OfType<TextBlock>(),
                    t => t.Text == "Comprobando acceso…");
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(texto));
                Assert.True(aviso.IsOpen);
                Assert.Equal(FAInfoBarSeverity.Error, aviso.Severity);
                Assert.Equal("No se pudo iniciar sesión.", aviso.Message);
                Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(aviso));

                modelo.MensajeError = null;
                Dispatcher.UIThread.RunJobs();
                Assert.False(aviso.IsOpen);
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public Task PantallaAdministracion_EnterAvanzaDelUsuarioALaClave() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var manejador = new SocketsHttpHandler();
            using var canal = new CanalServicio(manejador);
            var modelo = new PantallaAdministracionViewModel(canal);
            var vista = new PantallaAdministracion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 760, Content = vista };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var usuario = Assert.IsType<TextBox>(vista.FindControl<TextBox>("UsuarioAcceso"));
                var campo = Assert.IsType<CampoContrasenia>(vista.FindControl<CampoContrasenia>("CampoClaveAcceso"));
                var clave = Assert.IsType<TextBox>(campo.FindControl<TextBox>("EntradaContrasenia"));
                Assert.True(usuario.Focus());
                Dispatcher.UIThread.RunJobs();

                ventana.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                ventana.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Dispatcher.UIThread.RunJobs();

                Assert.Same(clave, TopLevel.GetTopLevel(vista)?.FocusManager?.GetFocusedElement());
            }
            finally
            {
                ventana.Close();
            }

            return true;
        });

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public Task PantallaAdministracion_AlternaDisposicionSegunAncho() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var manejador = new SocketsHttpHandler();
            using var canal = new CanalServicio(manejador);
            var modelo = new PantallaAdministracionViewModel(canal);
            var vistaAncha = new PantallaAdministracion { DataContext = modelo };
            var ventanaAncha = new Window { Width = 1200, Height = 760, Content = vistaAncha };
            var vistaCompacta = new PantallaAdministracion { DataContext = modelo };
            var ventanaCompacta = new Window { Width = 780, Height = 700, Content = vistaCompacta };
            var vistaEstrecha = new PantallaAdministracion { DataContext = modelo };
            var ventanaEstrecha = new Window { Width = 400, Height = 700, Content = vistaEstrecha };

            try
            {
                ventanaAncha.Show();
                Dispatcher.UIThread.RunJobs();

                var panel = Assert.IsType<ScrollViewer>(vistaAncha.FindControl<ScrollViewer>("PanelFormulario"));
                var marca = Assert.IsType<Viewbox>(vistaAncha.FindControl<Viewbox>("PresentacionMarca"));
                var desplazamiento = Assert.IsType<ScrollViewer>(vistaAncha.FindControl<ScrollViewer>("DesplazamientoAcceso"));
                Assert.Multiple(
                    () => Assert.Equal(1, Grid.GetColumn(panel)),
                    () => Assert.Equal(0, Grid.GetRow(panel)),
                    () => Assert.Equal(2, Grid.GetRowSpan(panel)),
                    () => Assert.Equal(1, Grid.GetColumnSpan(panel)),
                    () => Assert.True(double.IsNaN(marca.Width)),
                    () => Assert.True(double.IsNaN(marca.Height)));
                Assert.Equal(new Thickness(0, 0, 40, 0), marca.Margin);
                Assert.Equal(ScrollBarVisibility.Disabled, desplazamiento.VerticalScrollBarVisibility);
                Assert.Equal(ScrollBarVisibility.Auto, panel.VerticalScrollBarVisibility);

                ventanaAncha.Close();
                ventanaCompacta.Show();
                Dispatcher.UIThread.RunJobs();

                var panelCompacto = Assert.IsType<ScrollViewer>(vistaCompacta.FindControl<ScrollViewer>("PanelFormulario"));
                var marcaCompacta = Assert.IsType<Viewbox>(vistaCompacta.FindControl<Viewbox>("PresentacionMarca"));
                var desplazamientoCompacto = Assert.IsType<ScrollViewer>(vistaCompacta.FindControl<ScrollViewer>("DesplazamientoAcceso"));
                Assert.Multiple(
                    () => Assert.Equal(0, Grid.GetColumn(panelCompacto)),
                    () => Assert.Equal(1, Grid.GetRow(panelCompacto)),
                    () => Assert.Equal(1, Grid.GetRowSpan(panelCompacto)),
                    () => Assert.Equal(2, Grid.GetColumnSpan(panelCompacto)));
                Assert.Equal(default, marcaCompacta.Margin);
                Assert.Equal(420d, marcaCompacta.Width);
                Assert.Equal(380d, marcaCompacta.Height);
                Assert.Equal(ScrollBarVisibility.Auto, desplazamientoCompacto.VerticalScrollBarVisibility);
                Assert.Equal(ScrollBarVisibility.Disabled, panelCompacto.VerticalScrollBarVisibility);

                ventanaCompacta.Close();
                ventanaEstrecha.Show();
                Dispatcher.UIThread.RunJobs();
                var formulario = Assert.IsType<Border>(vistaEstrecha.FindControl<Border>("FormularioAcceso"));
                var marcaEstrecha = Assert.IsType<Viewbox>(vistaEstrecha.FindControl<Viewbox>("PresentacionMarca"));
                Assert.Multiple(
                    () => Assert.Equal(new Thickness(22), formulario.Padding),
                    () => Assert.True(double.IsNaN(marcaEstrecha.Width)),
                    () => Assert.True(double.IsNaN(marcaEstrecha.Height)));
            }
            finally
            {
                ventanaAncha.Close();
                ventanaCompacta.Close();
                ventanaEstrecha.Close();
            }

            return true;
        });

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task Institucion_FichaPobladaConservaDatosYAccionesContextuales(int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFichaInstitucion();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaInstitucionViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            await modelo.ConsultarCommand.ExecuteAsync(null);
            var vista = new PantallaInstitucion { DataContext = modelo };
            var ventana = new Window { Width = ancho, Height = 800, Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.True(modelo.Configurada);
                Assert.Contains(modelo.Ficha, campo => campo.Etiqueta == "RUC" && campo.Valor == "1234567890001");
                var fila = Assert.Single(modelo.Historial);
                Assert.Equal("Documento de respaldo", fila.Documento);
                Assert.True(modelo.PuedeEditarOficina);
                Assert.False(modelo.MostrarFormularioVinculo);
                var oficina = vista.GetVisualDescendants().OfType<Border>().SingleOrDefault(c => c.Name == "CapturaOficinaInicial");
                var vinculo = Assert.Single(vista.GetVisualDescendants().OfType<Border>(), c => c.Name == "CapturaVinculo");
                var cancelar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(), c => c.Name == "CancelarCambioVinculo");
                Assert.False(oficina?.IsEffectivelyVisible ?? false);
                Assert.False(vinculo.IsVisible);
                modelo.AbrirCambioVinculoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.IsType<FormularioVinculoInstitucional>(modelo.ModeloFormularioFlotante);
                Assert.True(modelo.MostrarFormularioFlotante);
                Assert.False(modelo.FormularioFlotanteEsLateral);
                Assert.False(vinculo.IsVisible);
                modelo.CancelarCambioVinculoCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(vinculo.IsVisible);
                Assert.False(modelo.MostrarFormularioFlotante);
                Assert.Null(modelo.ModeloFormularioFlotante);
                Assert.False(modelo.MostrarFormularioVinculo);
                modelo.AbrirOficinaCommand.Execute(null);
                Assert.IsType<FormularioOficinaInstitucional>(modelo.ModeloFormularioFlotante);
                modelo.CerrarFormularioFlotanteCommand.Execute(null);
                Assert.False(modelo.MostrarFormularioFlotante);
                transporte.CodigoError = "14";
                await modelo.ConsultarCommand.ExecuteAsync(null);
                Assert.True(modelo.Consultado);
                Assert.True(modelo.Configurada);
                Assert.NotEmpty(modelo.Ficha);
                Assert.True(modelo.HayErrorConsultaInstitucional);
                transporte.CodigoError = "7";
                await modelo.ConsultarCommand.ExecuteAsync(null);
                Assert.False(modelo.Consultado);
                Assert.Empty(modelo.Ficha);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransporteFichaInstitucion : HttpMessageHandler
    {
        public string? CodigoError { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ObtenerConfiguracionInstitucional", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            if (CodigoError is not null)
            {
                var error = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Version = HttpVersion.Version20,
                    Content = new ByteArrayContent([]),
                };
                error.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
                error.Headers.TryAddWithoutValidation("grpc-status", CodigoError);
                return Task.FromResult(error);
            }

            var vinculo = new VinculoComunDatosContrato
            {
                DocumentoLegal = "Documento de respaldo",
                EntidadReferencia = "Entidad de referencia",
                VigenteDesde = "2025-01-01",
            };
            var respuesta = new ObtenerConfiguracionInstitucionalRespuesta
            {
                Exito = true,
                Configurada = true,
                Institucion = new InstitucionDatosContrato { InstitucionId = "interno", Ruc = "1234567890001", Denominacion = "Caja de prueba" },
                Oficina = new OficinaDatosContrato { OficinaId = "oficina-interna", Direccion = "Dirección de prueba" },
                VinculoVigente = vinculo,
            };
            respuesta.HistorialVinculos.Add(vinculo);
            var carga = respuesta.ToByteArray();
            var bytes = new byte[carga.Length + 5];
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), carga.Length);
            carga.CopyTo(bytes, 5);
            var mensaje = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(bytes),
            };
            mensaje.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            mensaje.TrailingHeaders.Add("grpc-status", "0");
            return Task.FromResult(mensaje);
        }
    }

    private sealed class TransporteDiagnostico : HttpMessageHandler
    {
        private TaskCompletionSource<HttpResponseMessage> _respuesta = CrearRespuestaPendiente();

        public void PrepararOtraRespuesta() => _respuesta = CrearRespuestaPendiente();

        public void Responder(string codigoGrpc, string? codigoError = null)
        {
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent([]),
            };
            respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            respuesta.Headers.TryAddWithoutValidation("grpc-status", codigoGrpc);
            if (codigoError is not null)
            {
                respuesta.Headers.TryAddWithoutValidation("codigo-error", codigoError);
            }

            _respuesta.SetResult(respuesta);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ConsultarEstadoComando", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            return _respuesta.Task.WaitAsync(cancellationToken);
        }

        private static TaskCompletionSource<HttpResponseMessage> CrearRespuestaPendiente() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class TransporteConsultaInstitucion(bool configurada, bool institucion, bool oficina, bool vinculo) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.EndsWith("/ObtenerConfiguracionInstitucional", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
            // ObtenerConfiguracionInstitucionalRespuesta: exito, configurada y presencia de mensajes 3–5.
            List<byte> carga = [8, 1, 16, configurada ? (byte)1 : (byte)0];
            if (institucion)
            {
                carga.AddRange([26, 0]);
            }

            if (oficina)
            {
                carga.AddRange([34, 0]);
            }

            if (vinculo)
            {
                carga.AddRange([42, 0]);
            }

            var bytes = new byte[carga.Count + 5];
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), carga.Count);
            carga.CopyTo(bytes, 5);
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(bytes),
            };
            respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            respuesta.TrailingHeaders.Add("grpc-status", "0");
            return Task.FromResult(respuesta);
        }
    }
}
