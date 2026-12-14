using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

                var botonEncabezado = vista.FindControl<Button>("BotonConsultarEncabezado");
                Assert.NotNull(botonEncabezado);
                Assert.False(botonEncabezado.IsVisible);

                var estadoVacio = Assert.Single(vista.GetLogicalDescendants().OfType<EstadoVacio>());
                Assert.True(estadoVacio.IsVisible);

                modelo.Consultado = true;
                Dispatcher.UIThread.RunJobs();
                Assert.False(estadoVacio.IsVisible);
                Assert.True(botonEncabezado.IsVisible);

                Assert.Equal(2, vista.GetLogicalDescendants().OfType<InsigniaEstado>().Count());
                Assert.NotNull(vista.FindControl<TextBox>("RucCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoEntidadCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoJuridicoCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("EstadoRegularizacionCaja"));
                Assert.NotNull(vista.FindControl<ComboBox>("ReglaSocioGaranteCaja"));
                Assert.NotNull(vista.FindControl<TextBox>("DireccionOficina"));
                Assert.NotNull(vista.FindControl<ComboBox>("TipoVinculoCaja"));
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(vista,
                    "RUC", "Denominación", "Tipo de entidad", "Estado de regularización",
                    "Código de parroquia", "Dirección", "Tipo de vínculo", "Documento legal del vínculo");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Fecha de la resolución");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<CampoFecha>(vista, "Inicio de vigencia");
                var reglas = Assert.IsType<GrillaCamposAdaptativa>(vista.FindControl<GrillaCamposAdaptativa>("ReglasConfiguracionCaja"));
                Assert.Equal(3, reglas.Children.OfType<CheckBox>().Count());

                Button Accion(System.Windows.Input.ICommand comando) => Assert.Single(
                    vista.GetVisualDescendants().OfType<Button>(), boton => ReferenceEquals(boton.Command, comando));

                var guardar = Accion(modelo.ConfigurarCommand);
                Assert.True(guardar.IsEffectivelyVisible);
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, guardar.HorizontalAlignment);
                modelo.Configurada = true;
                Dispatcher.UIThread.RunJobs();
                Assert.False(guardar.IsEffectivelyVisible);
                Assert.All(new[] { Accion(modelo.ActualizarOficinaCommand), Accion(modelo.CambiarVinculoCommand) },
                    boton =>
                    {
                        Assert.True(boton.IsEffectivelyVisible);
                        Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                    });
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
