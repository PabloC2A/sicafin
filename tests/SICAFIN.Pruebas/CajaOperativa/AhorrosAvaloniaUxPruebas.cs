using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Controles.Primitivos;
using SICAFIN.Escritorio.Controles.Tarjetas;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class AhorrosAvaloniaUxPruebas
{
    [Fact]
    public Task PantallaAperturaAhorro_UsaProgresoKpiYNotificacionFlotanteConSeveridad() =>
        VerificarPantallaBaseAsync(
            canal => new PantallaAperturaAhorroViewModel(canal),
            () => new PantallaAperturaAhorro(),
            "Cuentas abiertas en la sesión",
            IconoSicafin.Ahorros,
            esperaEstadoVacio: true);

    [Fact]
    public Task PantallaBloqueosCuenta_UsaProgresoKpiYNotificacionFlotanteConSeveridad() =>
        VerificarPantallaBaseAsync(
            canal => new PantallaBloqueosCuentaViewModel(canal),
            () => new PantallaBloqueosCuenta(),
            "Bloqueos consultados",
            IconoSicafin.Seguridad,
            esperaEstadoVacio: true);

    [Fact]
    public Task PantallaNormativa_UsaProgresoYTablaSinKpiSolitario() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaNormativaViewModel(canal);
            var vista = new PantallaNormativa { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var anillo = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.False(anillo.IsActive);
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(anillo)));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(anillo));
                Assert.Empty(vista.GetVisualDescendants().OfType<SICAFIN.Escritorio.Controles.Tarjetas.TarjetaKpi>());
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task EditorProductoAhorro_UsaDialogoFormularioSinFAInfoBarYProgreso() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaNormativaViewModel(canal);
            var vista = new EditorProductoAhorro { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 900, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var anillo = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.False(anillo.IsActive);
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(anillo)));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(anillo));
                Assert.Empty(vista.GetVisualDescendants().OfType<FAInfoBar>());

                modelo.PublicarAviso(TipoNotificacion.Error, "El código es obligatorio.");
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("El código es obligatorio.", modelo.MensajeErrorActual);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public Task PantallaOperacionesAhorro_ConservaNombresYComandosDePestanas() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = new PantallaOperacionesAhorroViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            modelo.IndicePestana = 2;
            var vista = new PantallaOperacionesAhorro { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var anillo = Assert.IsType<FAProgressRing>(vista.FindControl<FAProgressRing>("ProgresoOperacion"));
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(anillo)));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(anillo));
                Assert.Empty(vista.GetLogicalDescendants().OfType<FAInfoBar>());

                Assert.Same(modelo.ConsultarCuentaDepositoCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaDeposito")!.ComandoBuscar);
                Assert.Same(modelo.ConsultarCuentaRetiroCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaRetiro")!.ComandoBuscar);
                Assert.Same(modelo.ConsultarOrigenTransferenciaCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaOrigen")!.ComandoBuscar);
                Assert.Same(modelo.ConsultarDestinoTransferenciaCommand,
                    vista.FindControl<CampoBusqueda>("BusquedaCuentaDestino")!.ComandoBuscar);
                Assert.NotNull(vista.FindControl<Grid>("CuentasTransferencia"));
                var transferir = Assert.Single(vista.GetVisualDescendants().OfType<Button>(),
                    boton => boton.IsEffectivelyVisible && Equals(boton.Content, "Transferir entre cuentas"));
                Assert.Same(modelo.TransferirCommand, transferir.Command);
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    private static Task VerificarPantallaBaseAsync<TVista, TModelo>(
        Func<CanalServicio, TModelo> crearModelo,
        Func<TVista> crearVista,
        string etiquetaKpi,
        IconoSicafin iconoKpi,
        bool esperaEstadoVacio)
        where TVista : Control
        where TModelo : PantallaEscrituraViewModel =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new CanalServicio(new HttpClientHandler());
            using var modelo = crearModelo(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            var vista = crearVista();
            vista.DataContext = modelo;
            var ventana = new Window { Content = vista, Width = 1280, Height = 860 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Empty(vista.GetLogicalDescendants().OfType<ProgressBar>());
                var anillo = Assert.Single(vista.GetLogicalDescendants().OfType<FAProgressRing>());
                Assert.Equal("ProgresoOperacion", anillo.Name);
                Assert.False(anillo.IsActive);
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(anillo)));
                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(anillo));

                Assert.Empty(vista.GetLogicalDescendants().OfType<FAInfoBar>());
                var pantalla = Assert.IsAssignableFrom<SICAFIN.Escritorio.Navegacion.IPantalla>(modelo);
                using var principal = new SICAFIN.Escritorio.MainWindowViewModel(
                    new SICAFIN.Escritorio.Navegacion.CatalogoPantallas([pantalla]), canal);
                principal.PantallaActiva = pantalla;

                var tarjeta = Assert.Single(vista.GetLogicalDescendants().OfType<TarjetaKpi>());
                Assert.Equal(etiquetaKpi, tarjeta.Etiqueta);
                Assert.Equal(iconoKpi, tarjeta.Icono);
                Assert.Equal("0", tarjeta.Valor);

                if (esperaEstadoVacio)
                {
                    var vacio = Assert.Single(vista.GetLogicalDescendants().OfType<EstadoVacio>());
                    Assert.True(vacio.IsVisible);
                }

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
}
