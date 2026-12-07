using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Contrato opcional para formularios que prefieren presentación en panel lateral.</summary>
public interface IDialogoLateral
{
    /// <summary>Indica si el formulario se presenta anclado al borde derecho.</summary>
    bool UsarPanelLateral { get; }
}

/// <summary>
/// Superficie reutilizable para diálogos centrados o paneles laterales dentro de un velo modal.
/// </summary>
public sealed class SuperficieModal : Border, IDisposable
{
    private readonly DispatcherTimer _temporizador;
    private readonly Stopwatch _transcurrido = new();
    private TaskCompletionSource? _finalizacion;
    private object? _presentacion;
    private bool _lateral;
    private bool _liberado;

    internal Task AnimacionEntrada { get; private set; } = Task.CompletedTask;

    /// <summary>Inicializa la superficie modal con animación suave para paneles laterales.</summary>
    public SuperficieModal()
    {
        _temporizador = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _temporizador.Tick += AvanzarEntrada;
    }

    /// <summary>Configura geometría centrada o lateral según el espacio disponible.</summary>
    public void Configurar(bool lateral, Size disponible, double anchoDialogo = 640, object? presentacion = null)
    {
        if (_liberado)
        {
            return;
        }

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

        ReiniciarPresentacion();
        _presentacion = presentacion;
        _lateral = lateral;

        if (lateral && presentacion is not null)
        {
            Opacity = 0;
            _finalizacion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            AnimacionEntrada = _finalizacion.Task;
            _transcurrido.Restart();
            _temporizador.Start();
        }
    }

    /// <summary>Detiene la animación y restablece el estado de presentación.</summary>
    public void ReiniciarPresentacion()
    {
        FinalizarEntrada();
        _presentacion = null;
        _lateral = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_liberado)
        {
            return;
        }

        _liberado = true;
        ReiniciarPresentacion();
        _temporizador.Tick -= AvanzarEntrada;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ReiniciarPresentacion();
        base.OnDetachedFromVisualTree(e);
    }

    private void AvanzarEntrada(object? sender, EventArgs e)
    {
        var progreso = Math.Clamp(_transcurrido.Elapsed.TotalMilliseconds / 160, 0, 1);
        Opacity = 1 - Math.Pow(1 - progreso, 3);
        if (progreso >= 1)
        {
            FinalizarEntrada();
        }
    }

    private void FinalizarEntrada()
    {
        _temporizador.Stop();
        _transcurrido.Reset();
        Opacity = 1;
        _finalizacion?.TrySetResult();
        _finalizacion = null;
    }
}
