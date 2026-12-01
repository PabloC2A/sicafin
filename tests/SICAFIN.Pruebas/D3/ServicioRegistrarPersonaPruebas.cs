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
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D3;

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

    private sealed class Transporte(string rol, bool permiso) : HttpMessageHandler
    {
        private readonly IMessage _persona = Crear("D3.PersonaResumen",
            ("persona_id", Guid.CreateVersion7().ToString("D")), ("identificacion", "0901020305"),
            ("nombres", "Elena"), ("apellidos", "Socia"));

        private readonly List<IMessage> _contactos =
        [
            Crear("D3.ContactoPersonaResumen", ("contacto_id", "anterior"), ("tipo", "EMAIL"), ("valor", "anterior@ejemplo.ec")),
            Crear("D3.ContactoPersonaResumen", ("contacto_id", "intacto"), ("tipo", "CELULAR"), ("valor", "0990000000")),
        ];

        private string? _ultimoComando;
        public int Consultas { get; private set; }
        public int Escrituras { get; private set; }
        public bool PerderRespuesta { get; init; }
        public bool HabilitarConsultaDeEstado { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var metodo = request.RequestUri!.Segments[^1];
            if (metodo == "IniciarSesion")
            {
                var acceso = Crear("D13.IniciarSesionRespuesta", ("exito", true),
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
            var prefijo = metodo == "ConsultarEstadoComando" ? "Comun.ConsultaEstadoComando" : $"D3.{metodo}";
            var solicitud = Crear(prefijo + "Solicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            return metodo switch
            {
                "BuscarPersona" => Responder(Buscar(solicitud)),
                "ActualizarContactosPersona" => Responder(Guardar(solicitud), PerderRespuesta),
                "ConsultarEstadoComando" => Responder(ConsultarEstado(solicitud)),
                _ => throw new InvalidOperationException($"No se esperaba {metodo}."),
            };
        }

        private IMessage ConsultarEstado(IMessage solicitud)
        {
            Assert.Equal(_ultimoComando, Leer<string>(Leer<IMessage>(solicitud, "comando_id"), "valor"));
            return Crear("Comun.ConsultaEstadoComandoRespuesta", ("encontrado", HabilitarConsultaDeEstado),
                ("operacion", "D3.ActualizarContactosPersona"));
        }

        private IMessage Buscar(IMessage solicitud)
        {
            Consultas++;
            Assert.Equal("C", Leer<string>(solicitud, "tipo_identificacion"));
            var respuesta = Crear("D3.BuscarPersonaRespuesta", ("exito", true));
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
                ? Crear("D3.ContactoPersonaResumen", ("contacto_id", "nuevo"))
                : _contactos.Single(c => Leer<string>(c, "contacto_id") == id);
            Asignar(contacto, "tipo", Leer<string>(entrada, "tipo"));
            Asignar(contacto, "valor", Leer<string>(entrada, "valor"));
            Asignar(contacto, "principal", Leer<bool>(entrada, "principal"));
            if (id.Length == 0)
            {
                _contactos.Add(contacto);
            }

            var respuesta = Crear("D3.ActualizarContactosPersonaRespuesta", ("exito", true));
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
