using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class DivisionTerritorialPresentacionPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogosPobladosConservanAnchoUtilEnTresResoluciones(int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-territorial");
            using var modelo = new PantallaDivisionTerritorialViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.TablaProvincias.Cargar([new FilaTexto("01", "Pichincha", Id: "01")]);
            modelo.TablaCantones.Cargar([new FilaTexto("0101", "01", "Quito")]);
            modelo.TablaParroquias.Cargar([new FilaTexto("010150", "0101", "Centro Histórico", "Urbana")]);
            modelo.TablaTiposRelacion.Cargar([new FilaTexto("REL-01", "2")]);
            var vista = new PantallaDivisionTerritorial { DataContext = modelo };
            AsistentePresentacionAvalonia.EnVentana(vista, () =>
            {
                var pestanas = vista.GetVisualDescendants().OfType<TabControl>().Single();
                Assert.Equal(4, pestanas.ItemCount);
                for (var indice = 0; indice < pestanas.ItemCount; indice++)
                {
                    pestanas.SelectedIndex = indice;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var tabla = vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>()
                        .Single(t => t.IsEffectivelyVisible);
                    Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
                    Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>().Single().Items);
                    var editar = Assert.Single(tabla.GetVisualDescendants().OfType<Button>(),
                        boton => AutomationProperties.GetName(boton) == "Editar registro territorial");
                    Assert.Equal("Editar registro territorial", ToolTip.GetTip(editar));
                    if (indice == 0)
                    {
                        editar.Command!.Execute(editar.CommandParameter);
                        Assert.True(modelo.FormularioFlotanteEsLateral);
                        Assert.Equal("01", modelo.ProvinciaId);
                        Assert.Equal("Pichincha", modelo.ProvinciaNombre);
                        modelo.CerrarFormularioFlotanteCommand.Execute(null);
                    }
                }
            }, ancho, 900);
            return Task.CompletedTask;
        });

    [Fact]
    public Task CambiarFiltroInvalidaLasFilasUsadasParaEditar() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-territorial");
            using var modelo = new PantallaDivisionTerritorialViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            Assert.True(modelo.PuedeEscribir);
            var filaAnterior = new FilaTexto("01", "Azuay", Id: "01");
            modelo.TablaProvincias.Cargar([filaAnterior]);

            modelo.FiltroProvinciaId = "02";
            modelo.EditarProvinciaCommand.Execute(filaAnterior);

            Assert.True(modelo.TablaProvincias.Paginador.Vacio);
            Assert.False(modelo.MostrarFormularioFlotante);
            return Task.CompletedTask;
        });

    [Fact]
    public void CambiarUsuarioLimpiaSelectoresAunqueLosFiltrosEstenVacios()
    {
        using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaDivisionTerritorialViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        var provincia = new OpcionTerritorioCatalogo("01", "Pichincha");
        var canton = new OpcionTerritorioCatalogo("0101", "Quito");
        modelo.ProvinciasFiltroDisponibles.Add(provincia);
        modelo.CantonesFiltroDisponibles.Add(canton);
        modelo.ProvinciasDisponibles.Add(provincia);
        modelo.CantonesDisponibles.Add(canton);
        modelo.ProvinciaPadreSeleccionada = provincia;
        modelo.CantonPadreSeleccionado = canton;

        modelo.CambiarUsuario(Guid.CreateVersion7());

        Assert.Empty(modelo.ProvinciasFiltroDisponibles);
        Assert.Empty(modelo.CantonesFiltroDisponibles);
        Assert.Empty(modelo.ProvinciasDisponibles);
        Assert.Empty(modelo.CantonesDisponibles);
        Assert.Null(modelo.ProvinciaFiltroSeleccionada);
        Assert.Null(modelo.CantonFiltroSeleccionado);
        Assert.Null(modelo.ProvinciaPadreSeleccionada);
        Assert.Null(modelo.CantonPadreSeleccionado);
        Assert.Null(modelo.ErrorConsultaTerritorial);
    }

    [Fact]
    public void CambiarProvinciaInvalidaElCantonPreviamenteSeleccionado()
    {
        using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaDivisionTerritorialViewModel(canal);
        modelo.CantonProvinciaId = "01";
        modelo.ParroquiaCantonId = "0101";
        modelo.CantonPadreSeleccionado = new OpcionTerritorioCatalogo("0101", "0101 — Cantón anterior");

        modelo.ProvinciaPadreSeleccionada = new OpcionTerritorioCatalogo("02", "02 — Nueva provincia");

        Assert.Equal("02", modelo.CantonProvinciaId);
        Assert.Null(modelo.CantonPadreSeleccionado);
        Assert.Empty(modelo.ParroquiaCantonId);
    }

    [Fact]
    public Task FormularioVinculaLosSelectoresConSusEtiquetasVisibles() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaDivisionTerritorialViewModel(canal)
                {
                    TipoElemento = "PARROQUIA",
                };
                modelo.TipoParroquia = modelo.TiposParroquia[0];
                return (modelo, new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(modelo) });
            },
            panel =>
            {
                var selectores = panel.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var etiquetas = selectores
                    .Select(selector => Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(selector)).Text)
                    .ToArray();
                Assert.Contains("Tipo de registro *", etiquetas);
                Assert.Contains("Provincia *", etiquetas);
                Assert.Contains("Cantón *", etiquetas);
                Assert.Contains("Tipo de parroquia *", etiquetas);
            },
            ancho: 850,
            alto: 640);
}
