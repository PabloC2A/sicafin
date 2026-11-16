using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AhorrosCalidadFase7LayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task ActivacionYMantenimiento_CompartenSelectorSinPerderSeleccion(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); var cuenta = AhorroFase5Datos.Cuenta(); var medio = AhorrosCalidadFase7Datos.Banco();
        AhorrosCalidadFase7Datos.Preparar(m, cuenta, medio);
        m.Send(Arg.Any<ListarSolicitudesCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([cuenta with { Estado = "Aprobada" }]));
        using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion();
        var solicitudes = new AhorroSolicitudesViewModel(m, sesion, nav); await solicitudes.CargaActual;
        solicitudes.SolicitudSeleccionada = Assert.Single(solicitudes.Solicitudes);
        solicitudes.MedioPagoSeleccionado = medio;
        Verificar(new AhorroSolicitudesView { DataContext = solicitudes }, selector => Assert.Same(medio, selector.SelectedItem));
        var mantenimiento = new AhorroMantenimientoViewModel(m, sesion, nav) { Cuenta = cuenta, RetirarSaldoAlCerrar = true };
        mantenimiento.MediosPago.Add(medio); mantenimiento.MedioPagoId = medio.Id;
        Verificar(new AhorroMantenimientoView { DataContext = mantenimiento }, selector => Assert.Equal(medio.Id, selector.SelectedValue));

        void Verificar(Control view, Action<MedioPagoSelector> comprobar)
        {
            var window = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = new ScrollViewer { Content = view } };
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var selector = Assert.Single(view.GetVisualDescendants().OfType<MedioPagoSelector>(), c => c.IsEffectivelyVisible);
                comprobar(selector);
                var punto = selector.TranslatePoint(default, view)!.Value;
                Assert.InRange(punto.X + selector.Bounds.Width, 1, view.Bounds.Width + 1);
                Assert.True(selector.Bounds.Height >= 42);
            }
            finally { window.Close(); }
        }
    });
}
