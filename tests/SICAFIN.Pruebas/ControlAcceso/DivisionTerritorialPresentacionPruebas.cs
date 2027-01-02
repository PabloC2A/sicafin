using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Contratos.ControlAcceso;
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
                Assert.Equal(3, pestanas.ItemCount);
                for (var indice = 0; indice < pestanas.ItemCount; indice++)
                {
                    pestanas.SelectedIndex = indice;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var tablas = vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tablas.TablaEstandar>()
                        .Where(tabla => tabla.IsEffectivelyVisible).ToArray();
                    Assert.Equal(indice == 0 ? 2 : 1, tablas.Length);

                    if (indice == 0)
                    {
                        Grid grilla = Assert.IsAssignableFrom<Grid>(vista.FindControl<Grid>("CatalogosBreves"));
                        Assert.Equal(ancho == 1560 ? 2 : 1, grilla.ColumnDefinitions.Count);
                        Assert.Equal(ancho == 1560 ? 1 : 2, grilla.RowDefinitions.Count);
                        Assert.InRange(Math.Abs(tablas[0].Bounds.Width - tablas[1].Bounds.Width), 0, 1);
                    }

                    foreach (var tabla in tablas)
                    {
                        Assert.InRange(tabla.Bounds.Width, 1, ancho);
                        Assert.Single(Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>()).Items);
                        var editar = Assert.Single(tabla.GetVisualDescendants().OfType<Button>(),
                            boton => AutomationProperties.GetName(boton) == "Editar registro territorial");
                        Assert.Equal("Editar registro territorial", ToolTip.GetTip(editar));
                        Assert.Contains("boton-accion-fila", editar.Classes);
                        Assert.Contains(tabla.GetVisualDescendants().OfType<TextBlock>(),
                            encabezado => encabezado.Text == "ACCIONES" && encabezado.Classes.Contains("encabezado-lista-entidad"));
                        if (tabla == tablas[0] && indice == 0)
                        {
                            editar.Command!.Execute(editar.CommandParameter);
                            Assert.True(modelo.MostrarFormularioFlotante);
                            Assert.False(modelo.FormularioFlotanteEsLateral);
                            Assert.Equal("01", modelo.ProvinciaId);
                            Assert.Equal("Pichincha", modelo.ProvinciaNombre);
                            modelo.CerrarFormularioFlotanteCommand.Execute(null);
                        }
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
    [Fact]
    public Task AltaYLapizDistinguenElModoDelFormulario() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-territorial");
            using var modelo = new PantallaDivisionTerritorialViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.TipoElemento = "TIPO_RELACION";
            modelo.NuevoElementoCommand.Execute(null);
            Assert.False(modelo.EsEdicion);
            Assert.Equal("Nuevo tipo de relación", modelo.TituloFormulario);
            Assert.Equal("2", modelo.GradoMaximoTexto);
            Assert.Empty(modelo.TipoRelacionCodigo);
            modelo.CerrarFormularioFlotanteCommand.Execute(null);

            var fila = new FilaTexto("CONYUGE", "3", Id: Guid.CreateVersion7().ToString("D"));
            modelo.TablaTiposRelacion.Cargar([fila]);
            modelo.EditarRelacionCommand.Execute(fila);
            Assert.True(modelo.EsEdicion);
            Assert.Equal("Editar tipo de relación", modelo.TituloFormulario);
            Assert.Equal("CONYUGE", modelo.TipoRelacionCodigo);
            Assert.Equal("3", modelo.GradoMaximoTexto);
            return Task.CompletedTask;
        });

    [Fact]
    public async Task GuardarConfirmadoRecargaCatalogoYCierraFormulario()
    {
        var ct = TestContext.Current.CancellationToken;
        using var servidor = new ServidorGrpcSimulado()
            .Registrar<MantenerDivisionTerritorialYTiposRelacionSolicitud, MantenerDivisionTerritorialYTiposRelacionRespuesta>(
                "/MantenerDivisionTerritorialYTiposRelacion",
                solicitud =>
                {
                    Assert.Equal("CONYUGE", solicitud.TipoRelacion.Codigo);
                    Assert.Equal(2, solicitud.TipoRelacion.GradoMaximo);
                    return new MantenerDivisionTerritorialYTiposRelacionRespuesta { Exito = true };
                })
            .Registrar<ListarDivisionTerritorialYTiposRelacionSolicitud, ListarDivisionTerritorialYTiposRelacionRespuesta>(
                "/ListarDivisionTerritorialYTiposRelacion",
                _ => new ListarDivisionTerritorialYTiposRelacionRespuesta
                {
                    Exito = true,
                    TiposRelacion = { new TipoRelacionDatosContrato { Codigo = "CONYUGE", GradoMaximo = 2, TipoRelacionId = Guid.CreateVersion7().ToString("D") } },
                });
        using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(servidor);
        canal.EstablecerSesion("sesion-territorial");
        using var modelo = new PantallaDivisionTerritorialViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        modelo.TipoElemento = "TIPO_RELACION";
        modelo.NuevoElementoCommand.Execute(null);
        modelo.TipoRelacionCodigo = "CONYUGE";

        await modelo.GuardarElementoCommand.ExecuteAsync(null).WaitAsync(ct);

        Assert.False(modelo.MostrarFormularioFlotante);
        Assert.Equal("CONYUGE", Assert.Single(modelo.TablaTiposRelacion.Paginador.Elementos).C1);
        Assert.Collection(servidor.Llamadas,
            llamada => Assert.EndsWith("/MantenerDivisionTerritorialYTiposRelacion", llamada.Ruta, StringComparison.Ordinal),
            llamada => Assert.EndsWith("/ListarDivisionTerritorialYTiposRelacion", llamada.Ruta, StringComparison.Ordinal));
        ct.ThrowIfCancellationRequested();
    }

    [Fact]
    public Task FormularioBloqueaTipoSoloAlEditarYNoOfrecePreparacionDuplicada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new SICAFIN.Escritorio.Servicios.CanalServicio(new HttpClientHandler());
            canal.EstablecerSesion("sesion-territorial");
            using var modelo = new PantallaDivisionTerritorialViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.TipoElemento = "TIPO_RELACION";
            modelo.NuevoElementoCommand.Execute(null);
            var panel = new PanelDivisionTerritorial { DataContext = new FormularioDivisionTerritorial(modelo) };
            AsistentePresentacionAvalonia.EnVentana(panel, () =>
            {
                var tipo = Assert.Single(panel.GetVisualDescendants().OfType<ComboBox>(),
                    selector => AutomationProperties.GetLabeledBy(selector) is TextBlock { Text: "Tipo de registro *" });
                Assert.True(tipo.IsEnabled);
                Assert.DoesNotContain(panel.GetVisualDescendants().OfType<Button>(),
                    boton => Equals(boton.Content, "Preparar nuevo tipo de relación"));
                Assert.Contains(panel.GetVisualDescendants().OfType<TextBox>(),
                    entrada => entrada.PlaceholderText == "Ej: CONYUGE, PADRE, HIJO");

                var fila = new FilaTexto("CONYUGE", "3", Id: Guid.CreateVersion7().ToString("D"));
                modelo.TablaTiposRelacion.Cargar([fila]);
                modelo.EditarRelacionCommand.Execute(fila);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.False(tipo.IsEnabled);
            }, 850, 640);
            return Task.CompletedTask;
        });
}
