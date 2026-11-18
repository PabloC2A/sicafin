using System.Windows.Input;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Dialogs;

/// <summary>
/// Contenedor genérico de diálogos. Unifica los diálogos de Mifos
/// (form-dialog, confirmation, delete, disable/enable, cancel, error,
/// undo, change-password) en un solo shell con paleta SICAFIN.
/// El cuerpo del formulario entra por <see cref="FormContent"/>.
/// AcceptKind: "primary" (defecto), "danger", "success".
/// </summary>
public sealed partial class FormDialogShell : UserControl
{
    private IAsyncRelayCommand? _observedCommand;
    private bool _attached;
    private TopLevel? _host;

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> SubtitleProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(Subtitle), string.Empty);

    public static readonly StyledProperty<object?> FormContentProperty =
        AvaloniaProperty.Register<FormDialogShell, object?>(nameof(FormContent));

    public static readonly StyledProperty<string> ErrorMessageProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(ErrorMessage), string.Empty);

    public static readonly StyledProperty<bool> IsBusyProperty =
        AvaloniaProperty.Register<FormDialogShell, bool>(nameof(IsBusy), false);

    public static readonly StyledProperty<string> BusyMessageProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(BusyMessage), "Procesando...");

    public static readonly StyledProperty<string> AcceptTextProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(AcceptText), "Aceptar");

    public static readonly StyledProperty<object?> AcceptParameterProperty =
        AvaloniaProperty.Register<FormDialogShell, object?>(nameof(AcceptParameter));

    public static readonly StyledProperty<ICommand?> AcceptCommandProperty =
        AvaloniaProperty.Register<FormDialogShell, ICommand?>(nameof(AcceptCommand));

    public static readonly StyledProperty<string> AcceptKindProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(AcceptKind), "primary");

    public static readonly StyledProperty<string> CancelTextProperty =
        AvaloniaProperty.Register<FormDialogShell, string>(nameof(CancelText), "Cancelar");

    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<FormDialogShell, ICommand?>(nameof(CancelCommand));

    public static readonly StyledProperty<bool> ShowCancelButtonProperty =
        AvaloniaProperty.Register<FormDialogShell, bool>(nameof(ShowCancelButton), true);

    public static readonly StyledProperty<bool> ShowAcceptButtonProperty =
        AvaloniaProperty.Register<FormDialogShell, bool>(nameof(ShowAcceptButton), true);

    public bool ShowAcceptButton
    {
        get => GetValue(ShowAcceptButtonProperty);
        set => SetValue(ShowAcceptButtonProperty, value);
    }

    public static readonly StyledProperty<bool> ShowCloseButtonProperty =
        AvaloniaProperty.Register<FormDialogShell, bool>(nameof(ShowCloseButton), true);

    public bool ShowCloseButton
    {
        get => GetValue(ShowCloseButtonProperty);
        set => SetValue(ShowCloseButtonProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public object? FormContent
    {
        get => GetValue(FormContentProperty);
        set => SetValue(FormContentProperty, value);
    }

    public string ErrorMessage
    {
        get => GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    public string BusyMessage
    {
        get => GetValue(BusyMessageProperty);
        set => SetValue(BusyMessageProperty, value);
    }

    public string AcceptText
    {
        get => GetValue(AcceptTextProperty);
        set => SetValue(AcceptTextProperty, value);
    }

    public object? AcceptParameter
    {
        get => GetValue(AcceptParameterProperty);
        set => SetValue(AcceptParameterProperty, value);
    }

    public ICommand? AcceptCommand
    {
        get => GetValue(AcceptCommandProperty);
        set => SetValue(AcceptCommandProperty, value);
    }

    public string AcceptKind
    {
        get => GetValue(AcceptKindProperty);
        set => SetValue(AcceptKindProperty, value);
    }

    public string CancelText
    {
        get => GetValue(CancelTextProperty);
        set => SetValue(CancelTextProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    public bool ShowCancelButton
    {
        get => GetValue(ShowCancelButtonProperty);
        set => SetValue(ShowCancelButtonProperty, value);
    }

    public FormDialogShell()
    {
        InitializeComponent();
        RefreshVisualState();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AcceptCommandProperty && _attached) ObserveCommand();
        if (change.Property == SubtitleProperty
            || change.Property == ErrorMessageProperty
            || change.Property == IsBusyProperty
            || change.Property == ShowCancelButtonProperty
            || change.Property == ShowAcceptButtonProperty
            || change.Property == AcceptKindProperty)
        {
            RefreshVisualState();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        ObserveCommand();
        _host = TopLevel.GetTopLevel(this);
        if (_host is not null) _host.PropertyChanged += HostChanged;
        UpdateScrollHeight();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_observedCommand is not null) _observedCommand.PropertyChanged -= CommandChanged;
        _observedCommand = null;
        _attached = false;
        if (_host is not null) _host.PropertyChanged -= HostChanged;
        _host = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void HostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty || e.Property == TopLevel.ClientSizeProperty) UpdateScrollHeight();
    }

    private void UpdateScrollHeight()
    {
        // Reserve space for the modal header, title, feedback and actions.
        if (_host is not null && this.FindControl<ScrollViewer>("FormScroll") is { } scroll)
            scroll.MaxHeight = System.Math.Clamp(_host.ClientSize.Height - 280, 80, Classes.Contains("drawer-form") ? double.MaxValue : 520);
    }

    private void ObserveCommand()
    {
        if (_observedCommand is not null) _observedCommand.PropertyChanged -= CommandChanged;
        _observedCommand = AcceptCommand as IAsyncRelayCommand;
        if (_observedCommand is not null) _observedCommand.PropertyChanged += CommandChanged;
        RefreshVisualState();
    }

    private void CommandChanged(object? sender, PropertyChangedEventArgs e) => RefreshVisualState();

    private void RefreshVisualState()
    {
        var processing = IsBusy || (AcceptCommand as IAsyncRelayCommand)?.IsRunning == true;
        var heading = this.FindControl<DialogHeader>("DialogHeading");
        if (heading is not null) heading.IsEnabled = !processing;

        var error = this.FindControl<Border>("ErrorAlert");
        if (error is not null)
        {
            error.IsVisible = !string.IsNullOrWhiteSpace(ErrorMessage);
        }

        var busy = this.FindControl<StackPanel>("BusyRow");
        if (busy is not null)
        {
            busy.IsVisible = processing;
        }

        var cancel = this.FindControl<Button>("CancelButton");
        if (cancel is not null)
        {
            cancel.IsVisible = ShowCancelButton;
            cancel.IsEnabled = !processing;
        }

        var body = this.FindControl<ContentControl>("FormBody");
        if (body is not null) body.IsEnabled = !processing;

        var accept = this.FindControl<Button>("AcceptButton");
        if (accept is not null)
        {
            accept.IsVisible = ShowAcceptButton;
            accept.IsEnabled = !processing;
            var kind = AcceptKind.Trim().ToLowerInvariant() switch
            {
                "danger" => "danger-button",
                "success" => "success-button",
                _ => "primary-button",
            };
            accept.Classes.Clear();
            accept.Classes.Add(kind);
        }
    }
}
