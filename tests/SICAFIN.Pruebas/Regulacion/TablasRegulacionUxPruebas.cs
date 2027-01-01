using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Pantallas.Regulacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;
using Xunit;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class TablasRegulacionUxPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task TablaPobladaComparteColumnasYAlineaImportes(int ancho) =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            var datos = new TablaTextoViewModel("CÓDIGO", "NOMBRE", "IMPORTE");
            datos.Cargar([new FilaTexto("002", "Nombre descriptivo de la regulación", "$ 25.000,00")]);
            var vista = new TablaRegulacion
            {
                DataContext = datos,
                Columnas = "100,*,160",
                AnchoMinimo = 650,
                ColumnaNumerica = 2,
            };
            var ventana = new Window { Content = vista, Width = ancho, Height = 540 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                var encabezado = Assert.IsType<Grid>(tabla.Encabezado);
                var monto = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(), celda => celda.Text == "$ 25.000,00");
                var fila = Assert.IsType<Grid>(monto.GetVisualParent());
                Assert.Equal(3, encabezado.ColumnDefinitions.Count);
                Assert.Equal(3, fila.ColumnDefinitions.Count);
                Assert.Equal(encabezado.ColumnDefinitions.Select(c => c.Width), fila.ColumnDefinitions.Select(c => c.Width));
                Assert.Equal(TextAlignment.Right, monto.TextAlignment);
                Assert.Equal(ancho == 620, tabla.AnchoContenido > tabla.Bounds.Width + 1);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task PantallasMontanSusTablasPobladas(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new System.Net.Http.HttpClientHandler());
        using var canales = new PantallaCanalesPagoViewModel(canal);
        using var manual = new PantallaManualCreditoViewModel(canal);
        using var normas = new PantallaNormasYAlertasViewModel(canal);
        using var parametros = new PantallaParametrosYFeriadosViewModel(canal);
        using var paramInst = new PantallaParametrosInstitucionalesViewModel(canal);
        using var paramNorm = new PantallaParametrosNormativosViewModel(canal);
        using var feriados = new PantallaCalendarioFeriadosViewModel(canal);
        using var riesgo = new PantallaPoliticasRiesgoViewModel(canal);
        VerificarPantallaCanales(new PantallaCanalesPago { DataContext = canales }, ancho, canales);
        VerificarPantalla(new PantallaManualCredito { DataContext = manual }, ancho, 3,
            manual.TablaNiveles, manual.TablaRequisitos, manual.TablaHistorial);
        VerificarPantallaNormas(new PantallaNormasYAlertas { DataContext = normas }, ancho, normas);
        VerificarPantalla(new PantallaParametrosYFeriados { DataContext = parametros }, ancho, 3,
            parametros.TablaParametrosInstitucionales, parametros.TablaParametros, parametros.TablaFeriados);
        VerificarPantalla(new PantallaParametrosInstitucionales { DataContext = paramInst }, ancho, 1,
            paramInst.TablaParametrosInstitucionales);
        VerificarPantalla(new PantallaParametrosNormativos { DataContext = paramNorm }, ancho, 1,
            paramNorm.TablaParametros);
        VerificarPantallaFeriados(new PantallaCalendarioFeriados { DataContext = feriados }, ancho, feriados);
        VerificarPantalla(new PantallaPoliticasRiesgo { DataContext = riesgo }, ancho, 3,
            riesgo.TablaBandas, riesgo.TablaProvisiones, riesgo.TablaReglas);
        return Task.CompletedTask;
    });

    private static void VerificarPantallaNormas(Control vista, int ancho, PantallaNormasYAlertasViewModel normas)
    {
        var fila = new FilaTexto("REG-002", "Registro normativo", "Vigente", "Expreso", string.Empty,
            Guid.CreateVersion7().ToString("D"));
        normas.TablaNormas.Cargar([fila]);
        normas.TablaAlertas.Cargar([fila]);
        normas.TablaArticulos.Cargar([fila]);
        normas.TablaObligaciones.Cargar([fila]);

        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            var pestanas = Assert.Single(vista.GetVisualDescendants().OfType<TabControl>());
            pestanas.SelectedIndex = 0;
            VerificarTablaEstandar(vista, "TablaNormasEstandar");
            pestanas.SelectedIndex = 1;
            VerificarTablaEstandar(vista, "TablaAlertasEstandar");
        }, ancho);

        var panel = new PanelArticulosNorma { DataContext = new FormularioArticulosNorma(normas, "Norma de prueba") };
        AsistentePresentacionAvalonia.EnVentana(panel, () =>
        {
            VerificarTablaEstandar(panel, "TablaArticulosNorma");
            VerificarTablaEstandar(panel, "TablaObligacionesNorma");
        }, ancho);
    }

    private static void VerificarTablaEstandar(Control vista, string nombre)
    {
        vista.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.Name == nombre);
        Assert.True(tabla.IsEffectivelyVisible);
        Assert.True(tabla.Bounds.Width > 0);
        Assert.Equal(1, Assert.IsType<ListBox>(tabla.Filas).ItemCount);
    }

    private static void VerificarPantallaCanales(Control vista, int ancho, PantallaCanalesPagoViewModel canales)
    {
        canales.PaginadorCanales.RefrescarFuente([new FilaCanalPago(Guid.CreateVersion7().ToString("D"), "VENTANILLA", "1. Mora → 2. Interés → 3. Capital", string.Empty, "MORA, INTERES, CAPITAL")]);
        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            vista.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
            Assert.True(tabla.IsEffectivelyVisible);
            Assert.Contains(tabla.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "ACCIONES");
        }, ancho);
    }

    private static void VerificarPantallaFeriados(Control vista, int ancho, PantallaCalendarioFeriadosViewModel feriados)
    {
        feriados.TablaFeriados.Cargar([new FilaTexto("01/01/2027", "Año Nuevo", "Nacional", "01/01/2027", "Sin término", Guid.CreateVersion7().ToString("D"))]);
        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            vista.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>(), t => t.Name == "TablaFeriadosCalendario");
            Assert.True(tabla.IsEffectivelyVisible);
        }, ancho);
    }

    private static void VerificarPantalla(Control vista, int ancho, int esperadas, params TablaTextoViewModel[] tablas)
    {
        foreach (var tabla in tablas)
        {
            tabla.Cargar([new FilaTexto("REG-002", "Registro normativo", "Dato de prueba", "En gestión")]);
        }

        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            var vistas = new HashSet<TablaTextoViewModel>();
            void RegistrarTablas()
            {
                vista.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                foreach (var tabla in vista.GetVisualDescendants().OfType<TablaRegulacion>().Where(t => t.IsEffectivelyVisible))
                {
                    var datos = Assert.IsType<TablaTextoViewModel>(tabla.DataContext);
                    Assert.False(datos.Paginador.Vacio);
                    Assert.True(tabla.Bounds.Width > 0);
                    if (tabla.MostrarInsigniaAlerta)
                    {
                        var insignia = Assert.Single(tabla.GetVisualDescendants().OfType<InsigniaEstado>(), i => i.IsEffectivelyVisible);
                        Assert.Equal("En gestión", insignia.Texto);
                        Assert.Equal("pendiente", insignia.Tipo);
                    }

                    vistas.Add(datos);
                }
            }

            var pestañas = vista.GetVisualDescendants().OfType<TabControl>().FirstOrDefault();
            if (pestañas is null)
            {
                RegistrarTablas();
            }
            else
            {
                for (var i = 0; i < pestañas.ItemCount; i++)
                {
                    pestañas.SelectedIndex = i;
                    RegistrarTablas();
                }
            }

            Assert.Equal(esperadas, vistas.Count);
        }, ancho);
    }
}
