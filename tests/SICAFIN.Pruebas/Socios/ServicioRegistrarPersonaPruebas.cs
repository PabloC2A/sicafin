using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Historia", "SCRUM-39")]
[Trait("Criterio", "SCRUM-39/CA-2")]
public sealed class ServicioRegistrarPersonaPruebas
{
    [Theory]
    [InlineData("SECRETARIO", true, true)]
    [InlineData("SECRETARIO", false, false)]
    [InlineData("AUDITOR", true, false)]
    public Task Contactos_AbreLaVistaSoloConRolYPermiso(string rol, bool permiso, bool visible) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte(rol, permiso));
            var modelo = composicion.ModeloPrincipal;
            var acceso = Assert.IsType<PantallaAdministracionViewModel>(modelo.PantallaActiva);
            acceso.NombreUsuario = "secretario.prueba";
            acceso.Contrasenia = "ClaveSintetica";
            await acceso.IniciarSesionCommand.ExecuteAsync(null);
            Assert.True(modelo.EstaAutenticado, acceso.MensajeError);
            var pantalla = modelo.Pantallas.SingleOrDefault(p => p.GetType().Name == "PantallaSociosViewModel");
            Assert.Equal(visible, pantalla is not null);
            if (pantalla is null)
            {
                return;
            }

            modelo.AbrirPantallaCommand.Execute(pantalla);
            var ventana = composicion.CrearVentanaPrincipal();
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(ventana.GetVisualDescendants(), v => v.GetType().Name == "PantallaSocios");
                var valor = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(),
                    c => c.PlaceholderText == "Número o correo electrónico");
                Assert.Equal(200, valor.MaxLength);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task Socios_BuscaUnaPersonaOMuestraQueNoExiste() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("SECRETARIO", true));
            var pantalla = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            composicion.Canal.EstablecerSesion("sesion-sintetica");
            pantalla.TipoIdentificacion = pantalla.TiposIdentificacion.Single(t => t.Codigo == "C");
            pantalla.Identificacion = "0901020305";
            await pantalla.BuscarCommand.ExecuteAsync(null);
            Assert.Equal("Elena Socia", pantalla.NombrePersona);
            VerContacto(pantalla, "intacto", "0990000000");
            pantalla.Identificacion = "0901020313";
            Assert.False(pantalla.HayPersona);
            await pantalla.BuscarCommand.ExecuteAsync(null);
            Assert.False(pantalla.HayPersona);
            Assert.Equal("No encontramos una persona con esa identificación.", pantalla.Mensaje);
        });

    [Fact]
    public Task Contactos_MuestraModalCentradoConLapizSinBorde() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var composicion = new Composicion(new Transporte("SECRETARIO", true));
            var modelo = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            composicion.Canal.EstablecerSesion("sesion-sintetica");
            modelo.TipoIdentificacion = modelo.TiposIdentificacion.Single(t => t.Codigo == "C");
            modelo.Identificacion = "0901020305";
            await modelo.BuscarCommand.ExecuteAsync(null);
            modelo.ContactoSeleccionado = modelo.Persona!.Contactos[0];
            var vista = new PantallaSocios { DataContext = modelo };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var editar = Assert.IsType<Button>(vista.FindControl<Button>("EditarContacto"));
                Assert.Equal(new Avalonia.Thickness(0), editar.BorderThickness);
                Assert.Equal("Editar contacto seleccionado", Avalonia.Automation.AutomationProperties.GetName(editar));
                editar.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var modal = Assert.IsType<SICAFIN.Escritorio.Controles.Dialogos.CapaDialogo>(
                    vista.FindControl<Control>("ModalContacto"));
                Assert.False(modal.Lateral);
                Assert.True(modal.IsEffectivelyVisible);
                var formulario = Assert.IsType<SICAFIN.Escritorio.Controles.Dialogos.DialogoFormulario>(
                    vista.FindControl<Control>("FormularioContacto"));
                Assert.Same(modelo.GuardarContactoCommand, formulario.ComandoAceptar);
                formulario.ComandoCancelar!.Execute(null);
                Assert.False(modal.IsVisible);
                Assert.Equal(2, Contactos(modelo).Length);
            });
        });

    [Fact]
    public Task Contactos_BuscaCorrigeYAgregaSinPerderLosDemas() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true);
            using var composicion = new Composicion(transporte);
            var pantalla = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            composicion.Canal.EstablecerSesion("sesion-sintetica");
            pantalla.TipoIdentificacion = pantalla.TiposIdentificacion.Single(t => t.Codigo == "C");
            pantalla.Identificacion = "0901020305";
            await pantalla.BuscarCommand.ExecuteAsync(null);
            Assert.Equal("Elena Socia", pantalla.NombrePersona);
            Assert.Equal(2, Contactos(pantalla).Length);
            typeof(PantallaSociosViewModel).GetProperty("ContactoSeleccionado")!.SetValue(pantalla, Contactos(pantalla)[0]);
            pantalla.Valor = "nuevo@ejemplo.ec";
            pantalla.Principal = true;
            await pantalla.GuardarContactoCommand.ExecuteAsync(null);
            Assert.Equal("Contacto guardado.", pantalla.Mensaje);
            VerContacto(pantalla, "anterior", "nuevo@ejemplo.ec");
            var corregido = Assert.Single(Contactos(pantalla), c => Leer<string>(c, "contacto_id") == "anterior");
            Assert.True(Leer<bool>(corregido, "principal"));
            VerContacto(pantalla, "intacto", "0990000000");
            pantalla.NuevoContactoCommand.Execute(null);
            pantalla.TipoContacto = pantalla.TiposContacto.Single(t => t.Codigo == "FIJO");
            pantalla.Valor = "022000001";
            await pantalla.GuardarContactoCommand.ExecuteAsync(null);
            Assert.Equal(3, Contactos(pantalla).Length);
            VerContacto(pantalla, "nuevo", "022000001");
            Assert.Equal(3, transporte.Consultas);
            pantalla.Identificacion = "0901020313";
            await pantalla.BuscarCommand.ExecuteAsync(null);
            Assert.False(pantalla.HayPersona);
            Assert.Equal("No encontramos una persona con esa identificación.", pantalla.Mensaje);
        });

    [Fact]
    [Trait("Criterio", "SCRUM-39/CA-5")]
    public Task Contactos_RespuestaPerdida_VerificaSinDuplicarLaEscritura() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true) { PerderRespuesta = true };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            var pantalla = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            composicion.Canal.EstablecerSesion("sesion-sintetica");
            var usuario = Guid.CreateVersion7();
            pantalla.CambiarUsuario(usuario);
            pantalla.TipoIdentificacion = pantalla.TiposIdentificacion.Single(t => t.Codigo == "C");
            pantalla.Identificacion = "0901020305";
            await pantalla.BuscarCommand.ExecuteAsync(null);
            pantalla.TipoContacto = pantalla.TiposContacto.Single(t => t.Codigo == "FIJO");
            pantalla.Valor = "022000001";

            await pantalla.GuardarContactoCommand.ExecuteAsync(null);
            Assert.NotNull(composicion.Canal.ComandoPendienteId);
            Assert.False(pantalla.PuedeEditar);
            await pantalla.GuardarContactoCommand.ExecuteAsync(null);
            Assert.Equal(1, transporte.Escrituras);

            transporte.HabilitarConsultaDeEstado = true;
            pantalla.CambiarUsuario(null);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            await pantalla.VerificarCommand.ExecuteAsync(null);
            Assert.NotNull(composicion.Canal.ComandoPendienteId);
            Assert.False(pantalla.HayPersona);
            pantalla.CambiarUsuario(usuario);
            await pantalla.VerificarCommand.ExecuteAsync(null);
            Assert.Null(composicion.Canal.ComandoPendienteId);
            Assert.Equal(1, transporte.Escrituras);
            Assert.Equal("Contacto guardado.", pantalla.Mensaje);
            VerContacto(pantalla, "nuevo", "022000001");
        });

    [Theory]
    [InlineData("alta")]
    [InlineData("juridica")]
    [InlineData("duplicado")]
    [InlineData("documento")]
    [InlineData("verificacion")]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    [Trait("Criterio", "SCRUM-39/CA-3")]
    [Trait("Criterio", "SCRUM-39/CA-4")]
    [Trait("Criterio", "SCRUM-39/CA-5")]
    public Task Personas_RegistroEnviaLosDatosYReutilizaLaFicha(string escenario) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new Transporte("SECRETARIO", true) { EscenarioAlta = escenario };
            using var composicion = new Composicion(transporte, new OpcionesCanalServicio { MaximoIntentosEscritura = 1 });
            var pantalla = Assert.Single(composicion.Catalogo.Pantallas.OfType<PantallaSociosViewModel>());
            composicion.Canal.EstablecerSesion("sesion-sintetica");
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            var vista = new PantallaSocios { DataContext = pantalla };
            var ventana = new Window { Content = vista, Width = 1280, Height = 800 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var abrir = Assert.IsType<Button>(vista.FindControl<Button>("BotonNuevaPersona"));
                abrir.Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                var editor = Assert.Single(ventana.GetVisualDescendants().OfType<UserControl>(), c => c.GetType().Name == "EditorPersona");
                Assert.True(editor.IsEffectivelyVisible);
                Assert.DoesNotContain(editor.GetVisualAncestors(), ancestro =>
                    ancestro is SICAFIN.Escritorio.Controles.Dialogos.CapaDialogo or TabItem);
                var cabecera = Assert.IsType<SICAFIN.Escritorio.Controles.Diseno.EncabezadoPagina>(
                    vista.FindControl<Control>("CabeceraSocios"));
                Assert.True(cabecera.IsEffectivelyVisible);
                Assert.Equal("Registrar persona", cabecera.Titulo);
                void Texto(string campo, string valor) => Assert.IsType<TextBox>(editor.FindControl<TextBox>(campo)).Text = valor;
                void Opcion(string campo, int indice) => Assert.IsType<ComboBox>(editor.FindControl<ComboBox>(campo)).SelectedIndex = indice;
                void Fecha(string campo, DateTime valor) => Assert.IsType<CampoFecha>(editor.FindControl<CampoFecha>(campo)).SelectedDate = valor;

                var juridica = escenario == "juridica";
                Opcion("TipoPersonaAlta", juridica ? 1 : 0);
                Opcion("DocumentoAlta", juridica ? 1 : 0);
                var identificacion = juridica ? "0102030405001" : "0901020305";
                Texto("IdentificacionAlta", identificacion);
                Texto("NombresAlta", "Elena");
                if (juridica)
                {
                    Texto("RazonSocialAlta", "Entidad de prueba");
                    Opcion("PepAlta", 2);
                }
                else
                {
                    Texto("ApellidosAlta", "Socia");
                }
                Fecha("NacimientoAlta", new DateTime(1990, 6, 10));
                Texto("GeneroAlta", "F");
                Opcion("EstadoCivilAlta", juridica ? 5 : 0);
                Texto("NacionalidadAlta", "ECU");
                Texto("PaisNacimientoAlta", "ECU");
                Texto("InstruccionAlta", "SUPERIOR");
                Texto("ActividadSujetoAlta", "EMPLEADO");
                Texto("ActividadEconomicaAlta", "SERVICIOS");
                Texto("IngresoAlta", "215,50");
                Texto("ParroquiaAlta", "010101");
                Opcion("TipoDireccionAlta", 0);
                Texto("DireccionAlta", "Calle de prueba");
                Fecha("VigenciaDireccionAlta", new DateTime(2026, 11, 25));
                Opcion("TipoContactoAlta", 3);
                Texto("ContactoAlta", "elena@ejemplo.ec");
                var guardar = Assert.IsType<Button>(editor.FindControl<Button>("BotonGuardarPersona"));
                var comando = Assert.IsAssignableFrom<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>(guardar.Command);
                await comando.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                var alta = Assert.Single(transporte.Altas);
                Assert.Equal(juridica ? "J" : "N", Leer<string>(alta, "tipo_persona"));
                Assert.Equal(juridica ? "R" : "C", Leer<string>(alta, "tipo_identificacion"));
                Assert.Equal(identificacion, Leer<string>(alta, "identificacion"));
                Assert.Equal(juridica ? "Entidad de prueba" : string.Empty, Leer<string>(alta, "razon_social"));
                Assert.Equal(juridica ? string.Empty : "Socia", Leer<string>(alta, "apellidos"));
                Assert.Equal("1990-06-10", Leer<string>(alta, "fecha_nacimiento"));
                Assert.Equal(21_550, Leer<long>(alta, "ingreso_mensual_centavos"));
                Assert.Null(alta.Descriptor.FindFieldByName("consentimiento_inicial").Accessor.GetValue(alta));
                Assert.Equal(juridica, alta.Descriptor.FindFieldByName("es_pep").Accessor.HasValue(alta));
                Assert.False(Leer<bool>(alta, "es_pep"));
                Assert.Equal(7, Guid.Parse(Leer<string>(Leer<IMessage>(alta, "comando_id"), "valor")).Version);
                var direccion = Assert.Single(Leer<IList>(alta, "direcciones").Cast<IMessage>());
                Assert.Equal("010101", Leer<string>(direccion, "parroquia_id"));
                Assert.Equal("2026-11-25", Leer<string>(direccion, "vigente_desde"));
                Assert.Equal("elena@ejemplo.ec", Leer<string>(Assert.Single(Leer<IList>(alta, "contactos").Cast<IMessage>()), "valor"));

                if (escenario == "documento")
                {
                    Assert.True(editor.IsEffectivelyVisible);
                    Assert.False(pantalla.HayPersona);
                    Assert.Equal("Cédula inválida — verifique el número", pantalla.Mensaje);
                    return;
                }

                if (escenario == "verificacion")
                {
                    Assert.NotNull(composicion.Canal.ComandoPendienteId);
                    Assert.True(editor.IsEffectivelyVisible);
                    Assert.False(guardar.IsEffectivelyEnabled);
                    transporte.HabilitarConsultaDeEstado = true;
                    await pantalla.VerificarCommand.ExecuteAsync(null);
                    Assert.Null(composicion.Canal.ComandoPendienteId);
                    Assert.Single(transporte.Altas);
                }

                Assert.Equal(juridica ? "Entidad de prueba" : "Elena Socia", pantalla.NombrePersona);
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(editor, ventana.GetVisualDescendants().Where(c => c.IsEffectivelyVisible));
                if (escenario == "duplicado")
                {
                    Assert.Equal("Cédula ya registrada — verificar con el socio existente", pantalla.Mensaje);
                    Assert.Equal(1, transporte.Consultas);
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        private readonly IMessage _persona = Crear("Socios.PersonaResumen",
            ("persona_id", Guid.CreateVersion7().ToString("D")), ("identificacion", "0901020305"),
            ("nombres", "Elena"), ("apellidos", "Socia"));

        private readonly List<IMessage> _contactos =
        [
            Crear("Socios.ContactoPersonaResumen", ("contacto_id", "anterior"), ("tipo", "EMAIL"), ("valor", "anterior@ejemplo.ec")),
            Crear("Socios.ContactoPersonaResumen", ("contacto_id", "intacto"), ("tipo", "CELULAR"), ("valor", "0990000000")),
        ];

        private string? _ultimoComando;
        public int Consultas { get; private set; }
        public int Escrituras { get; private set; }
        public bool PerderRespuesta { get; init; }
        public bool HabilitarConsultaDeEstado { get; set; }
        public string? EscenarioAlta { get; init; }
        public List<IMessage> Altas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var acceso = Crear("ControlAcceso.IniciarSesionRespuesta", ("exito", true),
                    ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")), ("usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", "secretario.prueba"), ("token_sesion", "sesion-sintetica"));
                Leer<IList>(acceso, "roles").Add(rol);
                if (permiso)
                {
                    Leer<IList>(acceso, "permisos").Add("d3.registrar_persona");
                }

                return Responder(acceso);
            }

            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var prefijo = metodo == "ConsultarEstadoComando" ? "Comun.ConsultaEstadoComando" : $"Socios.{metodo}";
            var solicitud = Crear(prefijo + "Solicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            return metodo switch
            {
                "BuscarPersona" => Responder(Buscar(solicitud)),
                "ActualizarContactosPersona" => Responder(Guardar(solicitud), PerderRespuesta),
                "RegistrarPersona" => Responder(Registrar(solicitud), EscenarioAlta == "verificacion"),
                "ConsultarEstadoComando" => Responder(ConsultarEstado(solicitud)),
                _ => throw new InvalidOperationException($"No se esperaba {metodo}."),
            };
        }

        private IMessage ConsultarEstado(IMessage solicitud)
        {
            Assert.Equal(_ultimoComando, Leer<string>(Leer<IMessage>(solicitud, "comando_id"), "valor"));
            return Crear("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", HabilitarConsultaDeEstado),
                ("operacion", Altas.Count > 0 ? "D3.RegistrarPersona" : "D3.ActualizarContactosPersona"),
                ("registro_id", Leer<string>(_persona, "persona_id")));
        }

        private IMessage Registrar(IMessage solicitud)
        {
            Altas.Add(solicitud);
            _ultimoComando = Leer<string>(Leer<IMessage>(solicitud, "comando_id"), "valor");
            return EscenarioAlta switch
            {
                "duplicado" => Crear("Socios.RegistrarPersonaRespuesta", ("error", Crear("Comun.Error",
                    ("codigo", "E-PER-IDENTIFICACION-DUPLICADA"), ("mensaje", "Cédula ya registrada — verificar con el socio existente")))),
                "documento" => Crear("Socios.RegistrarPersonaRespuesta", ("error", Crear("Comun.Error",
                    ("codigo", "E-PER-IDENTIFICACION-INVALIDA"), ("mensaje", "Cédula inválida — verifique el número")))),
                "juridica" => Crear("Socios.RegistrarPersonaRespuesta", ("exito", true), ("persona", Crear(
                    "Socios.PersonaResumen", ("persona_id", Leer<string>(_persona, "persona_id")),
                    ("razon_social", Leer<string>(solicitud, "razon_social"))))),
                _ => Crear("Socios.RegistrarPersonaRespuesta", ("exito", true), ("persona", _persona)),
            };
        }

        private IMessage Buscar(IMessage solicitud)
        {
            Consultas++;
            Assert.Equal("C", Leer<string>(solicitud, "tipo_identificacion"));
            var respuesta = Crear("Socios.BuscarPersonaRespuesta", ("exito", true));
            if (Leer<string>(solicitud, "identificacion") == Leer<string>(_persona, "identificacion"))
            {
                var contactos = Leer<IList>(_persona, "contactos");
                contactos.Clear();
                _contactos.ForEach(c => contactos.Add(c));
                Asignar(respuesta, "encontrada", true);
                Asignar(respuesta, "persona", _persona);
            }

            return respuesta;
        }

        private IMessage Guardar(IMessage solicitud)
        {
            Escrituras++;
            _ultimoComando = Leer<string>(Leer<IMessage>(solicitud, "comando_id"), "valor");
            Assert.Equal(Leer<string>(_persona, "persona_id"), Leer<string>(solicitud, "persona_id"));
            Assert.True(Guid.TryParseExact(_ultimoComando, "D", out _));
            var entrada = Assert.Single(Leer<IList>(solicitud, "contactos").Cast<IMessage>());
            var id = Leer<string>(entrada, "contacto_id");
            var contacto = id.Length == 0
                ? Crear("Socios.ContactoPersonaResumen", ("contacto_id", "nuevo"))
                : _contactos.Single(c => Leer<string>(c, "contacto_id") == id);
            Asignar(contacto, "tipo", Leer<string>(entrada, "tipo"));
            Asignar(contacto, "valor", Leer<string>(entrada, "valor"));
            Asignar(contacto, "principal", Leer<bool>(entrada, "principal"));
            if (id.Length == 0)
            {
                _contactos.Add(contacto);
            }

            var respuesta = Crear("Socios.ActualizarContactosPersonaRespuesta", ("exito", true));
            Leer<IList>(respuesta, "contactos").Add(contacto);
            return respuesta;
        }
    }

    // El proyecto de pruebas no puede referenciar SICAFIN.Contratos directamente.
    private static IMessage Crear(string tipo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var mensaje = (IMessage)Activator.CreateInstance(contratos.GetType($"SICAFIN.Contratos.{tipo}", throwOnError: true)!)!;
        foreach (var (campo, valor) in valores)
        {
            Asignar(mensaje, campo, valor);
        }

        return mensaje;
    }

    private static T Leer<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static void Asignar(IMessage mensaje, string campo, object valor) =>
        mensaje.Descriptor.FindFieldByName(campo).Accessor.SetValue(mensaje, valor);

    private static IMessage[] Contactos(PantallaSociosViewModel pantalla) =>
        Leer<IList>((IMessage)typeof(PantallaSociosViewModel).GetProperty("Persona")!.GetValue(pantalla)!, "contactos")
            .Cast<IMessage>().ToArray();

    private static void VerContacto(PantallaSociosViewModel pantalla, string id, string valor) =>
        Assert.Equal(valor, Leer<string>(Assert.Single(Contactos(pantalla), c => Leer<string>(c, "contacto_id") == id), "valor"));

    private static HttpResponseMessage Responder(IMessage mensaje, bool perdida = false)
    {
        var bytes = new byte[5 + mensaje.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), bytes.Length - 5);
        mensaje.ToByteArray().CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(perdida ? [] : bytes),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        if (perdida)
        {
            respuesta.Headers.Add("grpc-status", "14");
        }
        else
        {
            respuesta.TrailingHeaders.Add("grpc-status", "0");
        }

        return respuesta;
    }
}
