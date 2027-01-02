using System.Net;
using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Reportes;

[Trait("Categoria", "Escritorio")]
public sealed class EstadosFinancierosUxPruebas
{
    [Theory]
    [InlineData("EMITIDO", "informativo")]
    [InlineData("GENERADO", "informativo")]
    [InlineData("VALIDADO", "informativo")]
    [InlineData("ENVIADO", "informativo")]
    [InlineData("FIRMADO", "exito")]
    [InlineData("ACEPTADO", "exito")]
    [InlineData("REEMPLAZADO", "inactivo")]
    [InlineData("RECHAZADO", "inactivo")]
    public void EstadoEmitidoExponeTipoSemanticoDeInsignia(string estado, string esperado)
    {
        var fila = new FilaEstadoFinancieroTabla("id", "SITUACION_FINANCIERA", "2026-12-31", 1, estado, 1);

        Assert.Equal(esperado, fila.TipoEstadoSemantico);
    }

    [Fact]
    public void AbrirEmisionActualizaElPeriodoVinculadoALaSesion()
    {
        var sesion = new ConstructorSesionEscritorio()
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.EmitirEstadosFinancieros);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaEstadosFinancierosViewModel(canal));
        modelo.PeriodoEmisionId = Guid.CreateVersion7().ToString("D");
        var periodo = Guid.CreateVersion7().ToString("D");
        canal.Operativo.UltimoPeriodoContableId = periodo;

        modelo.AbrirFormularioEmisionCommand.Execute(null);

        Assert.IsType<FormularioEmitirEstadoFinanciero>(modelo.ModeloFormularioFlotante);
        Assert.Equal(periodo, modelo.PeriodoEmisionId);
        Assert.Contains("período contable vinculado", modelo.ResumenPeriodoEmision, StringComparison.Ordinal);
        Assert.DoesNotContain(periodo, modelo.ResumenPeriodoEmision, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task TablaPobladaConservaDatosYAcciones(int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new TransporteSinRed();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-estados-ux");
            using var modelo = new PantallaEstadosFinancierosViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var id = Guid.CreateVersion7().ToString("D");
            modelo.RegistrarEstadoEnSesion(new EstadoFinancieroEmitidoDatos
            {
                ReporteEmitidoId = id,
                PeriodoContableId = Guid.CreateVersion7().ToString("D"),
                TipoEstado = "SITUACION_FINANCIERA",
                Estado = "VALIDADO",
                FechaCorte = "2026-12-31",
                Version = 1,
                CantidadLineas = 12,
            });
            var vista = new PantallaEstadosFinancieros { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var fila = Assert.Single(modelo.PaginadorEstados.Elementos);
                Assert.Equal("Situación financiera", fila.TipoVisible);
                Assert.Equal("Validado", fila.EstadoVisible);
                Assert.DoesNotContain(id, fila.ReferenciaVisible, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(1, modelo.TotalEstados);
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    b => b.IsEffectivelyVisible && Equals(b.CommandParameter, fila));
                modelo.AbrirFormularioFirmaCommand.Execute(fila);
                Assert.True(modelo.MostrarFormularioFlotante);
                var formulario = Assert.IsType<FormularioFirmarEstadoFinanciero>(modelo.ModeloFormularioFlotante);
                Assert.Same(fila, formulario.Estado);
                Assert.Equal(id, modelo.ReporteFirmarId);
                modelo.AbrirFormularioReemplazoCommand.Execute(fila);
                Assert.IsType<FormularioReemplazarEstadoFinanciero>(modelo.ModeloFormularioFlotante);
                Assert.Same(fila, Assert.IsType<FormularioReemplazarEstadoFinanciero>(modelo.ModeloFormularioFlotante).Estado);
                Assert.Equal(0, transporte.Llamadas);
            }
            finally { ventana.Close(); }
            return Task.CompletedTask;
        });

    [Theory]
    [InlineData("reporte")]
    [InlineData("representante")]
    [InlineData("contador")]
    [InlineData("anterior")]
    [InlineData("archivo")]
    [InlineData("desmontaje")]
    public Task ContextoObsoletoNoEnviaEscritura(string campo) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteSinRed();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-estados-ux");
            using var modelo = new PantallaEstadosFinancierosViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var estadoId = Guid.CreateVersion7().ToString("D");
            modelo.RegistrarEstadoEnSesion(new EstadoFinancieroEmitidoDatos
            {
                ReporteEmitidoId = estadoId,
                PeriodoContableId = Guid.CreateVersion7().ToString("D"),
                TipoEstado = "SITUACION_FINANCIERA",
                Estado = "VALIDADO",
                FechaCorte = "2026-12-31",
                Version = 1,
            });
            var fila = Assert.Single(modelo.PaginadorEstados.Elementos);
            var reemplazo = campo is "anterior" or "archivo";
            if (reemplazo)
            {
                modelo.AbrirFormularioReemplazoCommand.Execute(fila);
                modelo.ReemplazarEstadoFinancieroCommand.Execute(null);
            }
            else
            {
                modelo.AbrirFormularioFirmaCommand.Execute(fila);
                modelo.RepresentanteDignatarioId = Guid.CreateVersion7().ToString("D");
                modelo.FirmarEstadoFinancieroCommand.Execute(null);
            }

            Assert.True(modelo.MostrarConfirmacion);
            var nuevo = Guid.CreateVersion7().ToString("D");
            switch (campo)
            {
                case "reporte": modelo.ReporteFirmarId = nuevo; break;
                case "representante": modelo.RepresentanteDignatarioId = nuevo; break;
                case "contador": modelo.ContadorUsuarioId = nuevo; break;
                case "anterior": modelo.EmisionAnteriorId = nuevo; break;
                case "archivo": modelo.ArchivoReemplazoId = nuevo; break;
                case "desmontaje":
                    var ventana = new Window { Content = new PantallaEstadosFinancieros { DataContext = modelo } };
                    try
                    {
                        ventana.Show();
                        ventana.Content = null;
                        Dispatcher.UIThread.RunJobs();
                        Assert.False(modelo.MostrarConfirmacion);
                    }
                    finally { ventana.Close(); }
                    break;
            }
            await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
            Assert.False(modelo.MostrarConfirmacion);
            Assert.Equal(0, transporte.Llamadas);
        });

    private sealed class TransporteSinRed : HttpMessageHandler
    {
        public int Llamadas { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            throw new InvalidOperationException("No se esperaba una solicitud remota.");
        }
    }
}
