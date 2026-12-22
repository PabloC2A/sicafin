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
    public Task PantallaRecaudacionCompuesta_UsaProgresoSinKpisSolitariosNotificacionFlotanteYEstadosVacios() =>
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
                Assert.Empty(vista.GetLogicalDescendants().OfType<TarjetaKpi>());
                Assert.Empty(vista.GetLogicalDescendants().OfType<TablaTexto>());
                var pantalla = Assert.IsAssignableFrom<SICAFIN.Escritorio.Navegacion.IPantalla>(modelo);
                using var principal = new SICAFIN.Escritorio.MainWindowViewModel(
                    new SICAFIN.Escritorio.Navegacion.CatalogoPantallas([pantalla]), canal);
                principal.PantallaActiva = pantalla;

                ComprobarPestanaVacia(vista, "Sin políticas activas", modelo.ListarPoliticasActivasCommand);
                var tablaPoliticas = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                Assert.False(tablaPoliticas.IsEffectivelyVisible);

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                ComprobarPestanaVacia(vista, "Sin productos de aportación", modelo.ListarProductosAportacionCommand);
                var tablaProductos = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                Assert.False(tablaProductos.IsEffectivelyVisible);

                modelo.IndicePestana = 2;
                Dispatcher.UIThread.RunJobs();
                ComprobarPestanaVacia(vista, "Sin fondos institucionales activos", modelo.ListarFondosCommand);
                var tablaFondos = Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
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

                Assert.Single(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.BuscadorSocioPredictivo>());
                Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                VerificarBoton(vista, "Consultar políticas activas", "Consultar políticas activas",
                    MaterialIconKind.Refresh, modelo.ListarPoliticasActivasCommand);
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.AbrirRecaudacionCompuestaCommand));
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.AbrirPoliticaCuotaCompuestaCommand));

                modelo.IndicePestana = 1;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                VerificarBoton(vista, "Listar productos", "Listar productos", MaterialIconKind.Refresh,
                    modelo.ListarProductosAportacionCommand);
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.AbrirProductoAportacionCommand));
                VerificarBoton(vista, "Consultar cuenta", "Consultar cuenta", MaterialIconKind.Magnify,
                    modelo.ConsultarCuentaAportacionesCommand);
                VerificarBoton(vista, "Abrir cuenta", "Abrir cuenta", MaterialIconKind.Plus,
                    modelo.AbrirCuentaAportacionesCommand);
                VerificarBoton(vista, "Registrar aportación", "Registrar aportación",
                    MaterialIconKind.CashMultiple, modelo.RegistrarAportacionCommand);

                modelo.IndicePestana = 2;
                Dispatcher.UIThread.RunJobs();
                Assert.Single(vista.GetVisualDescendants().OfType<TablaEstandar>());
                VerificarBoton(vista, "Listar fondos", "Listar fondos", MaterialIconKind.Refresh,
                    modelo.ListarFondosCommand);
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.AbrirFondoInstitucionalCommand));
                Assert.Contains(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && ReferenceEquals(boton.Command, modelo.AbrirOperacionFondoCommand));
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    private static void ComprobarPestanaVacia(
        PantallaRecaudacionCompuesta vista,
        string tituloVacio,
        ICommand comandoListado)
    {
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
