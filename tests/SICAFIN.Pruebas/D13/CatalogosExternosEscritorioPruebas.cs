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
using SICAFIN.Escritorio.Pantallas;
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
            Assert.DoesNotContain(composicion.ModeloPrincipal.Pantallas, p => p.Titulo == "Catálogos externos");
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
                var boton = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "ConsultarCatalogos");
                var filtro = Assert.Single(ventana.GetVisualDescendants().OfType<TextBox>(), c => c.Name == "CodigoEnte");
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Destinos de crédito", Textos(ventana));
                Assert.Contains("Superintendencia de Economía Popular y Solidaria", Textos(ventana));
                Assert.Contains("2026.11", Textos(ventana));
                Assert.Contains("2026-11-28", Textos(ventana));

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
