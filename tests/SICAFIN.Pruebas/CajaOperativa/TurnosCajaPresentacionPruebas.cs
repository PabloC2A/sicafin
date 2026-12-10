using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class TurnosCajaPresentacionPruebas
{
    [Fact]
    public Task TurnosMuestraElAlcanceDeLaSesionYLosNombresOperativosDeLasPestanas() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaTurnosCajaViewModel(canal);
                return (modelo, new PantallaTurnosCaja { DataContext = modelo });
            },
            vista =>
            {
                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                Assert.Equal(
                    ["Apertura de turno", "Conteo y cierre de caja"],
                    pestanas.Items.OfType<TabItem>().Select(pestana => Assert.IsType<string>(pestana.Header)));
                Assert.Contains(
                    vista.GetVisualDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "Si abre un turno o realiza el arqueo, el turno queda disponible en esta sesión de SICAFIN.");
            });

    [Fact]
    public Task AperturaYArqueoVinculanLosCamposConSusEtiquetasVisibles() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaTurnosCajaViewModel(canal);
                return (modelo, new PantallaTurnosCaja { DataContext = modelo });
            },
            vista =>
            {
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(
                    vista,
                    "Caja",
                    "Identificador de la caja",
                    "Saldo inicial declarado (USD)");

                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(
                    vista,
                    "Identificador del turno (vacío usa el turno abierto del cajero)",
                    "Identificador del testigo (opcional / requerido si existe diferencia)",
                    "Identificador política de retención del acta",
                    "Clasificación del acta",
                    "Justificación");
            });
}
