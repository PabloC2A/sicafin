using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D13;

[Trait("Historia", "SCRUM-36")]
[Trait("Criterio", "SCRUM-36/CA-1")]
public sealed class CatalogosExternosEscritorioPruebas
{
    private const string Permiso = "d13.mantener_catalogos_externos";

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
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Destinos de crédito", Textos(ventana));
                Assert.Contains("Superintendencia de Economía Popular y Solidaria", Textos(ventana));
                Assert.Contains("2026.11", Textos(ventana));
                Assert.Contains("2026-11-28", Textos(ventana));
                Assert.Single(ventana.GetVisualDescendants().OfType<TablaEstandar>());

                filtro.Text = " BCE ";
                transporte.Salida = "vacio";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No encontramos catálogos para el ente indicado.", Textos(ventana));
                Assert.DoesNotContain("Destinos de crédito", Textos(ventana));

                transporte.Salida = "red";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("No se pudo consultar. Compruebe la conexión e intente nuevamente.", Textos(ventana));
                Assert.DoesNotContain("No encontramos catálogos para el ente indicado.", Textos(ventana));

                transporte.Salida = "sesion";
                await consultar.ExecuteAsync(null);
                Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
                Assert.False(modelo.EstaAutenticado);
                Assert.Equal(["", "BCE", "BCE", "BCE"], transporte.Filtros);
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
                var enviar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Assert.Single(
                    ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "EnviarCarga").Command);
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
                    Assert.Contains("La traducción no pudo verificarse.", Textos(ventana));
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
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(Assert.Single(
                    ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "ConsultarTraduccion").Command);
                controles["ListaInterna"].Text = " DESTINOS ";
                controles["ValorInterno"].Text = "P";
                pantalla.FechaHecho = "2026-02-30";
                Assert.Equal(200, controles["CodigoEnte"].MaxLength);
                controles["CodigoEnte"].Text = " SEPS ";
                controles["NumeroCatalogo"].Text = "018";

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(transporte.FechasTraduccion);
                Assert.Contains("Ingrese la fecha del hecho en formato AAAA-MM-DD.", Textos(ventana));

                FijarFecha(ventana, "FechaHecho", new DateTime(2026, 11, 29));
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("001", Textos(ventana));
                Assert.Contains("Crédito productivo", Textos(ventana));

                FijarFecha(ventana, "FechaHecho", new DateTime(2026, 11, 27));
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain("001", Textos(ventana));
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

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        public string? Salida { get; set; }
        public List<string> Filtros { get; } = [];
        public List<string> FechasTraduccion { get; } = [];

        public string? EscenarioCarga { get; init; }
        public bool ConfirmarRecibo { get; set; }
        public int Escrituras { get; private set; }
        private string? _comandoCarga;


        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Segments[^1] == "IniciarSesion")
            {
                var acceso = Mensaje("D13.IniciarSesionRespuesta", ("exito", true),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", "admin.prueba"), ("token_sesion", "sesion-sintetica"));
                ((IList)Campo(acceso, "roles")).Add(rol);
                if (permiso)
                {
                    ((IList)Campo(acceso, "permisos")).Add(Permiso);
                }

                return Grpc(acceso);
            }

            var metodo = request.RequestUri!.Segments[^1];
            if (metodo is "CargarCatalogoExterno" or "ConsultarEstadoComando")
            {
                return await ProbarCargaAsync(request, metodo, cancellationToken);
            }


            if (metodo == "TraducirCodigoExterno")
            {
                return await ProbarTraduccionAsync(request, cancellationToken);
            }

            Assert.Equal("/sicafin.d13.v1.ServicioSeguridadYAdministracion/ListarCatalogosExternos", request.RequestUri.AbsolutePath);
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var solicitud = Mensaje("D13.ListarCatalogosExternosSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            Filtros.Add((string)Campo(solicitud, "ente_codigo"));
            Assert.False((bool)Campo(solicitud, "incluir_valores"));

            var respuesta = Mensaje("D13.ListarCatalogosExternosRespuesta", ("exito", true));
            if (Salida == "red")
            {
                return Grpc(respuesta, "14");
            }

            if (Salida == "sesion")
            {
                return Grpc(Mensaje("D13.ListarCatalogosExternosRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-SEG-SESION-VENCIDA"), ("mensaje", "La sesión caducó.")))));
            }

            if (Salida != "vacio")
            {
                ((IList)Campo(respuesta, "catalogos")).Add(Mensaje("D13.CatalogoExternoDatosContrato",
                    ("ente_codigo", "SEPS"), ("ente_nombre", "Superintendencia de Economía Popular y Solidaria"),
                    ("numero", "018"), ("nombre", "Destinos de crédito"), ("version_fuente", "2026.11"),
                    ("vigente_desde", "2026-11-28")));
            }

            return Grpc(respuesta);
        }

        private async Task<HttpResponseMessage> ProbarCargaAsync(HttpRequestMessage request, string metodo, CancellationToken ct)
        {
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var tipo = metodo == "CargarCatalogoExterno" ? "D13.CargarCatalogoExternoSolicitud" : "Comun.ConsultaEstadoComandoSolicitud";
            var solicitud = Mensaje(tipo).Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            var id = (string)Campo((IMessage)Campo(solicitud, "comando_id"), "valor");
            Assert.True(Guid.TryParseExact(id, "D", out var comando) && comando.Version == 7);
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
                "perdida" => Grpc(Mensaje("D13.CargarCatalogoExternoRespuesta"), "14"),
                "rechazo" => Grpc(Mensaje("D13.CargarCatalogoExternoRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-CMP-HOM-NO-ENCONTRADA"), ("mensaje", "La traducción no pudo verificarse."))))),
                _ => Grpc(Mensaje("D13.CargarCatalogoExternoRespuesta", ("exito", true), ("codigo_verificado", "001"))),
            };
        }

        private async Task<HttpResponseMessage> ProbarTraduccionAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/sicafin.d13.v1.ServicioSeguridadYAdministracion/TraducirCodigoExterno", request.RequestUri!.AbsolutePath);
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
            var solicitud = Mensaje("D13.TraducirCodigoExternoSolicitud").Descriptor.Parser.ParseFrom(bytes, 5, bytes.Length - 5);
            Assert.Equal("DESTINOS", Campo(solicitud, "lista_interna"));
            Assert.Equal("P", Campo(solicitud, "valor_interno"));
            Assert.Equal("SEPS", Campo(solicitud, "ente_codigo"));
            Assert.Equal("018", Campo(solicitud, "catalogo_numero"));
            var fecha = (string)Campo(solicitud, "fecha_hecho");
            FechasTraduccion.Add(fecha);
            const string tipo = "D13.TraducirCodigoExternoRespuesta";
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
