using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class PantallaFichaSocioEscritorioPruebas
{
    [Fact]
    public Task BuscadorPermiteEditarMientrasSeConsultaLaFicha() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var ct = TestContext.Current.CancellationToken;
            var iniciada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancelada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var transporte = new SociosEscritorioPruebas.TransporteSocios
            {
                AntesDeResponder = async (ruta, token) =>
                {
                    if (ruta.EndsWith("/ListarPadronSocios", StringComparison.Ordinal))
                    {
                        using var espera = CancellationTokenSource.CreateLinkedTokenSource(token, ct);
                        using var registro = token.Register(() => cancelada.TrySetResult());
                        iniciada.TrySetResult();
                        await Task.Delay(Timeout.InfiniteTimeSpan, espera.Token);
                    }
                },
            };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
                .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona);
            using var canal = sesion.ConstruirCanal();
            using var modelo = sesion.PrepararPantalla(new PantallaFichaSocioViewModel(canal));
            var vista = new PantallaFichaSocio { DataContext = modelo };
            var ventana = new Window { Content = vista };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var buscador = Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
                modelo.Buscador.Texto = "Consulta anterior";
                var busqueda = modelo.Buscador.BuscarTextoAsync(modelo.Buscador.Texto);
                await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Dispatcher.UIThread.RunJobs();

                Assert.True(modelo.Ocupado);
                Assert.False(modelo.PuedeEditar);
                Assert.True(buscador.IsEffectivelyEnabled);

                modelo.Buscador.Texto = "Nueva consulta";
                await cancelada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                await busqueda;
                Assert.False(modelo.Ocupado);
                Assert.Null(modelo.Persona);
            }
            finally
            {
                ventana.Close();
            }
        });

    [Fact]
    public Task PresentaSuOperacionEnVistaDedicada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new SociosEscritorioPruebas.TransporteSocios();
            using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
            using var modelo = new PantallaFichaSocioViewModel(canal);
            var vista = new PantallaFichaSocio { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                var tabs = Assert.Single(vista.GetLogicalDescendants().OfType<TabControl>());
                Assert.Equal(4, tabs.Items.Count);
                var boton = Assert.IsType<Button>(vista.FindControl<Button>("AccionesFicha"));
                Assert.Null(boton.Command);
                var menu = Assert.IsType<MenuFlyout>(boton.Flyout);
                Assert.Contains(menu.Items.OfType<MenuItem>(), item =>
                    item.Header is SICAFIN.Escritorio.Controles.Primitivos.EtiquetaIcono { Texto: "Dar de baja" });
                Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });

    [Fact]
    public async Task BuscaDocumentoDeRefugiadoSinSelectorManual()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte)
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.RegistrarPersona);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaFichaSocioViewModel(canal));

        await modelo.Buscador.BuscarTextoAsync("REF-2026-001");

        Assert.Equal("REF-2026-001", modelo.Persona?.Identificacion);
        Assert.Equal("F", modelo.Persona?.TipoIdentificacion);
        Assert.Equal("Persona registrada", modelo.EstadoFicha);
    }
}
