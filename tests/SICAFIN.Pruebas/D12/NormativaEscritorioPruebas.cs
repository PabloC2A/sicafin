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
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.D12;

[Trait("Historia", "SCRUM-38")]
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
                var boton = Assert.Single(ventana.GetVisualDescendants().OfType<Button>(), c => c.Name == "ConsultarAhorro");
                var filtro = Assert.Single(ventana.GetVisualDescendants().OfType<CheckBox>(), c => c.Name == "SoloActivos");
                var consultar = Assert.IsAssignableFrom<IAsyncRelayCommand>(boton.Command);

                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Contains("Ahorro a la vista", Textos(ventana));
                Assert.Contains("Activo", Textos(ventana));
                Assert.Contains("USD 15,00", Textos(ventana));
                Assert.Contains("USD 5,01", Textos(ventana));
                Assert.Contains("4,0123 % · 2026-11-28 a 2026-12-31", Textos(ventana));

                filtro.IsChecked = true;
                transporte.Salida = "vacio";
                await consultar.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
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
                Assert.Equal([false, true, true, true], transporte.Filtros);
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

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Segments[^1] == "IniciarSesion")
            {
                var acceso = Mensaje("D13.IniciarSesionRespuesta", ("exito", true),
                    ("usuario_id", Guid.CreateVersion7().ToString("D")), ("sesion_usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", "representante.prueba"), ("token_sesion", "sesion-sintetica"));
                Repetido(acceso, "roles").Add(rol);
                if (permiso)
                {
                    Repetido(acceso, "permisos").Add(Permiso);
                }

                return Grpc(acceso);
            }

            Assert.Equal("/sicafin.d12.v1.ServicioNormasYParametros/ConsultarProductosAhorro", request.RequestUri.AbsolutePath);
            Assert.Equal("sesion-sintetica", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var datos = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var solicitud = Mensaje("D12.ConsultarProductosAhorroSolicitud").Descriptor.Parser.ParseFrom(datos, 5, datos.Length - 5);
            var filtro = solicitud.Descriptor.FindFieldByName("solo_activos");
            Filtros.Add((bool)filtro.Accessor.GetValue(solicitud));

            var respuesta = Mensaje("D12.ListadoProductosAhorroRespuesta");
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
                return Grpc(Mensaje("D12.ListadoProductosAhorroRespuesta", ("error",
                    Mensaje("Comun.Error", ("codigo", "E-SEG-SESION-VENCIDA"), ("mensaje", "La sesión caducó.")))));
            }

            var componente = Mensaje("D12.ComponenteAhorroDatos", ("saldo_minimo_centavos", 501L));
            Repetido(componente, "tasas").Add(Mensaje("D12.TasaAhorroDatos",
                ("tasa_nominal_anual_millonesimas", 40_123L), ("vigente_desde", "2026-11-28"), ("vigente_hasta", "2026-12-31")));
            Repetido(respuesta, "productos").Add(Mensaje("D12.ProductoAhorroDatos", ("codigo", "AHO-VISTA"),
                ("nombre", "Ahorro a la vista"), ("estado", "ACTIVO"), ("monto_minimo_apertura_centavos", 1500L),
                ("componente", componente)));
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
