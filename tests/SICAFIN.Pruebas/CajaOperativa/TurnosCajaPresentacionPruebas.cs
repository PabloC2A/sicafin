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
    public Task ArqueoSorpresivo_DistingueConteoYActaConSusAccionesOriginales() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaSupervisionCajaViewModel(canal);
                return (modelo, new PantallaSupervisionCaja { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaSupervisionCajaViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();

                var subtotal = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "SUBTOTAL");
                Assert.Equal(Avalonia.Media.TextAlignment.Right, subtotal.TextAlignment);
                var conteo = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaConteoSorpresivo"));
                Assert.Contains(conteo.GetVisualDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.PrevisualizarSorpresivoCommand));

                var acta = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaActaSorpresiva"));
                var acciones = Assert.Single(acta.GetVisualDescendants().OfType<WrapPanel>());
                Assert.Collection(acciones.Children.OfType<Button>(),
                    boton => Assert.Same(modelo.ElegirActaSorpresivaCommand, boton.Command),
                    boton => Assert.Same(modelo.CerrarArqueoSorpresivoCommand, boton.Command));
            });

    [Fact]
    public Task DobleFirma_SeparaConsultaDeResolucionYConservaLosComandos() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaSupervisionCajaViewModel(canal);
                return (modelo, new PantallaSupervisionCaja { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaSupervisionCajaViewModel>(vista.DataContext);
                var consulta = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaConsultaDobleFirma"));
                var busqueda = Assert.Single(consulta.GetVisualDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Formularios.CampoBusqueda>());
                Assert.Same(modelo.ConsultarSolicitudCommand, busqueda.ComandoBuscar);

                var resolucion = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaResolucionDobleFirma"));
                var acciones = Assert.Single(resolucion.GetVisualDescendants().OfType<WrapPanel>());
                Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, acciones.HorizontalAlignment);
                Assert.Collection(acciones.Children.OfType<Button>(),
                    boton => Assert.Same(modelo.AprobarSolicitudCommand, boton.Command),
                    boton => Assert.Same(modelo.RechazarSolicitudCommand, boton.Command));
                AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<TextBox>(resolucion, "Motivo del rechazo");
            });

    [Fact]
    public Task ReversosYAnulacion_IdentificaLosMotivosYAlineaLasAccionesExistentes() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaSupervisionCajaViewModel(canal);
                return (modelo, new PantallaSupervisionCaja { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaSupervisionCajaViewModel>(vista.DataContext);
                Assert.Single(vista.GetVisualDescendants().OfType<TabControl>()).SelectedIndex = 2;
                Dispatcher.UIThread.RunJobs();

                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(
                    vista,
                    "Identificador de la transacción original",
                    "Motivo del reverso",
                    "Identificador del crédito",
                    "Motivo de la anulación");
                foreach (var comando in new[] { modelo.RevertirTransaccionCommand, modelo.AnularDesembolsoCommand })
                {
                    var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, comando));
                    Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, boton.HorizontalAlignment);
                }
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
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(datos,
                    "Sentido del movimiento", "Monto en USD", "Identificador del turno abierto", "Identificador de bóveda (opcional)");
                var respaldo = Assert.IsType<Border>(vista.FindControl<Border>("TarjetaRespaldoBoveda"));
                AsistentePresentacionAvalonia.VerificarEtiquetasVinculadas(respaldo,
                    "Código de tipo de transacción (opcional)", "Documento de soporte",
                    "Identificador de la solicitud de doble firma aprobada (opcional)", "Identificador del supervisor que aprueba (opcional)");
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
