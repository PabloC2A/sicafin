using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Layout;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>
/// Superficie reutilizable para diálogos centrados o paneles laterales dentro de un velo modal.
/// </summary>
public sealed class SuperficieModal : Border
{
    private object? _presentacion;
    private bool _lateral;

    /// <summary>Inicializa la superficie modal con transición nativa de opacidad sin temporizadores manuales.</summary>
    public SuperficieModal()
    {
        Transitions =
        [
            new DoubleTransition
            {
                Property = OpacityProperty,
                Duration = TimeSpan.FromMilliseconds(160),
                Easing = new CubicEaseOut(),
            },
        ];
    }

    /// <summary>Configura geometría centrada o lateral según el espacio disponible.</summary>
    public void Configurar(bool lateral, Size disponible, double anchoDialogo = 640, object? presentacion = null)
    {
        HorizontalAlignment = lateral ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        VerticalAlignment = lateral ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        Margin = lateral ? new Thickness(0) : new Thickness(24);
        CornerRadius = lateral ? new CornerRadius(16, 0, 0, 16) : new CornerRadius(16);

        var ancho = double.IsFinite(disponible.Width) ? Math.Max(0, disponible.Width) : 0;
        var alto = double.IsFinite(disponible.Height) ? Math.Max(0, disponible.Height) : 0;
        Width = Math.Max(0, Math.Min(lateral ? 560 : anchoDialogo, ancho - (lateral ? 0 : 48)));
        MaxHeight = Math.Max(0, alto - (lateral ? 0 : 48));

        if (ReferenceEquals(_presentacion, presentacion) && _lateral == lateral)
        {
            return;
        }

        _presentacion = presentacion;
        _lateral = lateral;
        Opacity = 1;
    }

    /// <summary>Restablece el estado de presentación al ocultarse el velo modal.</summary>
    public void ReiniciarPresentacion()
    {
        _presentacion = null;
        _lateral = false;
        Opacity = 1;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ReiniciarPresentacion();
        base.OnDetachedFromVisualTree(e);
    }
}
