using System.Net.Http;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class CapacidadesFase2Pruebas
{
    private static readonly string RutaPantalla = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "SICAFIN.Escritorio", "Pantallas", "ControlAcceso", "PantallaCapacidadesInstitucionales.axaml");

    [Fact]
    public Task CatalogoCerrado_IdentidadVisibleSinEditores() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new CanalServicio(new System.Net.Http.SocketsHttpHandler());
            using var modelo = new PantallaCapacidadesInstitucionalesViewModel(canal)
            {
                CodigoSeleccionado = "CAP-CON",
                NombreSeleccionado = "Control institucional",
                CategoriaSeleccionada = "CONTROL_INTERNO",
            };
            var vista = new DialogoCapacidadInstitucional { DataContext = new FormularioCapacidadInstitucional(modelo) };
            var ventana = new Window { Content = vista, Width = 720, Height = 620 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Border resumen = Assert.IsType<Border>(vista.FindControl<Border>("ResumenIdentidadCapacidad"));
                IEnumerable<string?> textos = resumen.GetVisualDescendants().OfType<TextBlock>().Select(bloque => bloque.Text);
                Assert.Contains("CAP-CON", textos);
                Assert.Contains("Control institucional", textos);
                Assert.Contains("Control interno", textos);
                Assert.Empty(resumen.GetVisualDescendants().OfType<TextBox>());
                Assert.Equal(2, vista.GetVisualDescendants().OfType<ComboBox>().Count());
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public void EncabezadoSinAccionPrimariaYTablaConColumnaDeAcciones()
    {
        var documento = XDocument.Load(RutaPantalla);
        var encabezado = Assert.Single(documento.Descendants(), e => e.Name.LocalName == "EncabezadoPagina");
        Assert.Null(encabezado.Attribute("ComandoAccionPrimaria"));
        Assert.DoesNotContain("Configurar capacidad", (string?)encabezado.Attribute("TextoAccionPrimaria") ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains(documento.Descendants(), e => e.Name.LocalName == "TablaEstandar");
        Assert.DoesNotContain(documento.Descendants(), e => e.Name.LocalName == "TablaTexto");
        Assert.Contains(documento.Descendants(), e => (string?)e.Attribute("Text") == "ACCIONES");
        var boton = Assert.Single(documento.Descendants(), e => ((string?)e.Attribute("Classes"))?.Contains("boton-accion-fila", StringComparison.Ordinal) == true);
        Assert.Equal("Configurar capacidad", (string?)boton.Attribute("ToolTip.Tip"));
        Assert.Equal("Configurar capacidad", (string?)boton.Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public Task AutoCargaAlAbrirYPrecargaModalDesdeIconoDeFila() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteCapacidades();
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConPermisos(CatalogoPermisos.ConfigurarCapacidadesInstitucionales);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaCapacidadesInstitucionalesViewModel(canal));
            var cargado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            modelo.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(modelo.Ocupado) && !modelo.Ocupado && modelo.PaginadorCapacidades.Elementos.Count > 0)
                {
                    cargado.TrySetResult();
                }
            };

            modelo.NotificarApertura();
            await cargado.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(1, transporte.Solicitudes);
            Assert.Equal(8, modelo.PaginadorCapacidades.Elementos.Count);
            Assert.Equal(2, modelo.PaginadorCapacidades.TotalPaginas);

            var fila = modelo.PaginadorCapacidades.Elementos[0];
            Assert.True(modelo.ConfigurarCapacidadCommand.CanExecute(fila));
            modelo.ConfigurarCapacidadCommand.Execute(fila);

            var formulario = Assert.IsType<FormularioCapacidadInstitucional>(modelo.ModeloFormularioFlotante);
            Assert.Same(modelo, formulario.Pantalla);
            Assert.True(modelo.MostrarFormularioFlotante);
            Assert.Equal(fila.Codigo, modelo.CodigoSeleccionado);
            Assert.False(string.IsNullOrWhiteSpace(modelo.NombreSeleccionado));
            Assert.False(string.IsNullOrWhiteSpace(modelo.CategoriaSeleccionada));
            Assert.Equal(fila.Categoria, modelo.CategoriaVisible);
            Assert.Equal(fila.Estado, FormatosOperativos.HumanizarCodigo(modelo.EstadoSeleccionado));
        });

    private sealed class TransporteCapacidades : HttpMessageHandler
    {
        public int Solicitudes { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Solicitudes++;
            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ListarCapacidadesInstitucionalesRespuesta", ("exito", true));
            for (var i = 0; i < 10; i++)
            {
                ContratosGrpcPrueba.Agregar(
                    respuesta,
                    "capacidades",
                    ContratosGrpcPrueba.Crear(
                        "ControlAcceso.CapacidadInstitucionalContrato",
                        ("capacidad_institucion_id", Guid.CreateVersion7().ToString("D")),
                        ("codigo", $"CAP-{i:00}"),
                        ("nombre", $"Capacidad institucional {i}"),
                        ("categoria", i % 2 == 0 ? "CONTROL_INTERNO" : "OPERACION"),
                        ("estado", "ACTIVA"),
                        ("modalidad", "INTERNA"),
                        ("vigente_desde", "2026-01-01"),
                        ("vigente_hasta", "")));
            }

            return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
        }
    }
}
