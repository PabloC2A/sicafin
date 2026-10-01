using System.Collections;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace SICAFIN.Desktop.Controls.Notifications;

/// <summary>
/// Bandeja de notificaciones (equivale a shared/notifications-tray de Mifos).
/// Campana con contador + popup. Pensada para reemplazar el icono estático
/// de campana en <c>Controls/Layout/Header.axaml</c> durante la migración.
/// Si <see cref="MarkReadOnClose"/> es true, ejecuta
/// <see cref="MarkAllReadCommand"/> al cerrar el popup (como menuClosed de Mifos).
/// </summary>
public sealed partial class NotificationsTray : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<NotificationsTray, string>(nameof(Title), "Notificaciones");

    public static readonly StyledProperty<IEnumerable?> NotificationsProperty =
        AvaloniaProperty.Register<NotificationsTray, IEnumerable?>(nameof(Notifications));

    public static readonly StyledProperty<IDataTemplate?> NotificationTemplateProperty =
        AvaloniaProperty.Register<NotificationsTray, IDataTemplate?>(nameof(NotificationTemplate));

    public static readonly StyledProperty<int> UnreadCountProperty =
        AvaloniaProperty.Register<NotificationsTray, int>(nameof(UnreadCount), 0);

    public static readonly StyledProperty<ICommand?> MarkAllReadCommandProperty =
        AvaloniaProperty.Register<NotificationsTray, ICommand?>(nameof(MarkAllReadCommand));

    public static readonly StyledProperty<string> MarkAllReadTextProperty =
        AvaloniaProperty.Register<NotificationsTray, string>(nameof(MarkAllReadText), "Marcar leídas");

    public static readonly StyledProperty<bool> ShowMarkAllReadProperty =
        AvaloniaProperty.Register<NotificationsTray, bool>(nameof(ShowMarkAllRead), true);

    public static readonly StyledProperty<string> EmptyTitleProperty =
        AvaloniaProperty.Register<NotificationsTray, string>(nameof(EmptyTitle), "Sin notificaciones");

    public static readonly StyledProperty<string> EmptyMessageProperty =
        AvaloniaProperty.Register<NotificationsTray, string>(nameof(EmptyMessage), "No tiene notificaciones pendientes.");

    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<NotificationsTray, bool>(nameof(IsOpen), false);

    public static readonly StyledProperty<bool> MarkReadOnCloseProperty =
        AvaloniaProperty.Register<NotificationsTray, bool>(nameof(MarkReadOnClose), false);

    /// <summary>
    /// Color del icono de campana. Null = hereda del contenedor
    /// (útil sobre barras oscuras pasando un brush claro).
    /// </summary>
    public static readonly StyledProperty<IBrush?> IconForegroundProperty =
        AvaloniaProperty.Register<NotificationsTray, IBrush?>(nameof(IconForeground));

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public IEnumerable? Notifications
    {
        get => GetValue(NotificationsProperty);
        set => SetValue(NotificationsProperty, value);
    }

    public IDataTemplate? NotificationTemplate
    {
        get => GetValue(NotificationTemplateProperty);
        set => SetValue(NotificationTemplateProperty, value);
    }

    public int UnreadCount
    {
        get => GetValue(UnreadCountProperty);
        set => SetValue(UnreadCountProperty, value);
    }

    public ICommand? MarkAllReadCommand
    {
        get => GetValue(MarkAllReadCommandProperty);
        set => SetValue(MarkAllReadCommandProperty, value);
    }

    public string MarkAllReadText
    {
        get => GetValue(MarkAllReadTextProperty);
        set => SetValue(MarkAllReadTextProperty, value);
    }

    public bool ShowMarkAllRead
    {
        get => GetValue(ShowMarkAllReadProperty);
        set => SetValue(ShowMarkAllReadProperty, value);
    }

    public string EmptyTitle
    {
        get => GetValue(EmptyTitleProperty);
        set => SetValue(EmptyTitleProperty, value);
    }

    public string EmptyMessage
    {
        get => GetValue(EmptyMessageProperty);
        set => SetValue(EmptyMessageProperty, value);
    }

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public bool MarkReadOnClose
    {
        get => GetValue(MarkReadOnCloseProperty);
        set => SetValue(MarkReadOnCloseProperty, value);
    }

    public IBrush? IconForeground
    {
        get => GetValue(IconForegroundProperty);
        set => SetValue(IconForegroundProperty, value);
    }

    public NotificationsTray()
    {
        InitializeComponent();
        UpdateBadge();
        UpdateEmptyVisibility();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UnreadCountProperty)
        {
            UpdateBadge();
        }
        else if (change.Property == NotificationsProperty
            || change.Property == NotificationTemplateProperty
            || change.Property == TitleProperty
            || change.Property == MarkAllReadCommandProperty
            || change.Property == MarkAllReadTextProperty
            || change.Property == ShowMarkAllReadProperty
            || change.Property == EmptyTitleProperty
            || change.Property == EmptyMessageProperty)
        {
            ActualizarContenido();
        }
        else if (change.Property == IsOpenProperty && IsOpen)
        {
            ActualizarContenido();
        }
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        var popup = this.FindControl<Popup>("TrayPopup");
        if (popup is not null)
        {
            popup.Closed -= OnPopupClosed;
            popup.Closed += OnPopupClosed;
        }

        var verTodas = this.FindControl<Button>("VerTodasButton");
        if (verTodas is not null)
        {
            verTodas.Click -= AlVerTodas;
            verTodas.Click += AlVerTodas;
        }

        ActualizarContenido();
    }

    private void AlVerTodas(object? sender, RoutedEventArgs e)
    {
        _verTodas = !_verTodas;
        ActualizarContenido();
    }

    private void OnBellClick(object? sender, RoutedEventArgs e)
    {
        IsOpen = !IsOpen;
    }

    private void OnPopupClosed(object? sender, System.EventArgs e)
    {
        if (MarkReadOnClose && MarkAllReadCommand?.CanExecute(null) == true)
        {
            MarkAllReadCommand.Execute(null);
        }
    }

    private void UpdateBadge()
    {
        var badge = this.FindControl<Border>("CountBadge");
        var text = this.FindControl<TextBlock>("CountText");
        if (badge is null || text is null)
        {
            return;
        }

        badge.IsVisible = UnreadCount > 0;
        text.Text = UnreadCount > 9 ? "9+" : UnreadCount.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateEmptyVisibility()
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = !Colecciones.TieneElementos(Notifications);
        }
    }

    /// <summary>
    /// Puebla el contenido del popup en código: vive en otro root visual y
    /// ningún binding interno alcanzaría al tray. Se invoca al abrir y ante
    /// cualquier cambio de datos o textos.
    /// </summary>
    private void ActualizarContenido()
    {
        var titulo = this.FindControl<TextBlock>("TitleText");
        if (titulo is not null)
        {
            titulo.Text = Title;
        }

        var marcar = this.FindControl<Button>("MarkAllButton");
        if (marcar is not null)
        {
            marcar.Content = MarkAllReadText;
            marcar.Command = MarkAllReadCommand;
            marcar.IsVisible = ShowMarkAllRead;
        }

        var total = ContarNotificaciones();
        var verTodas = this.FindControl<Button>("VerTodasButton");
        if (verTodas is not null)
        {
            verTodas.IsVisible = total > CompactasVisibles;
            verTodas.Content = _verTodas ? "Ver menos" : $"Ver todas ({total})";
        }

        var panel = this.FindControl<StackPanel>("ItemsPanel");
        if (panel is not null)
        {
            panel.Children.Clear();
            if (Notifications is not null)
            {
                var visibles = _verTodas
                    ? Notifications.Cast<object?>().ToList()
                    : Notifications.Cast<object?>().Take(CompactasVisibles).ToList();
                foreach (var item in visibles)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    Control visual;
                    try
                    {
                        visual = NotificationTemplate?.Build(item) as Control
                            ?? new TextBlock { Text = item.ToString() };
                        // Build() no fija DataContext fuera de un ItemsControl.
                        visual.DataContext ??= item;
                    }
                    catch
                    {
                        visual = new TextBlock { Text = item.ToString() };
                    }

                    panel.Children.Add(visual);
                }
            }
        }

        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.Title = EmptyTitle;
            empty.Message = EmptyMessage;
            empty.IsVisible = total == 0;
        }
    }

    private const int CompactasVisibles = 4;

    private bool _verTodas;

    private int ContarNotificaciones()
    {
        if (Notifications is null)
        {
            return 0;
        }

        var total = 0;
        foreach (var _ in Notifications)
        {
            total++;
        }

        return total;
    }
}
