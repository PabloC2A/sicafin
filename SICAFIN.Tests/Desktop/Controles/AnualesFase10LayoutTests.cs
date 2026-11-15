using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.Views.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AnualesFase10LayoutTests
{
    [Theory]
    [InlineData(720, false)]
    [InlineData(1280, false)]
    [InlineData(720, true)]
    [InlineData(1280, true)]
    public Task ColumnasSeAlineanConNombreDeCuentaLargo(int ancho, bool oscuro) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>();
        m.Send(Arg.Any<ListarResumenesAnuales>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ResumenAnualDto>>.Exitoso([
            new(Guid.NewGuid(), 2026, "1.1.01.05.01-CUENTA-LARGA", "OFICINA-NORTE", "USD", 125000.25m, 10000.20m, 115000.05m)]));
        using var nav = new NavigationStore(); var vm = new ResumenesAnualesViewModel(m, ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto); await vm.CargaActual;
        vm.NuevoRegistroCommand.Execute(null);
        var view = new ResumenesAnualesView { DataContext = vm }; var window = new Window { Width = ancho, Height = 1000, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
            var tabla = view.FindControl<StandardTable>("AnnualTable")!; Assert.True(tabla.IsVisible);
            var cabecera = Assert.IsType<Grid>(tabla.Header); var filas = Assert.IsType<ItemsControl>(tabla.Rows);
            var fila = Assert.Single(filas.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 6);
            for (var i = 0; i < 6; i++) Assert.InRange(Math.Abs(cabecera.ColumnDefinitions[i].ActualWidth - fila.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "USD");
            var respuesta = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
            m.Send(Arg.Any<RegistrarResumenAnual>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
            vm.CuentaRegistro = "1.1.01"; vm.OficinaRegistro = "01";
            var guardar = vm.GuardarRegistroCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var campo = Assert.Single(view.GetVisualDescendants().OfType<TextBox>(), input => AutomationProperties.GetName(input) == "Código de cuenta del resumen");
            Assert.False(campo.IsEffectivelyEnabled);
            respuesta.SetResult(Resultado<Guid>.Fallido(DomainError.BusinessRule("Resumen ya registrado")));
            await guardar;
            Assert.True(campo.IsEffectivelyEnabled);
            Assert.True(vm.MostrarRegistro);
            Assert.Equal("Resumen ya registrado", vm.ErrorRegistro);
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
