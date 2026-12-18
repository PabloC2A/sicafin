using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista para registrar notas de débito y crédito contables sobre ahorro.</summary>
public sealed partial class PantallaNotasDebitoCredito : UserControl
{
    private PantallaNotasDebitoCreditoViewModel? _modelo;

    public PantallaNotasDebitoCredito() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DataContextChanged += AlCambiarContexto;
        ConectarModelo();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DataContextChanged -= AlCambiarContexto;
        DesconectarModelo();
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarContexto(object? sender, EventArgs e) => ConectarModelo();

    private void ConectarModelo()
    {
        DesconectarModelo();
        _modelo = DataContext as PantallaNotasDebitoCreditoViewModel;
        if (_modelo is not null)
        {
            _modelo.PropertyChanged += AlCambiarModelo;
        }
    }

    private void DesconectarModelo()
    {
        if (_modelo is { } anterior)
        {
            _modelo = null;
            anterior.PropertyChanged -= AlCambiarModelo;
            anterior.AlDesmontarVista();
        }
    }

    private void AlCambiarModelo(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not PantallaNotasDebitoCreditoViewModel modelo
            || e.PropertyName is not (nameof(modelo.MostrarFormularioFlotante) or nameof(modelo.MostrarConfirmacion))
            || modelo.MostrarFormularioFlotante || modelo.MostrarConfirmacion)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(modelo, _modelo) && !modelo.MostrarFormularioFlotante && !modelo.MostrarConfirmacion
                && BotonRegistrarNota is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
            {
                BotonRegistrarNota.Focus();
            }
        }, DispatcherPriority.Loaded);
    }
}
