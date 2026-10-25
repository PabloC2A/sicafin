using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AhorroTransferenciaViewTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Advertencias_SoloAparecenConDatosQueLasJustifican(bool tieneOrigen, bool bloqueada)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new AhorroTransferenciaViewModel(Substitute.For<IMediator>(), new SesionActual(), nav);
        if (tieneOrigen)
            vm.CuentaOrigen = new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000012", Guid.NewGuid(),
                Guid.NewGuid(), Guid.NewGuid(), 4, 1009, "Activa", new DateOnly(2026, 1, 1),
                new DateOnly(2026, 1, 1), null, null, [], SaldoDisponible: 1009,
                BloqueoDeDebitos: bloqueada, MotivoBloqueoDeDebitos: bloqueada ? "Bloqueo de prueba" : null);
        var view = new AhorroTransferenciaView { DataContext = vm };
        var window = new Window { Width = 1280, Height = 720, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var visibles = view.GetVisualDescendants().OfType<Border>()
                .Where(b => b.Classes.Contains("warning-banner") && b.IsEffectivelyVisible).ToArray();
            Assert.Equal(bloqueada ? 1 : 0, visibles.Length);
            if (bloqueada)
                Assert.Contains(visibles[0].GetVisualDescendants().OfType<TextBlock>(),
                    t => t.Text?.Contains("Bloqueo de prueba", StringComparison.Ordinal) == true);
        }
        finally { window.Close(); }
    });
}
