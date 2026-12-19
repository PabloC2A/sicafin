using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class AuditoriaInternaUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task ResultadosPobladosEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteAuditoria();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-auditoria");
        using var auditorias = new PantallaAuditoriasYHallazgosViewModel(canal);
        using var planes = new PantallaPlanesAccionAuditoriaViewModel(canal);
        auditorias.CambiarUsuario(Guid.CreateVersion7());
        planes.CambiarUsuario(Guid.CreateVersion7());
        auditorias.ConsultaAuditoriaId = Guid.CreateVersion7().ToString("D");
        planes.ConsultaPlanId = Guid.CreateVersion7().ToString("D");
        await auditorias.ConsultarAuditoriaCommand.ExecuteAsync(null);
        await planes.ConsultarPlanCommand.ExecuteAsync(null);
        Assert.Equal(1, auditorias.TotalHallazgos);
        Assert.Equal(1, auditorias.HallazgosRiesgoAlto);
        Assert.Equal(1, planes.TotalSeguimientos);
        VerificarTabla(new PantallaAuditoriasYHallazgos { DataContext = auditorias }, ancho);
        VerificarTabla(new PantallaPlanesAccionAuditoria { DataContext = planes }, ancho);
    });

    [Fact]
    public Task FormularioNoEscribeSobreOtroPlan() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteAuditoria();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-auditoria");
        using var planes = new PantallaPlanesAccionAuditoriaViewModel(canal);
        planes.CambiarUsuario(Guid.CreateVersion7());
        planes.SeguimientoPlanId = Guid.CreateVersion7().ToString("D");
        planes.AbrirRegistrarSeguimientoCommand.Execute(null);
        Assert.True(planes.MostrarFormularioFlotante);
        planes.SeguimientoPlanId = Guid.CreateVersion7().ToString("D");
        planes.FechaSeguimiento = "17/12/2026";
        planes.Avance = "Control aplicado";
        await planes.RegistrarSeguimientoCommand.ExecuteAsync(null);
        Assert.Equal(0, transporte.Llamadas);
    });

    [Fact]
    public Task CambiarReferenciaInvalidaDestinoDeEscritura() => SesionAvalonia.EjecutarAsync(async () =>
    {
        using var transporte = new TransporteAuditoria();
        using var canal = new CanalServicio(transporte);
        canal.EstablecerSesion("sesion-auditoria");
        using var auditorias = new PantallaAuditoriasYHallazgosViewModel(canal);
        using var planes = new PantallaPlanesAccionAuditoriaViewModel(canal);
        auditorias.CambiarUsuario(Guid.CreateVersion7());
        planes.CambiarUsuario(Guid.CreateVersion7());
        auditorias.ConsultaAuditoriaId = Guid.CreateVersion7().ToString("D");
        planes.ConsultaPlanId = Guid.CreateVersion7().ToString("D");
        await auditorias.ConsultarAuditoriaCommand.ExecuteAsync(null);
        await planes.ConsultarPlanCommand.ExecuteAsync(null);
        auditorias.ConsultaAuditoriaId = Guid.CreateVersion7().ToString("D");
        planes.ConsultaPlanId = Guid.CreateVersion7().ToString("D");
        Assert.Empty(auditorias.HallazgoAuditoriaId);
        Assert.Empty(auditorias.InformeAuditoriaId);
        Assert.Empty(planes.SeguimientoPlanId);
        auditorias.HallazgoTitulo = "Hallazgo";
        auditorias.HallazgoCondicion = "Condición";
        planes.FechaSeguimiento = "17/12/2026";
        planes.Avance = "Avance";
        await auditorias.RegistrarHallazgoCommand.ExecuteAsync(null);
        await planes.RegistrarSeguimientoCommand.ExecuteAsync(null);
        Assert.Equal(2, transporte.Llamadas);
    });

    private static void VerificarTabla(UserControl vista, int ancho)
    {
        var ventana = new Window { Content = vista, Width = ancho, Height = 900 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
            Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
            Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
            Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
        }
        finally
        {
            ventana.Close();
        }
    }

    private sealed class TransporteAuditoria : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            if (request.RequestUri!.AbsolutePath.EndsWith("/ConsultarAuditoria", StringComparison.Ordinal))
            {
                var hallazgo = ContratosGrpcPrueba.Crear("AuditoriaInterna.HallazgoAuditoriaContrato",
                    ("hallazgo_id", Guid.CreateVersion7().ToString("D")), ("titulo", "Control de conciliación"),
                    ("riesgo", "ALTO"), ("criterio", "Procedimiento de conciliación"));
                var auditoria = ContratosGrpcPrueba.Crear("AuditoriaInterna.AuditoriaDetalleContrato",
                    ("auditoria_id", Guid.CreateVersion7().ToString("D")), ("tipo_auditoria", "INTERNA"),
                    ("periodo_desde", "2026-01-01"), ("periodo_hasta", "2026-12-31"));
                ContratosGrpcPrueba.Agregar(auditoria, "hallazgos", hallazgo);
                var respuesta = ContratosGrpcPrueba.Crear("AuditoriaInterna.ConsultarAuditoriaRespuesta",
                    ("exito", true), ("auditoria", auditoria));
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            }

            if (request.RequestUri.AbsolutePath.EndsWith("/ConsultarPlanAccion", StringComparison.Ordinal))
            {
                var seguimiento = ContratosGrpcPrueba.Crear("AuditoriaInterna.SeguimientoPlanAccionContrato",
                    ("seguimiento_id", Guid.CreateVersion7().ToString("D")), ("fecha", "2026-12-17"),
                    ("avance", "Control aplicado"), ("verificado_por", "Auditoría"));
                var plan = ContratosGrpcPrueba.Crear("AuditoriaInterna.PlanAccionDetalleContrato",
                    ("plan_accion_id", Guid.CreateVersion7().ToString("D")), ("accion", "Revisar conciliación"),
                    ("fecha_compromiso", "2026-12-31"), ("estado", "EN_CURSO"));
                ContratosGrpcPrueba.Agregar(plan, "seguimientos", seguimiento);
                var respuesta = ContratosGrpcPrueba.Crear("AuditoriaInterna.ConsultarPlanAccionRespuesta",
                    ("exito", true), ("plan", plan));
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(respuesta));
            }

            throw new InvalidOperationException("No se esperaba una escritura.");
        }
    }
}
