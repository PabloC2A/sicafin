using System.Net.Http;
using System.Reflection;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

public sealed partial class TesoreriaUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task EntidadesYCuentas_ConDatosConservaEtiquetasYTablas(double ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaEntidadesYCuentasViewModel(canal);
            var id = Guid.CreateVersion7().ToString("D");
            var entidades = (List<FilaEntidadSfnTabla>)typeof(PantallaEntidadesYCuentasViewModel)
                .GetField("_entidades", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(modelo)!;
            var cuentas = (List<FilaCuentaInstitucionalTabla>)typeof(PantallaEntidadesYCuentasViewModel)
                .GetField("_cuentas", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(modelo)!;
            entidades.Add(new(id, id, "COOPERATIVA", "COOP-001", "Registrada"));
            cuentas.Add(new(id, id, "000123456789", "AHORROS", id, "Ana Pérez"));
            modelo.PaginadorEntidades.RefrescarFuente(entidades);
            modelo.PaginadorCuentas.RefrescarFuente(cuentas);
            var vista = new PantallaEntidadesYCuentas { DataContext = modelo };
            var ventana = new Window { Width = ancho, Height = 850, Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Cooperativa", entidades[0].TipoVisible);
                Assert.Equal("Ahorros", cuentas[0].TipoVisible);
                Assert.Equal(1, modelo.PaginadorEntidades.TotalRegistros);
                Assert.Equal(1, modelo.PaginadorCuentas.TotalRegistros);
                Assert.Contains(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.IsEffectivelyVisible);
                modelo.PersonaEntidadId = id;
                modelo.IdentificacionPersonaEntidad = "1790000000001";
                Assert.Empty(modelo.PersonaEntidadId);
                modelo.PersonaNuevaEntidadId = id;
                modelo.IdentificacionPersonaNuevaEntidad = "1710000000";
                Assert.Empty(modelo.PersonaNuevaEntidadId);
            }
            finally
            {
                ventana.Close();
            }
            return Task.CompletedTask;
        });
}
