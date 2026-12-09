using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class TurnosCajaPresentacionPruebas
{
    [Fact]
    public Task TurnosMuestraElAlcanceDeLaSesionYLosNombresOperativosDeLasPestanas() =>
        EnPantalla(vista =>
        {
            var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
            Assert.Equal(
                ["Apertura de turno", "Conteo y cierre de caja"],
                pestanas.Items.OfType<TabItem>().Select(pestana => Assert.IsType<string>(pestana.Header)));
            Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(),
                texto => texto.Text == "Si abres un turno o haces el arqueo, el turno queda disponible en esta sesión de SICAFIN.");
        });

    [Fact]
    public Task AperturaYArqueoVinculanLosCamposConSusEtiquetasVisibles() =>
        EnPantalla(vista =>
        {
            VerificarEtiquetas(vista,
                ["Caja", "UUID de la caja", "Saldo inicial declarado (USD)"]);

            var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
            pestanas.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();

            VerificarEtiquetas(vista,
                ["UUID del turno (vacío usa el turno abierto del cajero)",
                 "UUID del testigo (opcional / requerido si existe diferencia)",
                 "UUID política de retención del acta", "Clasificación del acta", "Justificación"]);
        });

    private static void VerificarEtiquetas(PantallaTurnosCaja vista, string[] esperadas)
    {
        var etiquetadas = vista.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => control is TextBox or ComboBox)
            .Select(control => AutomationProperties.GetLabeledBy(control))
            .OfType<TextBlock>()
            .Select(etiqueta => etiqueta.Text)
            .ToArray();

        Assert.All(esperadas, esperada => Assert.Contains(esperada, etiquetadas));
    }

    private static Task EnPantalla(Action<PantallaTurnosCaja> comprobar) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaTurnosCajaViewModel(canal);
            var vista = new PantallaTurnosCaja { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                comprobar(vista);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
}
