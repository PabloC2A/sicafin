using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Panel lateral para versionar el manual de crédito.</summary>
public sealed partial class PanelVersionarManualCredito : UserControl
{
    private PantallaManualCreditoViewModel? _modelo;

    public PanelVersionarManualCredito() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DataContextChanged += AlCambiarContexto;
        Conectar();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DataContextChanged -= AlCambiarContexto;
        Desconectar();
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarContexto(object? sender, EventArgs e) => Conectar();

    private void Conectar()
    {
        var modelo = (DataContext as FormularioVersionarManualCredito)?.Pantalla;
        if (ReferenceEquals(_modelo, modelo))
        {
            return;
        }

        Desconectar();
        _modelo = modelo;
        modelo?.ConectarArchivos(
            SelectorArchivosAvalonia.CrearPara(this, "Seleccione el archivo del manual"),
            SelectorArchivosAvalonia.CrearGuardadorPara(this, "Guardar archivo"));
    }

    private void Desconectar()
    {
        _modelo?.ElegirArchivoManualCommand.Cancel();
        _modelo?.ConectarArchivos(static (_, _) => Task.CompletedTask, static (_, _, _) => Task.FromResult(false));
        _modelo = null;
    }
}
