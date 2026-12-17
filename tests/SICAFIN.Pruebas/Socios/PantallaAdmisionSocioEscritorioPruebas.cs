using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Escritorio")]
public sealed class PantallaAdmisionSocioEscritorioPruebas
{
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
