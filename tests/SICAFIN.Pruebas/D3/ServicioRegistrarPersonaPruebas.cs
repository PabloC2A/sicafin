using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Google.Protobuf;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Pantallas;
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
            Assert.Equal("BuscarPersona", metodo);
            var solicitud = Crear("D3.BuscarPersonaSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            return Responder(Buscar(solicitud));
        }

        private IMessage Buscar(IMessage solicitud)
        {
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

    private static HttpResponseMessage Responder(IMessage mensaje)
    {
        var bytes = new byte[5 + mensaje.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), bytes.Length - 5);
        mensaje.ToByteArray().CopyTo(bytes, 5);
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(bytes),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", "0");
        return respuesta;
    }
}
