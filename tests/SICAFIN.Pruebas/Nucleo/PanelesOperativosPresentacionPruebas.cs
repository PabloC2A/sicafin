using System.Windows.Input;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Dialogos;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class PanelesOperativosPresentacionPruebas
{
    [Theory]
    [InlineData("inversion", 520, 2)]
    [InlineData("inversion", 400, 1)]
    [InlineData("incidente", 520, 2)]
    [InlineData("incidente", 400, 1)]
    [InlineData("orden", 520, 2)]
    [InlineData("orden", 400, 1)]
    [InlineData("gobierno", 520, 2)]
    [InlineData("gobierno", 400, 1)]
    [InlineData("territorio", 520, 2)]
    [InlineData("territorio", 400, 1)]
    [InlineData("ros", 520, 2)]
    [InlineData("ros", 400, 1)]
    [InlineData("norma", 520, 2)]
    [InlineData("norma", 400, 1)]
    [InlineData("manual", 520, 2)]
    [InlineData("manual", 400, 1)]
    [InlineData("producto", 520, 2)]
    [InlineData("producto", 400, 1)]
    [InlineData("riesgo", 520, 2)]
    [InlineData("riesgo", 400, 1)]
    public Task Panel_AdaptaCamposYConservaLasAcciones(string tipo, int ancho, int columnas) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal =>
            {
                switch (tipo)
                {
                    case "inversion":
                        var inversion = new PantallaInversionesViewModel(canal);
                        return (PrepararPantalla(inversion), new PanelRegistrarInversion { DataContext = new FormularioRegistrarInversion(inversion) });
                    case "incidente":
                        var incidente = new PantallaIncidentesSeguridadViewModel(canal);
                        return (PrepararPantalla(incidente), new PanelRegistrarIncidente { DataContext = new FormularioRegistrarIncidente(incidente) });
                    case "orden":
                        var orden = new PantallaBloqueosCuentaViewModel(canal);
                        return (PrepararPantalla(orden), new PanelAplicarBloqueoCuenta { DataContext = new FormularioAplicarBloqueoCuenta(orden) });
                    case "gobierno":
                        var gobierno = new PantallaDignatariosYRequisitosViewModel(canal);
                        return (PrepararPantalla(gobierno), new PanelPosesionarDignatario { DataContext = new FormularioPosesionarDignatario(gobierno) });
                    case "territorio":
                        var territorio = new PantallaDivisionTerritorialViewModel(canal);
                        return (PrepararPantalla(territorio), new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(territorio) });
                    case "ros":
                        var ros = new PantallaReportesRosViewModel(canal);
                        return (PrepararPantalla(ros), new PanelGenerarRos { DataContext = new FormularioGenerarRos(ros) });
                    case "norma":
                        var norma = new PantallaNormasYAlertasViewModel(canal);
                        return (PrepararPantalla(norma), new PanelRegistrarNorma { DataContext = new FormularioRegistrarNorma(norma) });
                    case "manual":
                        var manual = new PantallaManualCreditoViewModel(canal);
                        return (PrepararPantalla(manual), new PanelVersionarManualCredito { DataContext = new FormularioVersionarManualCredito(manual) });
                    case "producto":
                        var producto = new PantallaProductosCreditoViewModel(canal);
                        return (PrepararPantalla(producto), new PanelDefinirProductoCredito { DataContext = new FormularioDefinirProductoCredito(producto) });
                    case "riesgo":
                        var riesgo = new PantallaPoliticasRiesgoViewModel(canal);
                        return (PrepararPantalla(riesgo), new PanelFijarPoliticaRiesgo { DataContext = new FormularioFijarPoliticaRiesgo(riesgo) });
                    default:
                        throw new ArgumentOutOfRangeException(nameof(tipo));
                }
            },
            vista =>
            {
                var grillas = vista.GetVisualDescendants().OfType<GrillaCamposAdaptativa>()
                    .Where(grilla => grilla.IsEffectivelyVisible).ToArray();
                Assert.NotEmpty(grillas);
                Assert.All(grillas, grilla => Assert.Equal(columnas, grilla.ColumnDefinitions.Count));
                var dialogo = Assert.Single(vista.GetVisualDescendants().OfType<DialogoFormulario>());
                (ICommand aceptar, ICommand cancelar) = vista.DataContext switch
                {
                    FormularioRegistrarInversion f => (f.Pantalla.RegistrarInversionCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioRegistrarIncidente f => (f.Pantalla.RegistrarIncidenteCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioAplicarBloqueoCuenta f => (f.Pantalla.AplicarOrdenCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioPosesionarDignatario f => (f.Pantalla.PosesionarCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioDivisionTerritorial f => (f.Pantalla.GuardarElementoCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioGenerarRos f => (f.Pantalla.ReportarRosCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioRegistrarNorma f => (f.Pantalla.RegistrarNormaCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioVersionarManualCredito f => (f.Pantalla.VersionarManualCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioDefinirProductoCredito f => (f.Pantalla.DefinirProductoCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    FormularioFijarPoliticaRiesgo f => (f.Pantalla.FijarPoliticaCommand, f.Pantalla.CerrarFormularioFlotanteCommand),
                    _ => throw new InvalidOperationException(),
                };
                Assert.Same(aceptar, dialogo.ComandoAceptar);
                Assert.Same(cancelar, dialogo.ComandoCancelar);

                if (tipo is "gobierno" or "ros")
                {
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SICAFIN.Escritorio.Controles.Formularios.CampoFecha>(
                        vista, tipo == "gobierno" ? "Fecha de posesión (DD/MM/AAAA) *" : "Fecha de conocimiento (DD/MM/AAAA)");
                }
                else if (vista.DataContext is FormularioDivisionTerritorial territorial)
                {
                    foreach (var clase in territorial.Pantalla.TiposElemento)
                    {
                        territorial.Pantalla.TipoElementoSeleccionado = clase;
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        var activa = Assert.Single(vista.GetVisualDescendants().OfType<GrillaCamposAdaptativa>(),
                            grilla => grilla.IsEffectivelyVisible);
                        Assert.Equal(columnas, activa.ColumnDefinitions.Count);
                    }
                }

                if (tipo is "norma" or "manual" or "producto")
                {
                    AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SICAFIN.Escritorio.Controles.Formularios.CampoFecha>(
                        vista, "Vigente desde (DD/MM/AAAA) *");
                }

                if (tipo is "orden" or "ros")
                {
                    var nombreSelector = tipo == "orden"
                        ? "Política de retención documental"
                        : "Sesión de comité (opcional)";
                    Assert.Single(vista.GetVisualDescendants().OfType<ComboBox>(),
                        selector => selector.IsEffectivelyVisible && AutomationProperties.GetName(selector) == nombreSelector);
                }

                if (tipo == "manual")
                {
                    Assert.Single(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Formularios.SelectorBuscable>(),
                        selector => selector.IsEffectivelyVisible && AutomationProperties.GetName(selector) == "Resolución aprobatoria");
                }

                if (tipo is "ros" or "norma" or "manual")
                {
                    Assert.Contains(vista.GetVisualDescendants().OfType<Border>(),
                        resumen => resumen.IsEffectivelyVisible && resumen.Classes.Contains("resumen-operacion"));
                }

                if (vista.DataContext is FormularioVersionarManualCredito archivo)
                {
                    var elegir = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, archivo.Pantalla.ElegirArchivoManualCommand));
                    var quitar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, archivo.Pantalla.QuitarArchivoManualCommand));
                    Assert.Equal(new Avalonia.Thickness(0), elegir.BorderThickness);
                    Assert.Equal(new Avalonia.Thickness(0), quitar.BorderThickness);
                    Assert.Equal("Elegir archivo del manual", AutomationProperties.GetName(elegir));
                    Assert.Equal("Quitar archivo", AutomationProperties.GetName(quitar));
                    Assert.False(quitar.IsEffectivelyVisible);
                }

                if (vista.DataContext is FormularioFijarPoliticaRiesgo riesgo)
                {
                    Assert.Single(vista.GetVisualDescendants().OfType<ComboBox>(),
                        selector => selector.IsEffectivelyVisible && AutomationProperties.GetName(selector) == "Tipo de elemento");
                    string[] titulos = ["Banda de calificación", "Política de provisión", "Regla de cumplimiento"];
                    Assert.Equal(titulos.Length, riesgo.Pantalla.TiposElemento.Count);
                    for (var i = 0; i < titulos.Length; i++)
                    {
                        riesgo.Pantalla.TipoElemento = riesgo.Pantalla.TiposElemento[i].Codigo;
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        var seccion = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(),
                            bloque => bloque.IsEffectivelyVisible && bloque.Classes.Contains("encabezado-tarjeta") && titulos.Contains(bloque.Text));
                        Assert.Equal(titulos[i], seccion.Text);
                        var activas = vista.GetVisualDescendants().OfType<GrillaCamposAdaptativa>()
                            .Where(grilla => grilla.IsEffectivelyVisible).ToArray();
                        Assert.Equal(2, activas.Length);
                        Assert.All(activas, grilla => Assert.Equal(columnas, grilla.ColumnDefinitions.Count));
                        if (i < 2)
                        {
                            AsistentePresentacionAvalonia.VerificarEtiquetaVinculada<SICAFIN.Escritorio.Controles.Formularios.CampoFecha>(
                                vista, "Vigente desde (DD/MM/AAAA) *");
                        }
                    }
                }

                if (vista.DataContext is FormularioAplicarBloqueoCuenta oficio)
                {
                    var adjuntar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                        boton => ReferenceEquals(boton.Command, oficio.Pantalla.ElegirOficioCommand));
                    Assert.Equal(new Avalonia.Thickness(0), adjuntar.BorderThickness);
                    Assert.Equal("Adjuntar oficio digital", AutomationProperties.GetName(adjuntar));
                    Assert.Equal("Adjuntar oficio digital", ToolTip.GetTip(adjuntar));
                }
            }, ancho, 700);

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task Arqueo_ConservaAlineacionDeEncabezadoYFilas(int ancho) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<Control>(
            canal =>
            {
                var modelo = PrepararPantalla(new PantallaTurnosCajaViewModel(canal));
                modelo.IndicePestana = 1;
                return (modelo, new PantallaTurnosCaja { DataContext = modelo });
            },
            vista =>
            {
                var tabla = Assert.Single(vista.GetVisualDescendants()
                    .OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>(), control => control.IsEffectivelyVisible);
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado);
                var filas = tabla.GetVisualDescendants().OfType<Grid>()
                    .Where(grilla => !ReferenceEquals(grilla, encabezado) && grilla.ColumnDefinitions.Count == 3
                        && grilla.ColumnDefinitions[1].Width == encabezado.ColumnDefinitions[1].Width).ToArray();
                Assert.NotEmpty(filas);
                Assert.All(filas, fila =>
                {
                    Assert.Equal(encabezado.ColumnDefinitions.Select(c => c.Width), fila.ColumnDefinitions.Select(c => c.Width));
                    Assert.Equal(encabezado.ColumnSpacing, fila.ColumnSpacing);
                    Assert.Equal(encabezado.Bounds.Width, fila.Bounds.Width, precision: 0);
                });
            },
            ancho: ancho);

    private static TPantalla PrepararPantalla<TPantalla>(TPantalla pantalla)
        where TPantalla : PantallaEscrituraViewModel, IPantalla
    {
        var permisos = pantalla.Permisos.ToArray();
        return new ConstructorSesionEscritorio()
            .ConPermisos(permisos)
            .ConCapacidades(permisos)
            .PrepararPantalla(pantalla);
    }
}
