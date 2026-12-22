using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-38")]
[Trait("Categoria", "Escritorio")]
public sealed class NormativaEscritorioPruebas
{
    private const string Permiso = "d12.definir_producto_de_ahorro";

    [Theory]
    [InlineData("REPRESENTANTE_LEGAL", false)]
    [InlineData("AUDITOR", true)]
    public Task Normativa_NoSeOfreceSinRolYPermiso(string rol, bool permiso) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso));
            await EntrarAsync(composicion);
            Assert.DoesNotContain(composicion.ModeloPrincipal.Pantallas, p => p is PantallaNormativaViewModel);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-7")]
    public Task Normativa_AltaUsaContratoExactoYConservaCapturaSiSePierdeLaRespuesta(bool recuperar) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new Transporte("REPRESENTANTE_LEGAL", true) { PerderRespuestaAlta = recuperar };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var pantalla = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaNormativaViewModel>());
            await ConVistaAsync(composicion, pantalla, async ventana =>
            {
                var nuevo = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "NuevoProductoAhorro");
                nuevo.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var panel = Assert.Single(ventana.GetVisualDescendants().OfType<CapaDialogo>(), c => c.Name == "PanelAltaAhorro");
                Assert.True(panel.Lateral && panel.IsEffectivelyVisible);
                var editor = Assert.Single(panel.GetVisualDescendants().OfType<EditorProductoAhorro>());
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(editor, "Vigente desde *");
                var campos = Assert.IsType<SICAFIN.Escritorio.Controles.Diseno.GrillaCamposAdaptativa>(
                    editor.FindControl<Control>("CamposCondicionesProducto"));
                Assert.Equal(2, campos.ColumnDefinitions.Count);

                void CambiarTexto(string nombre, string valor) =>
                    Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), t => t.Name == nombre).Text = valor;

                CambiarTexto("CodigoProductoAhorro", "AHO-NUEVO");
                CambiarTexto("NombreProductoAhorro", "Ahorro de prueba");
                CambiarTexto("MinimoAperturaAhorro", "15,00");
                CambiarTexto("SaldoMinimoAhorro", "5.01");
                CambiarTexto("TasaInicialAhorro", "4,01234");
                var resolucion = transporte.ResolucionCatalogoId;
                var selectorResolucion = Assert.Single(ventana.GetVisualDescendants().OfType<SelectorBuscable>(), c => c.Name == "ResolucionProductoAhorro");
                Assert.NotEmpty(pantalla.ResolucionesDisponibles);
                selectorResolucion.ElementoSeleccionado = pantalla.ResolucionesDisponibles[0];
                Assert.Single(ventana.GetVisualDescendants().OfType<CampoFecha>(), f => f.Name == "VigenciaProductoAhorro")
                    .SelectedDate = new DateTime(2026, 11, 28);
                var guardar = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "GuardarProductoAhorro");
                var comando = Assert.IsAssignableFrom<IAsyncRelayCommand>(guardar.Command);
                await comando.ExecuteAsync(null);
                Assert.Empty(transporte.Altas);
                Assert.True(guardar.IsEffectivelyVisible);
                Assert.Contains("Tasa", pantalla.Mensaje, StringComparison.OrdinalIgnoreCase);

                CambiarTexto("TasaInicialAhorro", "4,0123");
                if (recuperar)
                {
                    CambiarTexto("AporteProductoAhorro", "0");
                    Assert.Single(ventana.GetVisualDescendants().OfType<ComboBox>(), c => c.Name == "PeriodicidadProductoAhorro")
                        .SelectedIndex = 1;
                }
                await comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                if (recuperar)
                {
                    Assert.True(guardar.IsEffectivelyVisible);
                    Assert.False(guardar.IsEffectivelyEnabled);
                    Assert.True(composicion.ModeloPrincipal.PuedeVerificarCaptura);
                    var cantidadEnvios = transporte.Altas.Count;
                    transporte.ConfirmarAlta = true;
                    await pantalla.VerificarCommand.ExecuteAsync(null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(cantidadEnvios, transporte.Altas.Count);
                    Assert.False(composicion.ModeloPrincipal.PuedeVerificarCaptura);
                }
                Assert.NotEmpty(transporte.Altas);
                var alta = transporte.Altas[0];
                Assert.All(transporte.Altas, intento => Assert.Equal(alta, intento));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(alta, "comando_id"), "valor")).Version);
                Assert.Equal("AHO-NUEVO", Campo<string>(alta, "codigo"));
                Assert.Equal("Ahorro de prueba", Campo<string>(alta, "nombre"));
                Assert.Equal(1500, Campo<long>(alta, "monto_minimo_apertura_centavos"));
                Assert.Equal(501, Campo<long>(alta, "saldo_minimo_centavos"));
                Assert.Equal(40_123, Campo<long>(alta, "tasa_nominal_anual_millonesimas"));
                Assert.Equal("2026-11-28", Campo<string>(alta, "vigente_desde"));
                Assert.Equal(resolucion, Campo<string>(alta, "resolucion_id"));
                Assert.False(Campo<bool>(alta, "activar_al_definir"));
                Assert.Equal(recuperar, alta.Descriptor.FindFieldByName("aporte_periodico_centavos").Accessor.HasValue(alta));
                Assert.Equal(0, Campo<long>(alta, "aporte_periodico_centavos"));
                Assert.Equal(recuperar ? "MENSUAL" : string.Empty, Campo<string>(alta, "periodicidad"));
                Assert.Contains(transporte.ProductoId, pantalla.Mensaje, StringComparison.Ordinal);
                Assert.False(guardar.IsEffectivelyVisible);
            });
        });

    [Fact]
    public Task Normativa_ConsultaPorGrpcYMuestraImportesTasasYEstadosSinConservarFilasAnteriores() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new Transporte("REPRESENTANTE_LEGAL", true);
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.Pantallas.OfType<PantallaNormativaViewModel>());
            await ConVistaAsync(composicion, pantalla, async ventana =>
            {
                Assert.Single(ventana.GetVisualDescendants().OfType<PantallaNormativa>());
                var encabezado = Assert.Single(ventana.GetVisualDescendants().OfType<EncabezadoPagina>());
                var boton = encabezado.FindControl<Button>("BotonRecargarPagina");
                Assert.NotNull(boton);
                Assert.True(boton.IsVisible);
                Assert.Same(pantalla.ConsultarCommand, boton.Command);
                var filtro = Assert.Single(ventana.GetVisualDescendants().OfType<CheckBox>(), c => c.Name == "SoloActivos");
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var paginacion = Assert.Single(ventana.GetVisualDescendants().OfType<PaginacionControl>());
                Assert.True(paginacion.IsEffectivelyVisible);
                Assert.Contains("Ahorro a la vista", Textos(ventana));
                Assert.Contains("Activo", Textos(ventana));
                Assert.Contains("$ 15.00", Textos(ventana));
                Assert.Contains("$ 5.01", Textos(ventana));
                Assert.Contains("4,0123 % · 28/11/2026 a 31/12/2026", Textos(ventana));

                filtro.IsChecked = true;
                transporte.Salida = "vacio";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(paginacion.IsEffectivelyVisible);
                Assert.Contains("No encontramos productos de ahorro activos.", Textos(ventana));
                Assert.DoesNotContain("Ahorro a la vista", Textos(ventana));

                transporte.Salida = "red";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No se pudo consultar. Compruebe la conexión e intente nuevamente.", Textos(ventana));

                transporte.Salida = "sesion";
                await consultar.ExecuteAsync(null);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.False(modelo.EstaAutenticado);
                Assert.Equal([false, false, true, true, true], transporte.Filtros);
            });
        });

    [Theory]
    [InlineData("Activar", "EN_EVALUACION", false, false)]
    [InlineData("Activar", "SUSPENDIDO", true, false)]
    [InlineData("Suspender", "ACTIVO", true, false)]
    [InlineData("Retirar", "SUSPENDIDO", true, false)]
    [InlineData("FijarTasa", "ACTIVO", true, false)]
    [InlineData("FijarTasa", "ACTIVO", true, true)]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-3")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-7")]
    public Task Normativa_OperaElProductoConsultadoConElFormularioCorrespondiente(
        string accion, string estado, bool evaluacionExistente, bool recuperar) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("REPRESENTANTE_LEGAL", true)
            {
                Estado = estado,
                EvaluacionExistente = evaluacionExistente,
                PerderRespuestaCambio = recuperar,
            };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var pantalla = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaNormativaViewModel>());
            await ConVistaAsync(composicion, pantalla, async ventana =>
            {
                T Visible<T>(string nombre) where T : Control => Assert.Single(
                    ventana.GetVisualDescendants().OfType<T>(), c => c.Name == nombre && c.IsEffectivelyVisible);
                await Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("BotonRecargarPagina").Command).ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var botonAccion = Visible<Button>(accion + "Ahorro");
                var etiquetaAccion = accion == "FijarTasa" ? "Fijar tasa" : accion;
                Assert.Equal(etiquetaAccion, AutomationProperties.GetName(botonAccion));
                Assert.Equal(etiquetaAccion, ToolTip.GetTip(botonAccion));
                Assert.IsType<Material.Icons.Avalonia.MaterialIcon>(botonAccion.Content);
                Assert.True(botonAccion.Focusable);
                botonAccion.Command!.Execute(botonAccion.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                var drawer = accion == "Activar" && !evaluacionExistente;
                Assert.Equal(drawer, Visible<CapaDialogo>("SuperficieAccionAhorro").Lateral);
                Assert.False(Visible<Button>("MenuAdministracion").IsEffectivelyEnabled);
                var resolucion = transporte.ResolucionCatalogoId;
                Visible<SelectorBuscable>("ResolucionAccionAhorro").ElementoSeleccionado = pantalla.ResolucionesDisponibles[0];
                var aceptar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("ConfirmarAccionAhorro").Command);
                if (drawer)
                {
                    Visible<TextBox>("RiesgosAhorro").Text = "Riesgo sintético";
                    Visible<ComboBox>("NivelRiesgoAhorro").SelectedIndex = 0;
                    Visible<TextBox>("ControlesAhorro").Text = "Control sintético";
                    var fechaEvaluacion = Visible<CampoFecha>("FechaEvaluacionAhorro");
                    var etiqueta = Assert.IsType<TextBlock>(Avalonia.Automation.AutomationProperties.GetLabeledBy(fechaEvaluacion));
                    Assert.Equal("Fecha de evaluación *", etiqueta.Text);
                    var campos = Assert.Single(fechaEvaluacion.GetVisualAncestors()
                        .OfType<SICAFIN.Escritorio.Controles.Diseno.GrillaCamposAdaptativa>());
                    Assert.Equal(2, campos.ColumnDefinitions.Count);
                    fechaEvaluacion.SelectedDate = new DateTime(2026, 11, 27);
                }
                if (accion == "Retirar")
                {
                    Visible<CheckBox>("IndicarFechaRetiroAhorro").IsChecked = true;
                    Dispatcher.UIThread.RunJobs();
                    await aceptar.ExecuteAsync(null);
                    Assert.Empty(transporte.Cambios);
                    Visible<CampoFecha>("FechaAccionAhorro").SelectedDate = new DateTime(2026, 12, 31);
                }
                else if (accion == "FijarTasa")
                {
                    Visible<CampoFecha>("FechaAccionAhorro").SelectedDate = new DateTime(2026, 12, 1);
                    Visible<TextBox>("TasaAccionAhorro").Text = "4,01234";
                }

                if (accion == "FijarTasa")
                {
                    await aceptar.ExecuteAsync(null);
                    Assert.Empty(transporte.Cambios);
                    Visible<TextBox>("TasaAccionAhorro").Text = recuperar ? "4,0123" : "0";
                }
                await aceptar.ExecuteAsync(null);
                if (recuperar)
                {
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(composicion.ModeloPrincipal.PuedeVerificarCaptura);
                    Assert.False(Visible<Button>("ConfirmarAccionAhorro").IsEffectivelyEnabled);
                    transporte.ConfirmarCambio = true;
                    transporte.TablaCambio = "cmp_producto_financiero";
                    var verificar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("VerificarAccionAhorro").Command);
                    await verificar.ExecuteAsync(null);
                    Assert.True(composicion.ModeloPrincipal.PuedeVerificarCaptura);
                    Assert.DoesNotContain(transporte.TasaId, pantalla.Mensaje ?? string.Empty, StringComparison.Ordinal);
                    transporte.TablaCambio = "aho_tasa_ahorro";
                    await verificar.ExecuteAsync(null);
                    Assert.False(composicion.ModeloPrincipal.PuedeVerificarCaptura);
                }

                var (metodo, captura) = Assert.Single(transporte.Cambios);
                Assert.Equal(accion == "FijarTasa" ? "FijarTasaAhorro" : accion + "ProductoAhorro", metodo);
                Assert.Equal(transporte.ProductoId, Campo<string>(captura, "producto_id"));
                Assert.Equal(resolucion, Campo<string>(captura, "resolucion_id"));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(captura, "comando_id"), "valor")).Version);
                if (accion == "Activar")
                {
                    var evaluacion = Campo<IMessage?>(captura, "evaluacion_riesgo");
                    if (drawer)
                    {
                        Assert.NotNull(evaluacion);
                        Assert.Equal("BAJO", Campo<string>(evaluacion, "nivel_riesgo"));
                        Assert.Equal("2026-11-27", Campo<string>(evaluacion, "fecha"));
                    }
                    else
                    {
                        Assert.Null(evaluacion);
                    }
                }
                if (accion == "Retirar")
                {
                    Assert.Equal("2026-12-31", Campo<string>(captura, "vigente_hasta"));
                }
                if (accion == "FijarTasa")
                {
                    Assert.Equal(recuperar ? 40_123 : 0L, Campo<long>(captura, "tasa_nominal_anual_millonesimas"));
                    Assert.Equal("2026-12-01", Campo<string>(captura, "vigente_desde"));
                    Assert.Contains(transporte.TasaId, pantalla.Mensaje, StringComparison.Ordinal);
                }
                else
                {
                    Assert.Contains(transporte.ProductoId, pantalla.Mensaje, StringComparison.Ordinal);
                }
            });
        });

    [Fact]
    public Task Normativa_ConservaElSubmenuYPaginaOchoFilasSinAccionesParaRetirados() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("REPRESENTANTE_LEGAL", true) { Estado = "RETIRADO", CantidadProductos = 9 };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.IsType<PantallaNormativaViewModel>(Assert.Single(modelo.PantallasAdminProductos));
            Assert.DoesNotContain(pantalla, modelo.PantallasBarraLateral);
            await ConVistaAsync(composicion, pantalla, async ventana =>
            {
                var admin = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "MenuAdministracion");
                var flyout = Assert.IsType<FAMenuFlyout>(admin.Flyout);
                var grupo = Assert.Single(flyout.Items.OfType<FAMenuFlyoutItem>(), item => item.Text == "Productos");
                Assert.Equal("Productos", grupo.CommandParameter);
                Assert.DoesNotContain(flyout.Items.OfType<FAMenuFlyoutSubItem>(), item => item.Text == "Productos");
                await pantalla.ConsultarCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var paginador = pantalla.PaginadorProductos;
                Assert.Equal(8, paginador.Elementos.Count);
                Assert.Equal(2, paginador.TotalPaginas);
                Assert.All(paginador.Elementos, fila => Assert.True(fila.SinAcciones));
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(), b =>
                    b.IsEffectivelyVisible && b.Name is "ActivarAhorro" or "SuspenderAhorro" or "RetirarAhorro" or "FijarTasaAhorro");
                paginador.PaginaActual = 2;
                Assert.Single(paginador.Elementos);
            });
        });

    private static async Task ConVistaAsync(Composicion composicion, IPantalla pantalla, Func<Window, Task> comprobar)
    {
        composicion.ModeloPrincipal.AbrirPantallaCommand.Execute(pantalla);
        var ventana = composicion.CrearVentanaPrincipal();
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            await comprobar(ventana);
        }
        finally
        {
            ventana.Close();
        }
    }

    private static string?[] Textos(Window ventana) =>
        [.. ventana.GetVisualDescendants().OfType<TextBlock>().Select(c => c.Text),
         .. ventana.GetVisualDescendants().OfType<SelectableTextBlock>().Select(c => c.Text)];

    private static async Task EntrarAsync(Composicion composicion)
    {
        var modelo = composicion.ModeloPrincipal;
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
        acceso.NombreUsuario = "representante.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(modelo.EstaAutenticado, acceso.MensajeError);
    }

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        public string? Salida { get; set; }
        public List<bool> Filtros { get; } = [];
        public List<IMessage> Altas { get; } = [];
        public bool PerderRespuestaAlta { get; init; }
        public bool ConfirmarAlta { get; set; }
        public string ProductoId { get; } = Guid.CreateVersion7().ToString("D");
        public string VersionProductoId { get; } = Guid.CreateVersion7().ToString("D");
        public string TasaId { get; } = Guid.CreateVersion7().ToString("D");
        public string ResolucionCatalogoId { get; } = Guid.CreateVersion7().ToString("D");
        public string Estado { get; set; } = "ACTIVO";
        public bool EvaluacionExistente { get; init; }
        public bool PerderRespuestaCambio { get; init; }
        public bool ConfirmarCambio { get; set; }
        public string TablaCambio { get; set; } = "aho_tasa_ahorro";
        public int CantidadProductos { get; init; } = 1;
        public List<(string Metodo, IMessage Captura)> Cambios { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Segments[^1] == "IniciarSesion")
            {
                var acceso = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", "representante.prueba"), ("token_sesion", "sesion-sintetica"));
                Repetido(acceso, "roles").Add(rol);
                if (permiso)
                {
                    Repetido(acceso, "permisos").Add(Permiso);
                }

                ContratosGrpcPrueba.AplicarCapacidades(acceso);
                return Grpc(acceso);
            }

            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (request.RequestUri.AbsolutePath == "/sicafin.regulacion.v1.ServicioNormasYParametros/DefinirProductoAhorro")
            {
                var alta = Mensaje("Regulacion.DefinirProductoAhorroSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                Altas.Add(alta);
                return PerderRespuestaAlta
                    ? Grpc(Mensaje("Regulacion.ProductoAhorroRespuesta"), "14")
                    : Grpc(Mensaje("Regulacion.ProductoAhorroRespuesta",
                        ("producto", Mensaje("Regulacion.ProductoAhorroDatos", ("producto_id", ProductoId),
                            ("estado", "EN_EVALUACION"), ("nombre", Campo<string>(alta, "nombre"))))));
            }
            if (request.RequestUri.AbsolutePath == "/sicafin.comun.v1.ServicioComun/ConsultarEstadoComando")
            {
                var consulta = Mensaje("Comun.ConsultaEstadoComandoSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                if (Cambios.Count > 0)
                {
                    var (metodo, cambio) = Cambios[0];
                    Assert.Equal(Campo<IMessage>(cambio, "comando_id"), Campo<IMessage>(consulta, "comando_id"));
                    return Grpc(ConfirmarCambio
                        ? Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", true), ("operacion", metodo),
                            ("registro_id", TasaId), ("entidad_tabla", TablaCambio),
                            ("resultado_json", JsonSerializer.Serialize(new
                            {
                                huella = new string('a', 64),
                                respuesta = new
                                {
                                    tasaId = TasaId,
                                    versionProductoId = VersionProductoId,
                                    tasaNominalAnualMillonesimas = Campo<long>(cambio, "tasa_nominal_anual_millonesimas"),
                                    vigenteDesde = Campo<string>(cambio, "vigente_desde"),
                                    resolucionId = Campo<string>(cambio, "resolucion_id"),
                                },
                            })))
                        : Mensaje("Comun.ConsultaEstadoComandoRespuesta"));
                }
                Assert.Equal(Campo<IMessage>(Altas[0], "comando_id"), Campo<IMessage>(consulta, "comando_id"));
                return Grpc(ConfirmarAlta
                    ? Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", true),
                        ("operacion", "DefinirProductoAhorro"), ("registro_id", ProductoId))
                    : Mensaje("Comun.ConsultaEstadoComandoRespuesta"));
            }

            var operacion = request.RequestUri.Segments[^1];
            if (operacion is "ActivarProductoAhorro" or "SuspenderProductoAhorro" or "RetirarProductoAhorro" or "FijarTasaAhorro")
            {
                var cambio = Mensaje($"Regulacion.{operacion}Solicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
                Cambios.Add((operacion, cambio));
                if (operacion == "FijarTasaAhorro")
                {
                    return PerderRespuestaCambio
                        ? Grpc(Mensaje("Regulacion.TasaAhorroRespuesta"), "2")
                        : Grpc(Mensaje("Regulacion.TasaAhorroRespuesta", ("tasa", Mensaje("Regulacion.TasaAhorroDatos",
                            ("tasa_id", TasaId), ("version_producto_id", VersionProductoId),
                            ("tasa_nominal_anual_millonesimas", Campo<long>(cambio, "tasa_nominal_anual_millonesimas")),
                            ("vigente_desde", Campo<string>(cambio, "vigente_desde")), ("resolucion_id", Campo<string>(cambio, "resolucion_id"))))));
                }
                Estado = operacion switch
                {
                    "ActivarProductoAhorro" => "ACTIVO",
                    "SuspenderProductoAhorro" => "SUSPENDIDO",
                    _ => "RETIRADO",
                };
                return Grpc(Mensaje("Regulacion.ProductoAhorroRespuesta", ("producto", Mensaje("Regulacion.ProductoAhorroDatos",
                    ("producto_id", ProductoId), ("estado", Estado), ("resolucion_id", Campo<string>(cambio, "resolucion_id")),
                    ("vigente_hasta", operacion == "RetirarProductoAhorro" ? Campo<string>(cambio, "vigente_hasta") : string.Empty)))));
            }

            if (request.RequestUri.AbsolutePath == "/sicafin.gobierno.v1.ServicioGobierno/ConsultarSesionesYResoluciones")
            {
                var govResp = Mensaje("Gobierno.ConsultarSesionesYResolucionesRespuesta", ("exito", true));
                Repetido(govResp, "resoluciones").Add(Mensaje(
                    "Gobierno.ResolucionConsultaResumen",
                    ("resolucion_id", ResolucionCatalogoId),
                    ("numero", "RES-001"),
                    ("sesion_inicio_utc", "2026-11-01T00:00:00Z")));
                return Grpc(govResp);
            }

            Assert.Equal("/sicafin.regulacion.v1.ServicioNormasYParametros/ConsultarProductosAhorro", request.RequestUri.AbsolutePath);
            var solicitud = Mensaje("Regulacion.ConsultarProductosAhorroSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            var filtro = solicitud.Descriptor.FindFieldByName("solo_activos");
            Filtros.Add((bool)filtro.Accessor.GetValue(solicitud));

            var respuesta = Mensaje("Regulacion.ListadoProductosAhorroRespuesta");
            if (Salida == "vacio")
            {
                return Grpc(respuesta);
            }

            if (Salida == "red")
            {
                return Grpc(respuesta, "14");
            }

            if (Salida == "sesion")
            {
                return Grpc(Mensaje("Regulacion.ListadoProductosAhorroRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-SEG-SESION-VENCIDA"), ("mensaje", "La sesión caducó.")))));
            }

            var condiciones = Mensaje("Regulacion.CondicionesAhorroDatos", ("version_producto_id", VersionProductoId), ("saldo_minimo_centavos", 501L));
            Repetido(condiciones, "tasas").Add(Mensaje("Regulacion.TasaAhorroDatos",
                ("tasa_nominal_anual_millonesimas", 40_123L), ("vigente_desde", "2026-11-28"), ("vigente_hasta", "2026-12-31")));
            for (var i = 0; i < CantidadProductos; i++)
            {
                Repetido(respuesta, "productos").Add(Mensaje("Regulacion.ProductoAhorroDatos", ("codigo", "AHO-VISTA"),
                    ("producto_id", i == 0 ? ProductoId : Guid.CreateVersion7().ToString("D")),
                    ("evaluacion_riesgo_id", EvaluacionExistente ? Guid.CreateVersion7().ToString("D") : string.Empty),
                    ("nombre", "Ahorro a la vista"), ("estado", Estado), ("monto_minimo_apertura_centavos", 1500L),
                    ("condiciones", condiciones)));
            }
            return Grpc(respuesta);
        }
    }

    private static IMessage Mensaje(string tipo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var mensaje = (IMessage)Activator.CreateInstance(contratos.GetType($"SICAFIN.Contratos.{tipo}", throwOnError: true)!)!;
        foreach (var (campo, valor) in valores)
        {
            mensaje.Descriptor.FindFieldByName(campo).Accessor.SetValue(mensaje, valor);
        }

        return mensaje;
    }

    private static IList Repetido(IMessage mensaje, string campo) =>
        (IList)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static T Campo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static HttpResponseMessage Grpc(IMessage mensaje, string estado = "0")
    {
        var bytes = new byte[5 + mensaje.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), bytes.Length - 5);
        mensaje.ToByteArray().CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(estado == "0" ? bytes : []),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", estado);
        return respuesta;
    }
}
