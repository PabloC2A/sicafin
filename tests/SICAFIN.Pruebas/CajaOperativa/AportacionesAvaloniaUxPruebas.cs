using System.Net.Http;
using System.Windows.Input;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using Material.Icons;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class AportacionesAvaloniaUxPruebas
{
    [Fact]
    public Task PantallaRecaudacionCompuesta_UsaProgresoKpisNotificacionFlotanteYEstadosVacios() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaRecaudacionCompuestaViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var vista = new PantallaRecaudacionCompuesta { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var anillo = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Equal("ProgresoOperacion", anillo.Name);
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(anillo)));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(anillo));
                Assert.False(anillo.IsActive);

                Assert.Empty(vista.GetLogicalDescendants().OfType<FAInfoBar>());
                var pantalla = Assert.IsAssignableFrom<SICAFIN.Escritorio.Navegacion.IPantalla>(modelo);
                using var principal = new SICAFIN.Escritorio.MainWindowViewModel(
                    new SICAFIN.Escritorio.Navegacion.CatalogoPantallas([pantalla]), canal);
                principal.PantallaActiva = pantalla;

                ComprobarPestanaVacia(vista, "Políticas activas consultadas", IconoSicafin.Configuracion,
                    "Sin políticas activas", modelo.ListarPoliticasActivasCommand);
                var tablaPoliticas = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.False(tablaPoliticas.IsEffectivelyVisible);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                ComprobarPestanaVacia(vista, "Productos de aportación consultados", IconoSicafin.Ahorros,
                    "Sin productos de aportación", modelo.ListarProductosAportacionCommand);
                var tablaProductos = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.False(tablaProductos.IsEffectivelyVisible);

                modelo.IndicePestana = 2;
                Dispatcher.UIThread.RunJobs();
                ComprobarPestanaVacia(vista, "Fondos institucionales consultados", IconoSicafin.Institucion,
                    "Sin fondos institucionales activos", modelo.ListarFondosCommand);
                var tablaFondos = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.False(tablaFondos.IsEffectivelyVisible);

                modelo.PublicarAviso(TipoNotificacion.Error, "Error de prueba");
                Dispatcher.UIThread.RunJobs();
                Assert.True(principal.HayNotificacionAbierta);
                Assert.Equal(TipoNotificacion.Error, principal.TipoNotificacionActual);
                Assert.Equal("Error de prueba", principal.MensajeNotificacion);

                modelo.PublicarAviso(TipoNotificacion.Advertencia, "Advertencia de prueba");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(TipoNotificacion.Advertencia, principal.TipoNotificacionActual);

                modelo.PublicarAviso(TipoNotificacion.Exito, "Operación confirmada");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(TipoNotificacion.Exito, principal.TipoNotificacionActual);

                modelo.PublicarAviso(TipoNotificacion.Informacion, "Aviso informativo");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(TipoNotificacion.Informacion, principal.TipoNotificacionActual);

                principal.LimpiarNotificacion();
                Dispatcher.UIThread.RunJobs();
                Assert.False(principal.HayNotificacionAbierta);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task PantallaRecaudacionCompuesta_ConservaTablasComandosYAcciones() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaRecaudacionCompuestaViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var vista = new PantallaRecaudacionCompuesta { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal("CÓDIGO", modelo.TablaFondos.E1);
                Assert.Equal("NOMBRE", modelo.TablaFondos.E2);
                Assert.Equal("MODALIDAD", modelo.TablaFondos.E3);
                Assert.Equal("SALDO DISP.", modelo.TablaFondos.E4);
                Assert.Equal("CONTRIBUCIÓN / DEVOLUTIVO", modelo.TablaFondos.E5);
                Assert.Equal("VIGENTE DESDE / REGLAS", modelo.TablaPoliticas.E5);
                Assert.Equal("PERIODICIDAD / ESTADO", modelo.TablaProductosAportacion.E5);

                var tablaPoliticas = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.Same(modelo.TablaPoliticas, tablaPoliticas.DataContext);
                VerificarBoton(vista, "Buscar socio", "Buscar socio", MaterialIconKind.Magnify,
                    modelo.BuscarSocioPorIdentificacionCommand);
                VerificarBoton(vista, "Consultar políticas activas", "Consultar políticas activas",
                    MaterialIconKind.Refresh, modelo.ListarPoliticasActivasCommand);
                VerificarBoton(vista, "Registrar recaudación compuesta", "Registrar recaudación compuesta",
                    MaterialIconKind.CashMultiple, modelo.RegistrarRecaudacionCompuestaCommand);
                VerificarBoton(vista, "Agregar regla", "Agregar regla", MaterialIconKind.Plus,
                    modelo.AgregarReglaCommand);
                VerificarBoton(vista, "Quitar regla", "Quitar regla", MaterialIconKind.Close,
                    modelo.QuitarReglaCommand);
                VerificarBoton(vista, "Guardar política compuesta", "Guardar política compuesta",
                    MaterialIconKind.CheckCircleOutline, modelo.DefinirPoliticaCuotaCommand);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                var tablaProductos = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.Same(modelo.TablaProductosAportacion, tablaProductos.DataContext);
                VerificarBoton(vista, "Listar productos", "Listar productos", MaterialIconKind.Refresh,
                    modelo.ListarProductosAportacionCommand);
                VerificarBoton(vista, "Guardar producto", "Guardar producto",
                    MaterialIconKind.CheckCircleOutline, modelo.DefinirProductoAportacionCommand);
                VerificarBoton(vista, "Consultar cuenta", "Consultar cuenta", MaterialIconKind.Magnify,
                    modelo.ConsultarCuentaAportacionesCommand);
                VerificarBoton(vista, "Abrir cuenta", "Abrir cuenta", MaterialIconKind.Plus,
                    modelo.AbrirCuentaAportacionesCommand);
                VerificarBoton(vista, "Registrar aportación", "Registrar aportación",
                    MaterialIconKind.CashMultiple, modelo.RegistrarAportacionCommand);

                modelo.IndicePestana = 2;
                Dispatcher.UIThread.RunJobs();
                var tablaFondos = Assert.Single(vista.GetVisualDescendants().OfType<TablaTexto>());
                Assert.Same(modelo.TablaFondos, tablaFondos.DataContext);
                VerificarBoton(vista, "Listar fondos", "Listar fondos", MaterialIconKind.Refresh,
                    modelo.ListarFondosCommand);
                VerificarBoton(vista, "Crear fondo", "Crear fondo", MaterialIconKind.Plus,
                    modelo.CrearFondoCommand);
                VerificarBoton(vista, "Registrar ingreso", "Registrar ingreso", MaterialIconKind.CashMultiple,
                    modelo.RegistrarIngresoFondoCommand);
                VerificarBoton(vista, "Pagar beneficio", "Pagar beneficio", MaterialIconKind.PercentOutline,
                    modelo.PagarBeneficioFondoCommand);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    private static void ComprobarPestanaVacia(
        PantallaRecaudacionCompuesta vista,
        string etiquetaKpi,
        IconoSicafin iconoKpi,
        string tituloVacio,
        ICommand comandoListado)
    {
        var tarjeta = Assert.Single(vista.GetVisualDescendants().OfType<TarjetaKpi>());
        Assert.Equal(etiquetaKpi, tarjeta.Etiqueta);
        Assert.Equal(iconoKpi, tarjeta.Icono);
        Assert.Equal("0", tarjeta.Valor);

        var vacio = Assert.Single(vista.GetVisualDescendants().OfType<EstadoVacio>());
        Assert.True(vacio.IsVisible);
        Assert.Equal(tituloVacio, vacio.Titulo);
        Assert.Same(comandoListado, vacio.ComandoAccion);
    }

    private static void VerificarBoton(
        Control vista,
        string nombre,
        string texto,
        MaterialIconKind icono,
        ICommand comando)
    {
        var boton = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
            candidato => candidato.Content is EtiquetaIcono
                && string.Equals(AutomationProperties.GetName(candidato), nombre, StringComparison.Ordinal));
        var etiqueta = Assert.IsType<EtiquetaIcono>(boton.Content);
        Assert.Equal(texto, etiqueta.Texto);
        Assert.Equal(icono, etiqueta.Icono);
        Assert.Same(comando, boton.Command);
    }
}
