using Avalonia.Controls;
using Avalonia.Threading;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using Xunit;

namespace SICAFIN.Pruebas.Escritorio;

[Trait("Categoria", "Escritorio")]
public sealed class AuditoriaConsultasVisualPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public async Task VistasConDatosMantienenContenidoYDescartanResultadosAlCambiarParametros(int ancho)
    {
        await SesionAvalonia.EjecutarAsync(() =>
        {
            using var handler = new HttpClientHandler();
            using var canal = new CanalServicio(handler, new OpcionesCanalServicio
            {
                DireccionServidor = "https://127.0.0.1:5443",
                HuellaSpkiCaSha256 = new string('a', 64),
            });
            using var historial = new PantallaHistorialAuditoriaViewModel(canal);
            using var integridad = new PantallaIntegridadAuditoriaViewModel(canal);
            using var cartera = new PantallaRevisionCarteraAuditoriaViewModel(canal);
            historial.TablaEventos.Cargar([new FilaTexto("17/12/2026", "Operador", "Crédito · Consulta", "Éxito", "Consulta realizada")]);
            integridad.TablaDocumentos.Cargar([new FilaTexto("Ref. 12345678", "Contrato", "Existe", "Sí", "Sin diferencias")]);
            cartera.TablaMuestra.Cargar([new FilaTexto("Ref. 87654321", "OP-001", "$ 100,00", "0 d", "Conforme")]);
            cartera.Evaluaciones.Add(new EvaluacionCarteraFila("id-interno", "OP-001", "CONFORME", "Completo"));

            foreach (var vista in new Control[]
            {
                new PantallaHistorialAuditoria { DataContext = historial },
                new PantallaIntegridadAuditoria { DataContext = integridad },
                new PantallaRevisionCarteraAuditoria { DataContext = cartera },
            })
            {
                var ventana = new Window { Content = vista, Width = ancho, Height = 760 };
                try
                {
                    ventana.Show();
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(vista.Bounds.Width > 0);
                    Assert.True(vista.Bounds.Height > 0);
                }
                finally
                {
                    ventana.Close();
                    Dispatcher.UIThread.RunJobs();
                }
            }

            historial.ModuloFiltro = "Crédito";
            integridad.EventoDesdeTexto = "1";
            cartera.MuestraFechaDesde = "01/12/2026";
            Assert.True(historial.TablaEventos.Paginador.Vacio);
            Assert.True(integridad.TablaDocumentos.Paginador.Vacio);
            Assert.True(cartera.TablaMuestra.Paginador.Vacio);
            Assert.Empty(cartera.Evaluaciones);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public void EvaluacionConservaIdInternoYTraduceResultado()
    {
        var fila = new EvaluacionCarteraFila("identidad", "OP-001", "CONFORME", "Inicial");
        fila.Resultado = "Observado";
        fila.Observaciones = "Revisar respaldo";
        var solicitud = fila.Solicitud();
        Assert.Equal("identidad", solicitud.ExpedienteCreditoId);
        Assert.Equal("OBSERVADO", solicitud.Resultado);
        Assert.Equal("Revisar respaldo", solicitud.Observaciones);
    }
}
