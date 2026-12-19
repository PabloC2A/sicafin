using System.Net.Http;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

public sealed class PrevencionCorreccionesUxPruebas
{
    [Fact]
    public Task PrecargaResuPermiteConfirmarSinFilaSeleccionada() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        canal.EstablecerSesion("sesion-prevencion");
        canal.Operativo.UltimoReporteEmitidoId = Guid.CreateVersion7().ToString("D");
        using var modelo = new PantallaReportesResuViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.PrecargarDesdeSesionCommand.Execute(null);
        modelo.FechaEnvio = "2026-02-10";
        modelo.AcuseRecibo = "ACUSE-01";
        modelo.SolicitarEnvioResuCommand.Execute(null);
        Assert.Null(modelo.TablaResu.Seleccionada);
        Assert.True(modelo.MostrarConfirmacion);
        return Task.CompletedTask;
    });

    [Fact]
    public Task CambiarFiltroRosDescartaListadoAnterior() => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaReportesRosViewModel(canal);
        modelo.TablaRos.Cargar([new FilaTexto("ROS", Id: Guid.CreateVersion7().ToString("D"))]);
        modelo.FiltroEnvio = "ENVIADO";
        Assert.True(modelo.TablaRos.Paginador.Vacio);
        Assert.Equal("—", modelo.TotalRosConsulta);
        Assert.Equal("—", modelo.RosPendientesConsulta);
        Assert.Equal("—", modelo.RosEnviadosConsulta);
        return Task.CompletedTask;
    });

    [Fact]
    public Task AlertaAceptaUuidEquivalenteAlConfirmar() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new Transporte();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-prevencion");
        using var modelo = new PantallaAlertasLavadoViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var id = Guid.CreateVersion7();
        modelo.AlertaLavadoId = id.ToString("N").ToUpperInvariant();
        modelo.Analisis = "Análisis inicial";
        modelo.DecisionCierre = modelo.Decisiones[1];
        modelo.SolicitarCierreCommand.Execute(null);
        Assert.True(modelo.MostrarConfirmacion);
        modelo.AlertaLavadoId = $" {id:D} ";
        await modelo.ConfirmarOperacionCommand.ExecuteAsync(null);
        Assert.Equal(1, transporte.Cierres);
    });

    private sealed class Transporte : HttpMessageHandler
    {
        public int Cierres { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/CerrarAlerta", StringComparison.Ordinal) == true)
            {
                Cierres++;
            }

            throw new HttpRequestException("Transporte de prueba.");
        }
    }
}
