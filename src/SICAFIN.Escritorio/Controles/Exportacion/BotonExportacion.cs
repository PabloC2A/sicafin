using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio.Controles.Exportacion;

/// <summary>Botón reutilizable que comunica exportación activa y éxito confirmado sin bloquear la interfaz.</summary>
public sealed class BotonExportacion : Button
{
    private IAsyncRelayCommand? _comando;
    private bool _adjunto;

    public static readonly StyledProperty<string> ClaveProperty =
        AvaloniaProperty.Register<BotonExportacion, string>(nameof(Clave), string.Empty);
    public static readonly StyledProperty<string> ConfirmacionProperty =
        AvaloniaProperty.Register<BotonExportacion, string>(nameof(Confirmacion), string.Empty);

    public string Clave
    {
        get => GetValue(ClaveProperty);
        set => SetValue(ClaveProperty, value);
    }

    public string Confirmacion
    {
        get => GetValue(ConfirmacionProperty);
        set => SetValue(ConfirmacionProperty, value);
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Button);

    public BotonExportacion()
    {
        Classes.Add("boton-exportacion");
        Transitions = [new DoubleTransition
        {
            Property = OpacityProperty,
            Duration = TimeSpan.FromMilliseconds(180),
            Easing = new SineEaseInOut()
        }];
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CommandProperty && _adjunto)
        {
            ConectarComando(change.GetNewValue<ICommand?>() as IAsyncRelayCommand);
        }

        if (change.Property == ClaveProperty || change.Property == ConfirmacionProperty)
        {
            ActualizarConfirmacion();
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _adjunto = true;
        ConectarComando(Command as IAsyncRelayCommand);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _adjunto = false;
        ConectarComando(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void ConectarComando(IAsyncRelayCommand? comando)
    {
        if (_comando is not null)
        {
            _comando.PropertyChanged -= AlCambiarComando;
        }

        _comando = comando;
        if (_comando is not null)
        {
            _comando.PropertyChanged += AlCambiarComando;
        }

        ActualizarActividad();
    }

    private void AlCambiarComando(object? sender, PropertyChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _comando) && e.PropertyName is null or nameof(IAsyncRelayCommand.IsRunning))
        {
            ActualizarActividad();
        }
    }

    private void ActualizarActividad()
    {
        var exportando = _comando?.IsRunning == true;
        PseudoClasses.Set(":exportando", exportando);
        SetCurrentValue(OpacityProperty, exportando ? 0.72 : 1);
    }

    private void ActualizarConfirmacion()
    {
        var confirmada = !string.IsNullOrEmpty(Clave) && string.Equals(Clave, Confirmacion, StringComparison.Ordinal);
        PseudoClasses.Set(":confirmada", confirmada);
        AutomationProperties.SetItemStatus(this, confirmada ? "Exportación finalizada" : string.Empty);
    }
}
