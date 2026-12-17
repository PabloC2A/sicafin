using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class PantallaAdmisionSocioEscritorioPruebas
{
    [Fact]
    public async Task SeleccionarPersonaConservaElVinculoPredeterminadoEnSuIdentificador()
    {
        using var transporte = new SociosEscritorioPruebas.TransporteSocios();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConCapacidades(CatalogoPermisos.AdmitirSocio);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaAdmisionSocioViewModel(canal));
        var vinculo = new OpcionVinculoComunCatalogo(Guid.CreateVersion7().ToString("D"), "Vínculo predeterminado");
        modelo.VinculosComunesDisponibles.Add(vinculo);
        modelo.AdmisionVinculoSeleccionado = vinculo;
        modelo.Buscador.Texto = "Persona prueba";

        await modelo.Buscador.SeleccionarAsync(new OpcionBusquedaSocio(
            Guid.CreateVersion7().ToString("D"), string.Empty, string.Empty, "C", "0102030405", "Persona prueba", "ACTIVO"));

        Assert.Same(vinculo, modelo.AdmisionVinculoSeleccionado);
        Assert.Equal(vinculo.VinculoId, modelo.AdmisionVinculoId);
        Assert.NotEmpty(modelo.AdmisionPersonaId);

        modelo.Buscador.Texto = "Otra persona";
        Assert.Empty(modelo.AdmisionPersonaId);
        Assert.Null(modelo.PersonaAdmisionEncontrada);
        Assert.Equal("Otra persona", modelo.Buscador.Texto);
    }

    [Fact]
    public async Task EditarMientrasBusca_CancelaLaConsultaYLiberaElIndicador()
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
                    iniciada.TrySetResult();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, espera.Token);
                    }
                    finally
                    {
                        if (token.IsCancellationRequested)
                        {
                            cancelada.TrySetResult();
                        }
                    }
                }
            },
        };
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte).ConCapacidades(CatalogoPermisos.AdmitirSocio);
        using var canal = sesion.ConstruirCanal();
        using var modelo = sesion.PrepararPantalla(new PantallaAdmisionSocioViewModel(canal));
        modelo.Buscador.Texto = "Consulta anterior";
        var busqueda = modelo.Buscador.BuscarTextoAsync(modelo.Buscador.Texto);

        await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.True(modelo.Ocupado);
        modelo.Buscador.Texto = "Nueva consulta";
        await cancelada.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await busqueda;

        Assert.False(modelo.Ocupado);
        Assert.Empty(modelo.AdmisionPersonaId);
        Assert.Equal("Nueva consulta", modelo.Buscador.Texto);
    }

    [Fact]
    public Task PresentaSuOperacionEnVistaDedicada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new SociosEscritorioPruebas.TransporteSocios();
            using var canal = new ConstructorSesionEscritorio().ConServidor(transporte).ConstruirCanal();
            using var modelo = new PantallaAdmisionSocioViewModel(canal);
            var vista = new PantallaAdmisionSocio { DataContext = modelo };
            var ventana = new Window { Content = vista, Width = 1100, Height = 760 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(vista.GetLogicalDescendants().OfType<TabControl>());
                Assert.Single(vista.GetLogicalDescendants().OfType<BuscadorSocioPredictivo>());
                Assert.Contains(vista.GetLogicalDescendants().OfType<Button>(),
                    boton => ReferenceEquals(boton.Command, modelo.AdmitirSocioCommand));
                Assert.Empty(vista.GetLogicalDescendants().OfType<FAInfoBar>());
            }
            finally
            {
                ventana.Close();
            }

            return Task.CompletedTask;
        });
}
