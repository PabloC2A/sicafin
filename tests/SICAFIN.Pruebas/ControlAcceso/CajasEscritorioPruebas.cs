using System.Buffers.Binary;
using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Historia", "SCRUM-35")]
[Trait("Categoria", "Escritorio")]
public sealed class CajasEscritorioPruebas
{
    private const string Permiso = "d13.configurar_cajas_y_tipos_de_transaccion";

    [Fact]
    public Task Cajas_MuestraElLimiteALaDerechaYPermiteEditarConUnIconoAccesible() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("ADMINISTRADOR_SISTEMA", true, false));
            await EntrarAsync(composicion);
            var modelo = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaCajasViewModel>());
            await modelo.ConsultarCommand.ExecuteAsync(null);
            modelo.PaginadorCajas.PaginaSiguienteCommand.Execute(null);
            var fila = Assert.Single(modelo.PaginadorCajas.Elementos);
            var vista = new PantallaCajas { DataContext = modelo };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var editar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.Name == "EditarCajaExistente" && boton.IsEffectivelyVisible);
                Assert.IsAssignableFrom<Control>(editar.Content);
                Assert.Equal(new Avalonia.Thickness(0), editar.BorderThickness);
                Assert.Equal(Avalonia.Media.Colors.Transparent, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(editar.Background).Color);
                Assert.Equal("Editar caja", Avalonia.Automation.AutomationProperties.GetName(editar));
                Assert.Equal("Editar caja", ToolTip.GetTip(editar));
                Assert.Same(modelo.EditarCajaCommand, editar.Command);
                Assert.Same(fila, editar.CommandParameter);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Center, editar.HorizontalAlignment);

                var montos = vista.GetVisualDescendants().OfType<TextBlock>()
                    .Where(texto => texto.IsEffectivelyVisible && (texto.Text == "LÍMITE DE EFECTIVO" || texto.Text == fila.Limite));
                Assert.Collection(montos,
                    encabezado => Assert.Equal(Avalonia.Media.TextAlignment.Right, encabezado.TextAlignment),
                    dato => Assert.Equal(Avalonia.Media.TextAlignment.Right, dato.TextAlignment));

                editar.Command!.Execute(editar.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(fila, modelo.CajaEnEdicion);
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista, "Tipo de caja *", "Límite de efectivo (USD) *");
            });
        });

    [Fact]
    public Task Cajas_NoMuestraElEstadoVacioMientrasEsperaLaConsulta() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var permitirRespuesta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true, false)
            {
                AntesDeListar = ct =>
                {
                    inicio.TrySetResult();
                    return permitirRespuesta.Task.WaitAsync(ct);
                },
            };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaCajasViewModel>());
            var vista = new PantallaCajas { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var estado = Assert.Single(vista.GetVisualDescendants().OfType<EstadoVacio>());
                Assert.True(estado.IsEffectivelyVisible);

                var consulta = modelo.ConsultarCommand.ExecuteAsync(null);
                try
                {
                    await inicio.Task.WaitAsync(TestContext.Current.CancellationToken);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(modelo.Ocupado);
                    Assert.False(estado.IsEffectivelyVisible);
                }
                finally
                {
                    permitirRespuesta.TrySetResult();
                    await consulta;
                }

                Assert.False(modelo.Ocupado);
                Assert.True(modelo.PaginadorCajas.HayResultados);
                Assert.False(estado.IsEffectivelyVisible);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Ayuda_BuscaLocalmenteYOfreceGuiaSoloACajasAutorizadas(bool autorizado) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("ADMINISTRADOR_SISTEMA", autorizado, false));
            await EntrarAsync(composicion);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                var abrir = Assert.IsType<Button>(ventana.GetVisualDescendants().SingleOrDefault(c => c.Name == "AbrirBusquedaGlobal"));
                abrir.Command!.Execute(abrir.CommandParameter);
                Dispatcher.UIThread.RunJobs();
                var modal = Assert.IsType<SICAFIN.Escritorio.Controles.Dialogos.CapaDialogo>(
                    ventana.FindControl<Control>("ModalAyudaEscritorio"));
                Assert.True(modal.IsEffectivelyVisible);
                var consulta = Assert.Single(modal.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "ConsultaGlobal");
                Assert.True(consulta.IsFocused);
                Assert.Contains(ventana.KeyBindings, atajo => ReferenceEquals(atajo.Command, abrir.Command));
                consulta.Text = "configurar CAJÁ";
                Dispatcher.UIThread.RunJobs();
                var resultados = modal.GetVisualDescendants().OfType<Button>()
                    .Where(b => b.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(b) == "Guía: Configurar una caja")
                    .ToArray();
                Assert.Equal(autorizado ? 1 : 0, resultados.Length);

                if (autorizado)
                {
                    var guia = resultados[0];
                    guia.Command!.Execute(guia.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(modal.Lateral);
                    var siguiente = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), b => b.Name == "SiguientePasoAyuda");
                    Assert.True(siguiente.IsEffectivelyEnabled);
                    siguiente.Command!.Execute(null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.IsEffectivelyVisible && texto.Text == "Paso 2 de 4");
                }

                modal.ComandoCerrar!.Execute(null);
                Assert.False(modal.IsVisible);
                var asistente = Assert.IsType<Button>(ventana.GetVisualDescendants().SingleOrDefault(c => c.Name == "AbrirAsistenteGlobal"));
                Assert.Equal("Asistente", Avalonia.Automation.AutomationProperties.GetName(asistente));

                if (autorizado)
                {
                    abrir.Command.Execute(abrir.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                    consulta.Text = "cajas";
                    Dispatcher.UIThread.RunJobs();
                    var destino = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), boton =>
                        boton.IsEffectivelyVisible && boton.CommandParameter is ResultadoAyuda { EsGuia: false, Titulo: "Cajas y fondos" });
                    destino.Command!.Execute(destino.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(modal.IsVisible);
                    Assert.IsType<PantallaCajasViewModel>(composicion.ModeloPrincipal.PantallaActiva);
                    var contextual = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(),
                        boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Guía de esta pantalla"));
                    contextual.Command!.Execute(null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.IsEffectivelyVisible && texto.Text == "Paso 2 de 4");
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    [Theory]
    [InlineData("ADMINISTRADOR_SISTEMA", true, false, true)]
    [InlineData("ADMINISTRADOR_SISTEMA", false, false, false)]
    [InlineData("AUDITOR", true, false, false)]
    [InlineData("ADMINISTRADOR_SISTEMA", true, true, false)]
    public Task Cajas_SoloAdministradorConPermisoYNoAuditor(string rol, bool permiso, bool dobleRol, bool visible) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso, dobleRol));
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            Assert.Equal(visible, modelo.PantallasAdminOrganizacion.Any(p => p.Titulo == "Cajas y fondos"));
            Assert.Equal(visible, modelo.PantallasAdminSistema.Any(p => p.Titulo == "Tipos de transacción"));
            Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p.Titulo == "Cajas y fondos");
            Assert.DoesNotContain(modelo.PantallasBarraLateral, p => p.Titulo == "Tipos de transacción");
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public Task TiposTransaccion_ConsultaFiltraYPaginaYConfiguraSoloUnTipoPermitido(bool editar) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true, false) { IncluirTipos = true, SinOficina = true };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.PantallasAdminSistema, p => p.Titulo == "Tipos de transacción");
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var consultar = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "ConsultarTiposTransaccion");
                await Assert.IsAssignableFrom<IAsyncRelayCommand>(consultar.Command).ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.Single(ventana.GetVisualDescendants().OfType<TablaEstandar>());
                var filas = Assert.IsType<ItemsControl>(tabla.Filas);
                var paginador = Assert.IsAssignableFrom<IPaginable>(Assert.IsType<PaginacionControl>(tabla.Pie).DataContext);
                string?[] Textos() => ventana.GetVisualDescendants().OfType<TextBlock>().Where(c => c.IsEffectivelyVisible).Select(c => c.Text).ToArray();

                Assert.Equal(8, filas.ItemCount);
                Assert.Equal(9, paginador.TotalRegistros);
                Assert.Contains("Desde USD 120,05", Textos());
                Assert.Contains("Para todo monto", Textos());
                Assert.Contains("Egreso", Textos());
                paginador.PaginaSiguienteCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, filas.ItemCount);
                Assert.Contains("MULTA", Textos());
                Assert.Contains("No permitido", Textos());
                Assert.DoesNotContain(ventana.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == "ConfigurarTipoTransaccion" && b.IsEffectivelyVisible);

                var buscar = Assert.Single(ventana.GetVisualDescendants().OfType<CampoBusqueda>());
                buscar.TextoBusqueda = "retiro";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, paginador.PaginaActual);
                Assert.Equal(1, filas.ItemCount);
                Assert.Contains("RETIRO", Textos());
                Assert.DoesNotContain("MULTA", Textos());

                buscar.TextoBusqueda = string.Empty;
                Assert.Single(ventana.GetVisualDescendants().OfType<CheckBox>(), c => c.Name == "SoloTiposPermitidos").IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(8, paginador.TotalRegistros);
                Assert.Equal(1, paginador.TotalPaginas);
                Assert.DoesNotContain("MULTA", Textos());
                Assert.Equal(1, transporte.ConsultasListar);
                Assert.Equal(0, transporte.ConsultasOficina);
                Assert.Empty(transporte.Altas);
                if (editar)
                {
                    var boton = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b =>
                        b.Name == "ConfigurarTipoTransaccion" && b.IsEffectivelyVisible &&
                        b.CommandParameter is FilaTipoTransaccion { Codigo: "DEPOSITO" });
                    Assert.IsAssignableFrom<Control>(boton.Content);
                    Assert.Equal("Configurar tipo de transacción", Avalonia.Automation.AutomationProperties.GetName(boton));
                    Assert.Equal("Configurar tipo de transacción", ToolTip.GetTip(boton));
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Center, boton.HorizontalAlignment);
                    var umbralListado = Assert.Single(ventana.GetVisualDescendants().OfType<TextBlock>(),
                        texto => texto.IsEffectivelyVisible && texto.Text == "Desde USD 120,05");
                    Assert.Equal(Avalonia.Media.TextAlignment.Right, umbralListado.TextAlignment);
                    boton.Command!.Execute(boton.CommandParameter);
                    Dispatcher.UIThread.RunJobs();
                    var dialogo = Assert.Single(ventana.GetVisualDescendants().OfType<DialogoConfigurarTipo>(),
                        control => control.IsEffectivelyVisible);
                    var identificacion = Assert.IsType<Border>(dialogo.FindControl<Border>("IdentificacionTipo"));
                    Assert.Contains(identificacion.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == "DEPOSITO");
                    AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(dialogo, "Módulo", "Naturaleza", "Umbral de doble firma (USD)");
                    var grillaOpciones = Assert.IsType<SICAFIN.Escritorio.Controles.Diseno.GrillaCamposAdaptativa>(
                        dialogo.FindControl<Control>("OpcionesTipoTransaccion"));
                    Assert.Equal(2, grillaOpciones.ColumnDefinitions.Count);
                    Assert.Collection(grillaOpciones.GetVisualDescendants().OfType<CheckBox>(),
                        efectivo => Assert.Equal(0, Grid.GetColumn(efectivo)),
                        firma => Assert.Equal(1, Grid.GetColumn(firma)));
                    var campo = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), b => b.Name == "UmbralTipoTransaccion");
                    var guardar = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == "GuardarTipoTransaccion");
                    var comando = Assert.IsAssignableFrom<IAsyncRelayCommand>(guardar.Command);
                    campo.Text = "1,234";
                    await comando.ExecuteAsync(null);
                    Assert.Empty(transporte.Altas);
                    campo.Text = "12,34";
                    await comando.ExecuteAsync(null);
                    Assert.Single(transporte.Altas);
                    Assert.Contains("Configuración guardada", Assert.IsType<PantallaTiposTransaccionViewModel>(pantalla).Mensaje,
                        StringComparison.Ordinal);
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public Task Cajas_SinOficinaNoHabilitaElAltaNiEnvíaCajas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true, false) { SinOficina = true };
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var cajas = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaCajasViewModel>());
            await cajas.ConsultarCommand.ExecuteAsync(null);
            cajas.NuevaCajaCommand.Execute(null);
            await cajas.GuardarCajaCommand.ExecuteAsync(null);
            Assert.False(cajas.MostrarFormulario);
            Assert.Equal(0, cajas.PaginadorCajas.TotalRegistros);
            Assert.Equal(0, transporte.ConsultasListar);
            Assert.Empty(transporte.Altas);
            Assert.Contains("Configure la institución y su oficina", cajas.Mensaje, StringComparison.Ordinal);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    [Trait("Criterio", "SCRUM-35/CA-2")]
    public Task Cajas_ListaOchoRegistraSoloLaCajaYVerificaSinReenviar(bool perderRespuesta) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true, false) { PerderRespuesta = perderRespuesta };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            await EntrarAsync(composicion);
            var modelo = composicion.ModeloPrincipal;
            var pantalla = Assert.Single(modelo.PantallasAdminOrganizacion, p => p.Titulo == "Cajas y fondos");
            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Button Boton(string nombre) => Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), b => b.Name == nombre);
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Boton("ConsultarCajas").Command);
                Assert.False(Boton("NuevaCaja").IsEffectivelyEnabled);
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.Single(ventana.GetVisualDescendants().OfType<TablaEstandar>());
                var filas = Assert.IsType<ItemsControl>(tabla.Filas);
                var paginador = Assert.IsAssignableFrom<IPaginable>(Assert.IsType<PaginacionControl>(tabla.Pie).DataContext);
                Assert.Equal(9, paginador.TotalRegistros);
                Assert.Equal(8, filas.ItemCount);
                paginador.PaginaSiguienteCommand.Execute(null);
                Assert.Equal(1, filas.ItemCount);

                Boton("NuevaCaja").Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Single(ventana.GetVisualDescendants().OfType<ComboBox>(), c => c.Name == "TipoCaja").SelectedIndex = 1;
                var limite = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "LimiteEfectivoCaja");
                var guardar = Boton("GuardarCaja");
                var comando = Assert.IsAssignableFrom<IAsyncRelayCommand>(guardar.Command);
                limite.Text = "120,055";
                await comando.ExecuteAsync(null);
                Assert.Empty(transporte.Altas);
                limite.Text = "120,05";
                await comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var alta = Assert.Single(transporte.Altas);
                var caja = Assert.Single(Campo<IList>(alta, "cajas").Cast<IMessage>());
                Assert.Empty(Campo<IList>(alta, "tipos_transaccion"));
                Assert.Empty(Campo<string>(caja, "caja_id"));
                Assert.Equal(transporte.OficinaId, Campo<string>(caja, "oficina_id"));
                Assert.Equal(2, Convert.ToInt32(Campo<object>(caja, "tipo"), CultureInfo.InvariantCulture));
                Assert.Equal(12_005, Campo<long>(Campo<IMessage>(caja, "limite_efectivo"), "centavos"));
                Assert.Equal(7, Guid.Parse(Campo<string>(Campo<IMessage>(alta, "comando_id"), "valor")).Version);

                if (perderRespuesta)
                {
                    Assert.True(modelo.PuedeVerificarCaptura);
                    Assert.False(guardar.IsEffectivelyEnabled);
                    transporte.Confirmar = true;
                    await modelo.VerificarCapturaCommand.ExecuteAsync(null);
                    Assert.False(modelo.PuedeVerificarCaptura);
                    Assert.Single(transporte.Altas);
                    Assert.Equal(2, transporte.ConsultasListar);
                }

                Dispatcher.UIThread.RunJobs();
                Assert.Equal(10, paginador.TotalRegistros);
                Assert.Equal(8, filas.ItemCount);
                Assert.False(guardar.IsEffectivelyVisible);
            }
            finally
            {
                ventana.Close();
            }
        });

    private static async Task EntrarAsync(Composicion composicion)
    {
        var acceso = Assert.IsType<PantallaAdministracionViewModel>(composicion.ModeloPrincipal.PantallaActiva);
        acceso.NombreUsuario = "admin.prueba";
        acceso.Contrasenia = "ClaveSintetica";
        await acceso.IniciarSesionCommand.ExecuteAsync(null);
        Assert.True(composicion.ModeloPrincipal.EstaAutenticado, acceso.MensajeError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public Task Cajas_EditarConservaElIdentificadorYActualizaSinDuplicar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("ADMINISTRADOR_SISTEMA", true, false);
            using var composicion = new Composicion(transporte);
            await EntrarAsync(composicion);
            var cajas = Assert.Single(composicion.ModeloPrincipal.Pantallas.OfType<PantallaCajasViewModel>());
            await cajas.ConsultarCommand.ExecuteAsync(null);
            var fila = cajas.PaginadorCajas.Elementos[0];
            cajas.EditarCajaCommand.Execute(fila);
            Assert.Same(fila, cajas.CajaEnEdicion);
            Assert.Equal("0,00", cajas.LimiteEfectivo);
            cajas.TipoCaja = cajas.TiposCaja[1];
            cajas.LimiteEfectivo = "120,05";
            await cajas.GuardarCajaCommand.ExecuteAsync(null);
            var envio = Assert.Single(transporte.Altas);
            Assert.Empty(Campo<IList>(envio, "tipos_transaccion"));
            var entrada = Assert.Single(Campo<IList>(envio, "cajas").Cast<IMessage>());
            Assert.Equal(fila.CajaId, Campo<string>(entrada, "caja_id"));
            Assert.Equal(fila.OficinaId, Campo<string>(entrada, "oficina_id"));
            Assert.Equal(12_005L, Campo<long>(Campo<IMessage>(entrada, "limite_efectivo"), "centavos"));
            Assert.Equal(9, cajas.PaginadorCajas.TotalRegistros);
            var actualizada = Assert.Single(cajas.PaginadorCajas.Elementos, c => c.CajaId == fila.CajaId);
            Assert.Equal("Fondo", actualizada.Tipo);
            Assert.Equal("USD 120,05", actualizada.Limite);
            Assert.Null(cajas.CajaEnEdicion);
        });

    private sealed class Transporte(string rol, bool permiso, bool dobleRol) : HttpMessageHandler
    {
        private IMessage? _nueva;
        public string OficinaId { get; } = Guid.CreateVersion7().ToString("D");
        public List<IMessage> Altas { get; } = [];
        public int ConsultasListar { get; private set; }
        public int ConsultasOficina { get; private set; }
        public bool PerderRespuesta { get; init; }
        public bool Confirmar { get; set; }
        public bool SinOficina { get; init; }
        public bool IncluirTipos { get; init; }
        public Func<CancellationToken, Task>? AntesDeListar { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var sesion = Mensaje("ControlAcceso.IniciarSesionRespuesta", ("exito", true), ("token_sesion", "sesion-ficticia"),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")));
                Campo<IList>(sesion, "roles").Add(rol);
                if (dobleRol)
                {
                    Campo<IList>(sesion, "roles").Add("AUDITOR");
                }
                if (permiso)
                {
                    Campo<IList>(sesion, "permisos").Add(Permiso);
                }
                return Responder(sesion);
            }

            Assert.Equal("sesion-ficticia", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            if (metodo == "ObtenerConfiguracionInstitucional")
            {
                ConsultasOficina++;
                if (SinOficina)
                {
                    return Responder(Mensaje("ControlAcceso.ObtenerConfiguracionInstitucionalRespuesta", ("exito", true)));
                }

                return Responder(Mensaje("ControlAcceso.ObtenerConfiguracionInstitucionalRespuesta",
                    ("exito", true), ("configurada", true), ("oficina", Mensaje("ControlAcceso.OficinaDatosContrato",
                        ("oficina_id", OficinaId), ("codigo_seps", "PRUEBA"), ("direccion", "Dirección de prueba")))));
            }

            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var contrato = Mensaje(metodo == "ConsultarEstadoComando" ? "Comun.ConsultaEstadoComandoSolicitud" : $"ControlAcceso.{metodo}Solicitud");
            var solicitud = contrato.Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            if (metodo == "ListarCajasYTiposTransaccion")
            {
                ConsultasListar++;
                if (AntesDeListar is not null)
                {
                    await AntesDeListar(cancellationToken);
                }

                var salida = Mensaje("ControlAcceso.ListarCajasYTiposTransaccionRespuesta", ("exito", true));
                for (var i = 0; i < 9; i++)
                {
                    Campo<IList>(salida, "cajas").Add(Caja(Guid.CreateVersion7().ToString("D"), 1, i * 100));
                }
                if (_nueva is not null)
                {
                    Campo<IList>(salida, "cajas").Add(_nueva);
                }

                if (IncluirTipos)
                {
                    Assert.Empty(Campo<string>(solicitud, "oficina_id"));
                    Assert.False(Campo<bool>(solicitud, "solo_permitidos_norma"));
                    var tipos = Campo<IList>(salida, "tipos_transaccion");
                    tipos.Add(Tipo("DEPOSITO", 1, true, 12_005));
                    tipos.Add(Tipo("RETIRO", 2, true, 0));
                    for (var i = 3; i <= 8; i++)
                    {
                        tipos.Add(Tipo($"TIPO_{i}", 1, true, null));
                    }
                    tipos.Add(Tipo("MULTA", 1, false, null));
                }
                return Responder(salida);
            }

            if (metodo == "ConfigurarCajasYTiposTransaccion")
            {
                Altas.Add(solicitud);
                if (IncluirTipos)
                {
                    Assert.Empty(Campo<IList>(solicitud, "cajas"));
                    var entrada = Assert.Single(Campo<IList>(solicitud, "tipos_transaccion").Cast<IMessage>());
                    Assert.Equal("DEPOSITO", Campo<string>(entrada, "codigo"));
                    var id = Campo<string>(entrada, "tipo_id");
                    Assert.NotEqual(Guid.Empty, Guid.Parse(id));
                    Assert.Equal(1234L, Campo<long>(Campo<IMessage>(entrada, "monto_doble_firma"), "centavos"));
                    var tipo = Tipo("DEPOSITO", 1, true, 1234);
                    tipo.Descriptor.FindFieldByName("tipo_id").Accessor.SetValue(tipo, id);
                    var confirmacion = Mensaje("ControlAcceso.ConfigurarCajasYTiposTransaccionRespuesta", ("exito", true));
                    Campo<IList>(confirmacion, "tipos_transaccion").Add(tipo);
                    return Responder(confirmacion);
                }
                var cajaId = Campo<string>(Assert.Single(Campo<IList>(solicitud, "cajas").Cast<IMessage>()), "caja_id");
                _nueva = Caja(string.IsNullOrEmpty(cajaId) ? Guid.CreateVersion7().ToString("D") : cajaId, 2, 12_005);
                var salida = Mensaje("ControlAcceso.ConfigurarCajasYTiposTransaccionRespuesta", ("exito", true));
                Campo<IList>(salida, "cajas").Add(_nueva);
                return Responder(salida, PerderRespuesta ? "14" : "0");
            }

            Assert.Equal("ConsultarEstadoComando", metodo);
            Assert.Equal(Campo<IMessage>(Altas[0], "comando_id"), Campo<IMessage>(solicitud, "comando_id"));
            return Responder(Mensaje("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", Confirmar),
                ("operacion", "D13.ConfigurarCajasYTiposTransaccion"), ("registro_id", Campo<string>(_nueva!, "caja_id"))));
        }

        private IMessage Caja(string id, int tipo, long centavos)
        {
            var dato = Mensaje("ControlAcceso.CajaDatosContrato", ("caja_id", id), ("oficina_id", OficinaId),
                ("limite_efectivo", Mensaje("Comun.Dinero", ("centavos", centavos))));
            AsignarEnum(dato, "tipo", tipo);
            return dato;
        }

        private static IMessage Tipo(string codigo, int naturaleza, bool permitido, long? monto)
        {
            var dato = Mensaje("ControlAcceso.TipoTransaccionDatosContrato", ("tipo_id", Guid.CreateVersion7().ToString("D")), ("codigo", codigo),
                ("permitida_norma", permitido), ("afecta_efectivo", permitido), ("requiere_doble_firma", monto.HasValue),
                ("monto_doble_firma", Mensaje("Comun.Dinero", ("centavos", monto ?? 0))));
            AsignarEnum(dato, "modulo", 1);
            AsignarEnum(dato, "naturaleza", naturaleza);
            return dato;
        }

        private static void AsignarEnum(IMessage mensaje, string propiedad, int codigo)
        {
            var campo = mensaje.Descriptor.FindFieldByName(propiedad).Accessor;
            campo.SetValue(mensaje, Enum.ToObject(campo.GetValue(mensaje).GetType(), codigo));
        }
    }

    private static T Campo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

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

    private static HttpResponseMessage Responder(IMessage mensaje, string estado = "0")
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
