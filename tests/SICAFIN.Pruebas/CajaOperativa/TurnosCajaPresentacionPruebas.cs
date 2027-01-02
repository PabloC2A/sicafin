using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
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
    public Task Arqueo_SeparaConteoComparacionYCierreSinMoverSusComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaTurnosCajaViewModel(canal);
                return (modelo, new PantallaTurnosCaja { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaTurnosCajaViewModel>(vista.DataContext);
                var abrir = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Abrir turno"));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, abrir.HorizontalAlignment);
                Assert.Same(modelo.AbrirTurnoCommand, abrir.Command);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                var conteo = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaConteoCaja"));
                var comparacion = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaComparacionCaja"));
                var cierre = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaCierreCaja"));
                Assert.Contains(conteo.GetVisualDescendants().OfType<TextBlock>(), texto => texto.Text == "SUBTOTAL");
                Assert.Contains(comparacion.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.CalcularArqueoCommand));
                Assert.Contains(cierre.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.CerrarTurnoConArqueoCommand));
            });

    [Fact]
    public Task Boveda_SeparaMovimientoDeRespaldoYConservaElRegistro() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaMovimientosBovedaViewModel(canal);
                return (modelo, new PantallaMovimientosBoveda { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaMovimientosBovedaViewModel>(vista.DataContext);
                var datos = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaDatosBoveda"));
                Assert.Contains(datos.GetVisualDescendants().OfType<ComboBox>(),
                    selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Bóveda de destino o origen");
                var respaldo = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaRespaldoBoveda"));
                Assert.Contains(respaldo.GetVisualDescendants().OfType<ComboBox>(),
                    selector => Avalonia.Automation.AutomationProperties.GetName(selector) == "Supervisor aprobador (opcional)");
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SelectorBuscable>(respaldo,
                    "Código de tipo de transacción (opcional)");
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(respaldo, "Documento de soporte");
                var solicitud = Assert.Single(respaldo.GetVisualDescendants().OfType<Border>(),
                    borde => borde.Classes.Contains("resumen-operacion"));
                Assert.Equal(modelo.ResumenAprobacion, Assert.IsType<TextoResumenLinea>(solicitud.Child).Text);
                var boton = Assert.Single(respaldo.GetVisualDescendants().OfType<Button>(),
                    control => control.IsEffectivelyVisible && ReferenceEquals(control.Command, modelo.RegistrarMovimientoCommand));
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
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
                    "Saldo inicial declarado (USD)");

                var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
                pestanas.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(
                    vista,
                    "Testigo del arqueo * (según configuración institucional)",
                    "Política de retención del acta",
                    "Clasificación del acta",
                    "Justificación");
            });
}
