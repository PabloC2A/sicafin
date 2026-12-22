using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Controles.Exportacion;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Escritorio;

public sealed class ExportacionFase1Pruebas
{
    [Fact]
    public Task BotonExportacion_ReflejaEstadosActivosYConfirmacionReal() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var finalizacion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var comando = new AsyncRelayCommand(() => finalizacion.Task);
            var boton = new BotonExportacion { Clave = "pdf", Command = comando };
            var hermano = new BotonExportacion { Clave = "excel" };
            var ventana = new Window { Content = new StackPanel { Children = { boton, hermano } } };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                Task ejecucion = comando.ExecuteAsync(null);
                Assert.Contains(":exportando", boton.Classes);
                Assert.DoesNotContain(":confirmada", boton.Classes);

                finalizacion.SetResult();
                await ejecucion.WaitAsync(TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(":exportando", boton.Classes);
                Assert.DoesNotContain(":confirmada", boton.Classes);

                ContentPresenter presentador = Assert.Single(boton.GetVisualDescendants().OfType<ContentPresenter>(),
                    control => control.Name == "PART_ContentPresenter");
                Assert.Contains(Assert.IsType<Transitions>(presentador.Transitions),
                    transicion => transicion is BrushTransition { Property: var propiedad } && propiedad == ContentPresenter.BorderBrushProperty);

                boton.Confirmacion = "pdf";
                hermano.Confirmacion = "pdf";
                Assert.Contains(":confirmada", boton.Classes);
                Assert.Equal("Exportación finalizada", AutomationProperties.GetItemStatus(boton));
                Assert.DoesNotContain(":confirmada", hermano.Classes);

                boton.Confirmacion = string.Empty;
                Assert.DoesNotContain(":confirmada", boton.Classes);
            }
            finally
            {
                finalizacion.TrySetResult();
                ventana.Close();
            }
        });
}
