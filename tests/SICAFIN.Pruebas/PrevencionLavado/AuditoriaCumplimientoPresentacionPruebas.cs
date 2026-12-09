using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Escritorio")]
public sealed class AuditoriaCumplimientoPresentacionPruebas
{
    [Fact]
    public Task AuditoriaIdentificaLosSelectoresDeAuditorAperturaYHallazgo() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaAuditoriasYHallazgosViewModel(canal);
                return (modelo, new PantallaAuditoriasYHallazgos { DataContext = modelo });
            },
            vista =>
            {
                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de auditor *");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Tipo de auditoría *");

                pestanas.SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(vista, "Nivel de riesgo *");
            });

    [Fact]
    public Task CumplimientoIdentificaLosFiltrosDeRosYResu() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modeloRos = new PantallaReportesRosViewModel(canal);
            using var modeloResu = new PantallaReportesResuViewModel(canal);
            var ros = new PantallaReportesRos { DataContext = modeloRos };
            var resu = new PantallaReportesResu { DataContext = modeloResu };

            AsistentePresentacionAvalonia.EnVentana(ros, () =>
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(ros, "Estado de envío"));
            AsistentePresentacionAvalonia.EnVentana(resu, () =>
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<ComboBox>(resu, "Estado de la emisión"));
            return Task.CompletedTask;
        });
}
