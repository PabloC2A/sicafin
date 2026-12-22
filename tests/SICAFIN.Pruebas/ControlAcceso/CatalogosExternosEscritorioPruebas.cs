using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Historia", "SCRUM-36")]
[Trait("Criterio", "SCRUM-36/CA-1")]
[Trait("Categoria", "Escritorio")]
public sealed class CatalogosExternosEscritorioPruebas
{
    private const string Permiso = "d13.mantener_catalogos_externos";

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogosPobladosMantienenElAnchoDelListado(int ancho) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true);
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var pantalla = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaCatalogosExternosViewModel>());
            await pantalla.ConsultarCommand.ExecuteAsync(null);
            var vista = new PantallaCatalogosExternos { DataContext = pantalla };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var tabla = Assert.Single(vista.GetVisualDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(), elemento => elemento.IsEffectivelyVisible);
                Assert.InRange(tabla.Bounds.Width, 1, ancho);
                Assert.NotEmpty(pantalla.PaginadorCatalogos.Elementos);
            }, ancho, 900);
        });

    [Theory]
    [InlineData("ADMINISTRADOR_SISTEMA", false)]
    [InlineData("AUDITOR", true)]
    public Task Consulta_NoSeOfreceSinRolYPermiso(string rol, bool permiso) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso));
            await EntrarAsync(composicion);
            Assert.DoesNotContain(composicion.ModeloPrincipal.Pantallas, p => p.Titulo is "Catálogos externos" or "Cargar catálogo externo" or "Consultar traducción de códigos");
        });

    [Fact]
    public Task Consulta_MuestraMetadataFiltraYDescartaResultadosAnteVacioOError() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true);
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.Pantallas, p => p.Titulo == "Catálogos externos");
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(ventana.GetVisualDescendants(), v => v.GetType().Name == "PantallaCatalogosExternos");
                Assert.Contains(ventana.GetVisualDescendants().OfType<EncabezadoPagina>(), c => c.Titulo == "Catálogos externos");
                var boton = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "ConsultarCatalogos");
                var filtro = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "CodigoEnte");
                Assert.Equal(200, filtro.MaxLength);
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(ventana, "Código del ente");
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Destinos de crédito", Textos(ventana));
                Assert.Contains("Superintendencia de Economía Popular y Solidaria", Textos(ventana));
                Assert.Contains("2026.11", Textos(ventana));
                Assert.Contains("28/11/2026", Textos(ventana));
                Assert.Contains(ventana.GetVisualDescendants().OfType<TextBlock>(), c => c.Text == "9");
                Assert.Contains(ventana.GetVisualDescendants().OfType<TextBlock>(), c => c.Text == "1");
                Assert.All(ventana.GetVisualDescendants().OfType<TextBlock>()
                    .Where(c => c.IsEffectivelyVisible && c.Text is "28/11/2026" or "VIGENTE DESDE"),
                    texto => Assert.Equal(Avalonia.Media.TextAlignment.Center, texto.TextAlignment));
                var tabla = Assert.Single(ventana.GetVisualDescendants().OfType<TablaEstandar>());
                var filas = Assert.IsType<ItemsControl>(tabla.Filas);
                var pie = Assert.IsType<PaginacionControl>(tabla.Pie);
                var paginador = Assert.IsAssignableFrom<IPaginable>(pie.DataContext);
                Assert.Equal(8, filas.ItemCount);
                Assert.Equal(9, paginador.TotalRegistros);
                Assert.Equal(2, paginador.TotalPaginas);
                Assert.DoesNotContain("Catálogo de prueba 9", Textos(ventana));
                paginador.PaginaSiguienteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, filas.ItemCount);
                Assert.Contains("Catálogo de prueba 9", Textos(ventana));
                Assert.DoesNotContain("Destinos de crédito", Textos(ventana));

                filtro.Text = " BCE ";
                transporte.Salida = "vacio";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, paginador.PaginaActual);
                Assert.Equal(0, filas.ItemCount);
                Assert.Contains("No encontramos catálogos para el ente indicado.", Textos(ventana));
                Assert.DoesNotContain("Destinos de crédito", Textos(ventana));

                transporte.Salida = "red";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No se pudo consultar. Compruebe la conexión e intente nuevamente.", Textos(ventana));
                Assert.True(Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), c => c.Name is null && c.Content?.ToString() == "Reintentar consulta").IsEffectivelyVisible);
                Assert.DoesNotContain("No encontramos catálogos para el ente indicado.", Textos(ventana));

                transporte.Salida = "sesion";
                await consultar.ExecuteAsync(null);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.False(modelo.EstaAutenticado);
                Assert.Equal(["", "", "BCE", "BCE", "BCE"], transporte.Filtros);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [Trait("Criterio", "SCRUM-36/CA-4")]
    [InlineData("exito")]
    [InlineData("rechazo")]
    [InlineData("perdida")]
    public Task Carga_ConfirmaValoresYHomologacionesEnUnaSolaEscritura(string escenario) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true) { EscenarioCarga = escenario };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.Pantallas, p => p.Titulo == "Cargar catálogo externo");
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var controles = ventana.GetVisualDescendants().OfType<TextBox>()
                    .Where(c => c.Name is { } nombre && !nombre.StartsWith("PART_", StringComparison.Ordinal))
                    .ToDictionary(c => c.Name!);
                var vista = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaCargarCatalogo>(), c => c.IsEffectivelyVisible);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Código del ente *", "Nombre del ente *", "Número de catálogo *", "Nombre de catálogo *",
                    "Versión de fuente *", "Valores *", "Homologaciones *", "Lista interna *", "Valor interno *");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Vigente desde *");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha del hecho *");
                controles["EnteCodigo"].Text = "SEPS";
                controles["EnteNombre"].Text = "Ente de prueba";
                controles["Numero"].Text = "018";
                controles["NombreCatalogo"].Text = "Destinos de crédito";
                controles["VersionFuente"].Text = "2026.11";
                FijarFecha(ventana, "VigenteDesde", new DateTime(2026, 11, 28));
                controles["Valores"].Text = "001\tProductivo\t2026-11-28";
                controles["Homologaciones"].Text = "DESTINOS\tP\t001\t2026-11-28";
                controles["ListaVerificacion"].Text = "DESTINOS";
                controles["ValorVerificacion"].Text = "P";
                FijarFecha(ventana, "FechaVerificacion", new DateTime(2026, 11, 29));
                var confirmar = Assert.Single(ventana.GetVisualDescendants().OfType<CheckBox>(), c => c.Name == "ConfirmarCarga");
                var botonCarga = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "EnviarCarga");
                Assert.False(botonCarga.IsEffectivelyEnabled);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, botonCarga.HorizontalAlignment);
                var enviar = Assert.IsAssignableFrom<IAsyncRelayCommand>(botonCarga.Command);
                await enviar.ExecuteAsync(null);
                Assert.Equal(0, transporte.Escrituras);
                confirmar.IsChecked = true;
                controles["VersionFuente"].Text = "2026.12";
                Assert.False(confirmar.IsChecked == true);
                confirmar.IsChecked = true;
                await enviar.ExecuteAsync(null);
                Assert.Equal(1, transporte.Escrituras);

                if (escenario == "perdida")
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.ConfirmarRecibo = true;
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Equal(1, transporte.Escrituras);
                }

                Dispatcher.UIThread.RunJobs();
                if (escenario == "rechazo")
                {
                    Assert.Contains("La traducción no pudo verificarse. (E-CMP-HOM-NO-ENCONTRADA)", Textos(ventana));
                    Assert.Equal("2026.12", controles["VersionFuente"].Text);
                }
                else
                {
                    Assert.Equal(string.Empty, controles["VersionFuente"].Text);
                }
            }
            finally
            {
                ventana.Close();
            }
        });


    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public Task Traduccion_UsaFechaDelHechoYNoConservaResultadosDeUnaConsultaAnterior() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true);
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.Pantallas.OfType<PantallaConsultarTraduccionViewModel>());
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var controles = ventana.GetVisualDescendants().OfType<TextBox>()
                    .Where(c => c.Name is { } nombre && !nombre.StartsWith("PART_", StringComparison.Ordinal))
                    .ToDictionary(c => c.Name!);
                var vista = Assert.Single(ventana.GetVisualDescendants().OfType<PantallaConsultarTraduccion>(), c => c.IsEffectivelyVisible);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "Lista interna *", "Código interno *", "Código del ente (opcional)", "Número de catálogo (opcional)");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha del hecho *");
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(), c => c.Name == "ConsultarTraduccion");
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);
                controles["ListaInterna"].Text = " DESTINOS ";
                controles["ValorInterno"].Text = "P";
                pantalla.FechaHecho = "2026-02-30";
                Assert.Equal(200, controles["CodigoEnte"].MaxLength);
                controles["CodigoEnte"].Text = " SEPS ";
                controles["NumeroCatalogo"].Text = "018";

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(transporte.FechasTraduccion);
                Assert.Contains("Ingrese la fecha del hecho en formato DD/MM/AAAA.", Textos(ventana));

                FijarFecha(ventana, "FechaHecho", new DateTime(2026, 11, 29));
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("001", Textos(ventana));
                Assert.Contains("Crédito productivo", Textos(ventana));
                var resultado = Assert.IsType<GrillaCamposAdaptativa>(vista.FindControl<GrillaCamposAdaptativa>("ResumenTraduccion"));
                Assert.True(resultado.IsEffectivelyVisible);
                Assert.Contains(resultado.GetVisualDescendants().OfType<SelectableTextBlock>(), c => c.Text == "001");
                Assert.Contains("018", Textos(ventana));

                FijarFecha(ventana, "FechaHecho", new DateTime(2026, 11, 27));
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain("001", Textos(ventana));
                Assert.False(resultado.IsEffectivelyVisible);
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No encontramos una homologación para esa fecha.", Textos(ventana));

                transporte.Salida = "red";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No se pudo consultar. Compruebe la conexión e intente nuevamente.", Textos(ventana));

                transporte.Salida = "sesion";
                await consultar.ExecuteAsync(null);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.Equal(["2026-11-29", "2026-11-27", "2026-11-27", "2026-11-27"], transporte.FechasTraduccion);
                Assert.False(modelo.PuedeVerificarCaptura);
            }
            finally
            {
                ventana.Close();
            }
        });


    private static void FijarFecha(Window ventana, string nombre, DateTime fecha)
    {
        var campo = Assert.Single(ventana.GetVisualDescendants().OfType<CampoFecha>(), c => c.Name == nombre);
        campo.SetCurrentValue(CalendarDatePicker.SelectedDateProperty, fecha);
        Dispatcher.UIThread.RunJobs();
    }

    private static string?[] Textos(Window ventana) =>
        [.. ventana.GetVisualDescendants().OfType<TextBlock>().Select(c => c.Text),
         .. ventana.GetVisualDescendants().OfType<SelectableTextBlock>().Select(c => c.Text)];

    private static async Task EntrarAsync(Composicion composicion)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(composicion.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "admin.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(composicion.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    public Task Referencia_RegistraUnaSolaRamaYVerificaElIdentificadorOriginal(bool politica, bool recuperar) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true) { RecuperarReferencia = recuperar };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.IsType<PantallaCatalogosExternosViewModel>(
                Assert.Single(modelo.Pantallas, p => p.Titulo == "Catálogos externos"));
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                T Visible<T>(string nombre) where T : Control => Assert.Single(
                    ventana.GetVisualDescendants().OfType<T>(), c => c.Name == nombre && c.IsEffectivelyVisible);
                Visible<Button>("NuevaReferencia").Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(Visible<CapaDialogo>("ModalReferencia").Lateral);
                Assert.False(Visible<Button>("MenuAdministracion").IsEffectivelyEnabled);
                Visible<ComboBox>("TipoReferencia").SelectedIndex = politica ? 1 : 0;
                Dispatcher.UIThread.RunJobs();
                var modal = Visible<DialogoRegistrarReferencia>("FormularioReferencia");
                Assert.Equal("Tipo de tabla *", Visible<TextBlock>("EtiquetaTipoReferencia").Text);
                Assert.Equal("Tipo de tabla de referencia",
                    Avalonia.Automation.AutomationProperties.GetName(Visible<ComboBox>("TipoReferencia")));
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(modal, politica
                    ? ["Tipo de registro *", "Evento de inicio *", "Plazo en años *"]
                    : ["Nivel *", "Nombre *", "Ejemplo *"]);
                if (politica)
                {
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SelectorBuscable>(modal, "Norma vigente *");
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SelectorBuscable>(modal, "Artículo normativo *");
                }
                var grilla = Visible<GrillaCamposAdaptativa>(politica ? "CamposPoliticaReferencia" : "CamposJerarquiaReferencia");
                Assert.Equal(2, grilla.ColumnDefinitions.Count);
                string articulo = transporte.ArticuloId;
                if (politica)
                {
                    Visible<TextBox>("TipoRegistroReferencia").Text = "Acta de prueba";
                    Assert.Equal("Soporte *", Visible<TextBlock>("EtiquetaSoporteReferencia").Text);
                    var soporte = Visible<ComboBox>("SoporteReferencia");
                    Assert.Equal("Soporte documental", Avalonia.Automation.AutomationProperties.GetName(soporte));
                    soporte.SelectedIndex = 1;
                    Visible<TextBox>("EventoReferencia").Text = "Cierre del expediente";
                    Visible<TextBox>("AniosReferencia").Text = "0";

                }
                else
                {
                    Visible<TextBox>("NivelReferencia").Text = "-1";
                    Visible<TextBox>("NombreReferencia").Text = "Nivel de prueba";
                    Visible<TextBox>("EjemploReferencia").Text = "Ejemplo sintético";
                }
                var confirmar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("ConfirmarReferencia").Command);
                await confirmar.ExecuteAsync(null);
                Assert.Null(transporte.Referencia);
                if (politica)
                {
                    await Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("ConsultarNormasReferencia").Command).ExecuteAsync(null);
                    Dispatcher.UIThread.RunJobs();
                    Visible<SelectorBuscable>("NormaReferencia").ElementoSeleccionado = Assert.Single(pantalla.NormasReferencia);
                    await Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("ConsultarArticulosReferencia").Command).ExecuteAsync(null);
                    Dispatcher.UIThread.RunJobs();
                    Visible<SelectorBuscable>("ArticuloReferencia").ElementoSeleccionado = Assert.Single(pantalla.ArticulosReferencia);
                }
                else
                {
                    Visible<TextBox>("NivelReferencia").Text = "0";
                }
                await confirmar.ExecuteAsync(null);

                if (recuperar)
                {
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.False(Visible<Button>("ConfirmarReferencia").IsEffectivelyEnabled);
                    transporte.ConfirmarRecibo = true;
                    transporte.IdReferenciaIncorrecto = true;
                    var verificar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Visible<Button>("VerificarReferencia").Command);
                    await verificar.ExecuteAsync(null);
                    Assert.True(modelo.PuedeVerificarCaptura);
                    transporte.IdReferenciaIncorrecto = false;
                    await verificar.ExecuteAsync(null);
                    Assert.False(modelo.PuedeVerificarCaptura);
                }
                var captura = Assert.IsAssignableFrom<IMessage>(transporte.Referencia);
                Assert.Equal(1, transporte.EscriturasReferencia);
                Assert.Equal(politica ? 2 : 1, Convert.ToInt32(Campo(captura, "tipo_tabla"), System.Globalization.CultureInfo.InvariantCulture));
                if (politica)
                {
                    Assert.Null(Campo(captura, "jerarquia"));
                    var retencion = Assert.IsAssignableFrom<IMessage>(Campo(captura, "politica_retencion"));
                    Assert.Equal(0, Campo(retencion, "anios"));
                    Assert.Equal(articulo, Campo(retencion, "articulo_id"));
                    Assert.Equal(string.Empty, Campo(retencion, "politica_retencion_id"));
                    Assert.Contains("Política de retención registrada", pantalla.Mensaje, StringComparison.Ordinal);
                    Assert.DoesNotContain(transporte.PoliticaId, pantalla.Mensaje, StringComparison.Ordinal);
                }
                else
                {
                    Assert.Null(Campo(captura, "politica_retencion"));
                    Assert.Equal(0, Campo(Assert.IsAssignableFrom<IMessage>(Campo(captura, "jerarquia")), "nivel"));
                    Assert.Contains("Nivel: 0", pantalla.Mensaje, StringComparison.Ordinal);
                }
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<CapaDialogo>(),
                    c => c.Name == "ModalReferencia" && c.IsEffectivelyVisible);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        public string? Salida { get; set; }
        public List<string> Filtros { get; } = [];
        public List<string> FechasTraduccion { get; } = [];

        public string? EscenarioCarga { get; init; }
        public bool ConfirmarRecibo { get; set; }
        public int Escrituras { get; private set; }
        private string? _comandoCarga;
        public bool RecuperarReferencia { get; init; }
        public int EscriturasReferencia { get; private set; }
        public bool IdReferenciaIncorrecto { get; set; }
        public IMessage? Referencia { get; private set; }
        public string NormaId { get; } = Guid.CreateVersion7().ToString("D");
        public string ArticuloId { get; } = Guid.CreateVersion7().ToString("D");
        public string PoliticaId { get; } = Guid.CreateVersion7().ToString("D");


        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Segments[^1] == "IniciarSesion")
            {
                var acceso = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", "admin.prueba"), ("token_sesion", "sesion-sintetica"));
                ((IList)Campo(acceso, "roles")).Add(rol);
                if (permiso)
                {
                    ((IList)Campo(acceso, "permisos")).Add(Permiso);
                }

                ContratosGrpcPrueba.AplicarCapacidades(acceso);
                return Grpc(acceso);
            }

            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "RegistrarTablaReferencia" || metodo == "ConsultarEstadoComando" && Referencia is not null)
            {
                return await ProbarReferenciaAsync(request, metodo, cancellationToken);
            }

            if (metodo is "CargarCatalogoExterno" or "ConsultarEstadoComando")
            {
                return await ProbarCargaAsync(request, metodo, cancellationToken);
            }


            if (metodo == "ConsultarNormasYObligaciones")
            {
                var articulos = Mensaje("Regulacion.ConsultarNormasYObligacionesRespuesta", ("exito", true));
                var cuerpo = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                var consulta = ContratosGrpcPrueba.LeerSolicitud("Regulacion.ConsultarNormasYObligacionesSolicitud", cuerpo);
                var filtro = ContratosGrpcPrueba.Campo<string>(consulta, "norma_id");
                ContratosGrpcPrueba.Agregar(articulos, "normas", Mensaje("Regulacion.NormaDatos",
                    ("norma_id", NormaId), ("numero", "001"), ("titulo", "Norma de archivo")));
                if (!string.IsNullOrEmpty(filtro))
                {
                    Assert.Equal(NormaId, filtro);
                    ContratosGrpcPrueba.Agregar(articulos, "articulos", Mensaje("Regulacion.ArticuloNormaDatos",
                        ("articulo_id", ArticuloId), ("norma_id", NormaId), ("numero", "12")));
                }
                return Grpc(articulos);
            }

            if (metodo == "TraducirCodigoExterno")
            {
                return await ProbarTraduccionAsync(request, cancellationToken);
            }

            Assert.Equal("/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/ListarCatalogosExternos", request.RequestUri.AbsolutePath);
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var solicitud = Mensaje("ControlAcceso.ListarCatalogosExternosSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            Filtros.Add((string)Campo(solicitud, "ente_codigo"));
            Assert.False((bool)Campo(solicitud, "incluir_valores"));

            var respuesta = Mensaje("ControlAcceso.ListarCatalogosExternosRespuesta", ("exito", true));
            if (Salida == "red")
            {
                return Grpc(respuesta, "14");
            }

            if (Salida == "sesion")
            {
                return Grpc(Mensaje("ControlAcceso.ListarCatalogosExternosRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-SEG-SESION-VENCIDA"), ("mensaje", "La sesión caducó.")))));
            }

            if (Salida != "vacio")
            {
                ((IList)Campo(respuesta, "catalogos")).Add(Mensaje("ControlAcceso.CatalogoExternoDatosContrato",
                    ("ente_codigo", "SEPS"), ("ente_nombre", "Superintendencia de Economía Popular y Solidaria"),
                    ("numero", "018"), ("nombre", "Destinos de crédito"), ("version_fuente", "2026.11"),
                    ("vigente_desde", "2026-11-28")));

                for (var fila = 2; fila <= 9; fila++)
                {
                    ((IList)Campo(respuesta, "catalogos")).Add(Mensaje("ControlAcceso.CatalogoExternoDatosContrato",
                        ("ente_codigo", "SEPS"), ("numero", $"{fila}"), ("nombre", $"Catálogo de prueba {fila}")));
                }
            }

            return Grpc(respuesta);
        }

        private async Task<HttpResponseMessage> ProbarReferenciaAsync(HttpRequestMessage request, string metodo, CancellationToken ct)
        {
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            if (metodo == "RegistrarTablaReferencia")
            {
                EscriturasReferencia++;
                Referencia = Mensaje("ControlAcceso.RegistrarTablaReferenciaSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
                var id = (string)Campo((IMessage)Campo(Referencia, "comando_id"), "valor");
                Assert.True(Guid.TryParseExact(id, "D", out var comando));
                Assert.Equal(7, comando.Version);
                if (RecuperarReferencia)
                {
                    return Grpc(Mensaje("ControlAcceso.RegistrarTablaReferenciaRespuesta"), "2");
                }

                var respuesta = Mensaje("ControlAcceso.RegistrarTablaReferenciaRespuesta", ("exito", true),
                    ("tipo_tabla", Campo(Referencia, "tipo_tabla")));
                if (Campo(Referencia, "politica_retencion") is IMessage politica)
                {
                    var datos = Mensaje("ControlAcceso.PoliticaRetencionDatosContrato", ("politica_retencion_id", PoliticaId),
                        ("tipo_registro", Campo(politica, "tipo_registro")), ("soporte", Campo(politica, "soporte")),
                        ("evento_inicio", Campo(politica, "evento_inicio")), ("anios", Campo(politica, "anios")),
                        ("articulo_id", Campo(politica, "articulo_id")));
                    respuesta.Descriptor.FindFieldByName("politica_retencion").Accessor.SetValue(respuesta, datos);
                }
                else
                {
                    respuesta.Descriptor.FindFieldByName("jerarquia").Accessor.SetValue(respuesta, Campo(Referencia, "jerarquia"));
                }
                return Grpc(respuesta);
            }

            var consulta = Mensaje("Comun.ConsultaEstadoComandoSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            var registro = Referencia!;
            Assert.Equal(Campo(registro, "comando_id"), Campo(consulta, "comando_id"));
            var retencion = Campo(registro, "politica_retencion") as IMessage;
            var nivel = Campo(registro, "jerarquia") as IMessage;
            var json = JsonSerializer.Serialize(new
            {
                huella = new string('a', 64),
                respuesta = new
                {
                    tipoTabla = retencion is null ? "JERARQUIA_NORMATIVA" : "POLITICA_RETENCION",
                    jerarquia = nivel is null ? null : new { nivel = Campo(nivel, "nivel"), nombre = Campo(nivel, "nombre"), ejemplo = Campo(nivel, "ejemplo") },
                    politicaRetencion = retencion is null ? null : new
                    {
                        politicaRetencionId = PoliticaId,
                        tipoRegistro = Campo(retencion, "tipo_registro"),
                        soporte = "DIGITAL",
                        eventoInicio = Campo(retencion, "evento_inicio"),
                        anios = Campo(retencion, "anios"),
                        articuloId = Campo(retencion, "articulo_id"),
                    },
                },
            });
            return Grpc(Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", ConfirmarRecibo),
                ("operacion", "D13.RegistrarTablaReferencia"),
                ("registro_id", IdReferenciaIncorrecto ? "1" : retencion is null ? "0" : PoliticaId),
                ("entidad_tabla", retencion is null ? "reg_jerarquia_normativa" : "aud_politica_retencion"), ("resultado_json", json)));
        }

        private async Task<HttpResponseMessage> ProbarCargaAsync(HttpRequestMessage request, string metodo, CancellationToken ct)
        {
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var tipo = metodo == "CargarCatalogoExterno" ? "ControlAcceso.CargarCatalogoExternoSolicitud" : "Comun.ConsultaEstadoComandoSolicitud";
            var solicitud = Mensaje(tipo).Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            var id = (string)Campo((IMessage)Campo(solicitud, "comando_id"), "valor");
            Assert.True(Guid.TryParseExact(id, "D", out var comando));
            Assert.Equal(7, comando.Version);
            if (metodo == "ConsultarEstadoComando")
            {
                Assert.Equal(_comandoCarga, id);
                return Grpc(Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", ConfirmarRecibo),
                    ("operacion", "D13.CargarCatalogoExterno"), ("registro_id", "catalogo-confirmado")));
            }

            Escrituras++;
            _comandoCarga = id;
            Assert.Equal("2026.12", Campo(solicitud, "version_fuente"));
            var valor = Assert.Single(((IList)Campo(solicitud, "valores")).Cast<IMessage>());
            var enlace = Assert.Single(((IList)Campo(solicitud, "homologaciones")).Cast<IMessage>());
            Assert.Equal("001", Campo(valor, "codigo"));
            Assert.Equal("001", Campo(enlace, "codigo_externo"));
            Assert.Equal("DESTINOS", Campo(solicitud, "lista_verificacion"));
            Assert.Equal("P", Campo(solicitud, "valor_verificacion"));
            Assert.Equal("2026-11-29", Campo(solicitud, "fecha_verificacion"));
            return EscenarioCarga switch
            {
                "perdida" => Grpc(Mensaje("ControlAcceso.CargarCatalogoExternoRespuesta"), "14"),
                "rechazo" => Grpc(Mensaje("ControlAcceso.CargarCatalogoExternoRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-CMP-HOM-NO-ENCONTRADA"), ("mensaje", "La traducción no pudo verificarse."))))),
                _ => Grpc(Mensaje("ControlAcceso.CargarCatalogoExternoRespuesta", ("exito", true), ("codigo_verificado", "001"))),
            };
        }

        private async Task<HttpResponseMessage> ProbarTraduccionAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/TraducirCodigoExterno", request.RequestUri!.AbsolutePath);
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var solicitud = Mensaje("ControlAcceso.TraducirCodigoExternoSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            Assert.Equal("DESTINOS", Campo(solicitud, "lista_interna"));
            Assert.Equal("P", Campo(solicitud, "valor_interno"));
            Assert.Equal("SEPS", Campo(solicitud, "ente_codigo"));
            Assert.Equal("018", Campo(solicitud, "catalogo_numero"));
            var fecha = (string)Campo(solicitud, "fecha_hecho");
            FechasTraduccion.Add(fecha);
            const string tipo = "ControlAcceso.TraducirCodigoExternoRespuesta";
            return Salida switch
            {
                "red" => Grpc(Mensaje(tipo), "14"),
                "sesion" => Grpc(Mensaje(tipo, ("error", Mensaje("Comun.Error",
                    ("codigo", "E-SEG-SESION-VENCIDA"), ("mensaje", "La sesión caducó."))))),
                _ when fecha == "2026-11-29" => Grpc(Mensaje(tipo, ("exito", true), ("encontrado", true),
                    ("codigo_externo", "001"), ("descripcion", "Crédito productivo"), ("catalogo_numero", "018"))),
                _ => Grpc(Mensaje(tipo, ("exito", true))),
            };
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

    private static object Campo(IMessage mensaje, string campo) =>
        mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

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
