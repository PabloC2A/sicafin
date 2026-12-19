using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class RemediacionPresentacionRegulacionPruebas
{
    [Fact]
    public Task BajaFeriadoEsVisibleSoloAlSeleccionarLaOperacion() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaParametrosYFeriadosViewModel(canal);
                return (modelo, new DialogoFeriado { DataContext = new FormularioFeriado(modelo) });
            },
            vista =>
            {
                var modelo = Assert.IsType<FormularioFeriado>(vista.DataContext).Pantalla;
                var formularioAlta = Assert.Single(vista.GetVisualDescendants().OfType<StackPanel>(),
                    panel => panel.Children.OfType<TextBlock>().Any(texto => Equals(texto.Text, "Registrar o corregir feriado")));
                var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    b => Equals(b.Content, "Dar de baja feriado"));
                Assert.False(boton.IsEffectivelyVisible);
                Assert.True(formularioAlta.IsEffectivelyVisible);
                modelo.AccionFeriado = "Dar de baja";
                Dispatcher.UIThread.RunJobs();
                Assert.True(boton.IsEffectivelyVisible);
                Assert.False(formularioAlta.IsEffectivelyVisible);
                modelo.AccionFeriado = "Registrar";
                Dispatcher.UIThread.RunJobs();
                Assert.False(boton.IsEffectivelyVisible);
                Assert.True(formularioAlta.IsEffectivelyVisible);
            });

    [Fact]
    public Task RecargaConservaSoloReferenciasDisponiblesEnSuCatalogo() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaPoliticasRiesgoViewModel(canal);
                return (modelo, new PantallaPoliticasRiesgo { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaPoliticasRiesgoViewModel>(vista.DataContext);
                var catalogo = modelo.Referencias;
                catalogo.Segmentos.Add(new("seg", "Segmento"));
                catalogo.Matrices.Add(new("mat", "Matriz"));
                Assert.Equal("seg", catalogo.ConservarSeleccion("SEGMENTOS", "seg"));
                Assert.Empty(catalogo.ConservarSeleccion("GRUPOS", "seg"));
                Assert.Equal("mat", catalogo.ConservarSeleccion("MATRICES", "mat"));
                catalogo.Limpiar();
                Assert.Empty(catalogo.ConservarSeleccion("SEGMENTOS", "seg"));
                Assert.Empty(catalogo.ConservarSeleccion("MATRICES", "mat"));
            });
}
