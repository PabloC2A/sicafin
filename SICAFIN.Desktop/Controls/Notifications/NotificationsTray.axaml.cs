using System.Collections;
using System.Collections.Specialized;
using Avalonia.Threading;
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

    /// <summary>
    /// Comando por aviso (estilo Mifos "Mark as Read"): recibe el item.
    /// Null = la tarjeta oculta su check individual.
    /// </summary>
    public static readonly StyledProperty<ICommand?> MarkOneReadCommandProperty =
        AvaloniaProperty.Register<NotificationsTray, ICommand?>(nameof(MarkOneReadCommand));

    public static readonly StyledProperty<ICommand?> OpenNotificationCommandProperty =
        AvaloniaProperty.Register<NotificationsTray, ICommand?>(nameof(OpenNotificationCommand));
    public ICommand? OpenNotificationCommand { get => GetValue(OpenNotificationCommandProperty); set => SetValue(OpenNotificationCommandProperty, value); }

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

    public static readonly StyledProperty<bool> IsLoadingProperty = AvaloniaProperty.Register<NotificationsTray, bool>(nameof(IsLoading));
    public static readonly StyledProperty<string> ErrorMessageProperty = AvaloniaProperty.Register<NotificationsTray, string>(nameof(ErrorMessage), string.Empty);
    public static readonly StyledProperty<ICommand?> RefreshCommandProperty = AvaloniaProperty.Register<NotificationsTray, ICommand?>(nameof(RefreshCommand));
    public bool IsLoading { get => GetValue(IsLoadingProperty); set => SetValue(IsLoadingProperty, value); }
    public string ErrorMessage { get => GetValue(ErrorMessageProperty); set => SetValue(ErrorMessageProperty, value); }
    public ICommand? RefreshCommand { get => GetValue(RefreshCommandProperty); set => SetValue(RefreshCommandProperty, value); }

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

    public ICommand? MarkOneReadCommand
    {
        get => GetValue(MarkOneReadCommandProperty);
        set => SetValue(MarkOneReadCommandProperty, value);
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

    private INotifyCollectionChanged? _coleccionObservada;
    private TopLevel? _ventanaObservada;

    public NotificationsTray()
    {
        InitializeComponent();
        UpdateBadge();
        UpdateEmptyVisibility();
        this.FindControl<Border>("TraySurface")!.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape) { IsOpen = false; e.Handled = true; }
        };
        this.FindControl<Button>("CloseTrayButton")!.Click += (_, _) => IsOpen = false;
        this.FindControl<ComboBox>("FiltroTipo")!.SelectionChanged += (_, _) =>
        {
            _verTodas = false;
            ActualizarContenido();
        };
        foreach (var nombre in new[] { "FiltroDesde", "FiltroHasta" })
            if (this.FindControl<CalendarDatePicker>(nombre) is { } selector)
                selector.PropertyChanged += (_, cambio) =>
                {
                    if (cambio.Property == CalendarDatePicker.SelectedDateProperty) ActualizarContenido();
                };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UnreadCountProperty)
        {
            UpdateBadge();
            ActualizarContenido();
        }
        else if (change.Property == NotificationsProperty
            || change.Property == NotificationTemplateProperty
            || change.Property == IsLoadingProperty
            || change.Property == ErrorMessageProperty
            || change.Property == RefreshCommandProperty
            || change.Property == TitleProperty
            || change.Property == MarkAllReadCommandProperty
            || change.Property == MarkOneReadCommandProperty
            || change.Property == OpenNotificationCommandProperty
            || change.Property == MarkAllReadTextProperty
            || change.Property == ShowMarkAllReadProperty
            || change.Property == EmptyTitleProperty
            || change.Property == EmptyMessageProperty)
        {
            if (change.Property == NotificationsProperty) ObservarColeccion();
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


        var limpiar = this.FindControl<Button>("LimpiarFiltrosButton");
        if (limpiar is not null)
        {
            limpiar.Click -= AlLimpiarFiltros;
            limpiar.Click += AlLimpiarFiltros;
        }

        ActualizarContenido();
    }

    private void AlVerTodas(object? sender, RoutedEventArgs e)
    {
        _verTodas = !_verTodas;
        ActualizarContenido();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ObservarColeccion();
        _ventanaObservada = TopLevel.GetTopLevel(this);
        if (_ventanaObservada is not null) _ventanaObservada.PropertyChanged += AlCambiarVentana;
    }

    private void AlCambiarVentana(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty && IsOpen) ActualizarContenido();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged -= AlCambiarColeccion;
        _coleccionObservada = null;
        if (_ventanaObservada is not null) _ventanaObservada.PropertyChanged -= AlCambiarVentana;
        _ventanaObservada = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void ObservarColeccion()
    {
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged -= AlCambiarColeccion;
        _coleccionObservada = Notifications as INotifyCollectionChanged;
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged += AlCambiarColeccion;
    }

    private void AlCambiarColeccion(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) ActualizarContenido();
        else Dispatcher.UIThread.Post(ActualizarContenido);
    }

    private void AlLimpiarFiltros(object? sender, RoutedEventArgs e)
    {
        var desde = this.FindControl<CalendarDatePicker>("FiltroDesde");
        if (desde is not null)
        {
            desde.SelectedDate = null;
        }

        var hasta = this.FindControl<CalendarDatePicker>("FiltroHasta");
        if (hasta is not null)
        {
            hasta.SelectedDate = null;
        }

        if (this.FindControl<ComboBox>("FiltroTipo") is { } tipo) tipo.SelectedIndex = 0;
        _verTodas = false;
        ActualizarContenido();
    }

    private bool PasaFiltroTipo(string tipo) => (this.FindControl<ComboBox>("FiltroTipo")?.SelectedIndex ?? 0) switch
    {
        1 => tipo == "CreditoPorAprobar",
        2 => tipo == "CuotaVencida",
        3 => tipo is "TurnoSinCerrar" or "CierrePendiente",
        4 => tipo is not ("CreditoPorAprobar" or "CuotaVencida" or "TurnoSinCerrar" or "CierrePendiente"),
        _ => true
    };

    private bool HayFiltros() => HayFiltroFechas() || this.FindControl<ComboBox>("FiltroTipo")?.SelectedIndex > 0;

    private bool PasaFiltroFechas(DateOnly fecha)
    {
        var desde = this.FindControl<CalendarDatePicker>("FiltroDesde")?.SelectedDate;
        if (desde.HasValue && DateOnly.FromDateTime(desde.Value.Date) > fecha)
        {
            return false;
        }

        var hasta = this.FindControl<CalendarDatePicker>("FiltroHasta")?.SelectedDate;
        if (hasta.HasValue && DateOnly.FromDateTime(hasta.Value.Date) < fecha)
        {
            return false;
        }

        return true;
    }

    private bool HayFiltroFechas()
    {
        var desde = this.FindControl<CalendarDatePicker>("FiltroDesde")?.SelectedDate;
        var hasta = this.FindControl<CalendarDatePicker>("FiltroHasta")?.SelectedDate;
        return desde.HasValue || hasta.HasValue;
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
        if (this.FindControl<Border>("TraySurface") is { } superficie)
        {
            var ventana = TopLevel.GetTopLevel(this);
            superficie.Width = Math.Min(460, Math.Max(120, (ventana?.ClientSize.Width ?? 484) - 24));
            superficie.MaxHeight = Math.Max(120, (ventana?.ClientSize.Height ?? 780) - 112);
            if (ventana is not null && this.FindControl<Button>("BellButton") is { } campana
                && campana.TranslatePoint(new Point(campana.Bounds.Width, campana.Bounds.Height), ventana) is { } borde
                && this.FindControl<Popup>("TrayPopup") is { } popup)
            {
                // Alinea el borde derecho al disparador y corrige desbordes dentro de la ventana.
                var derecha = Math.Min(ventana.ClientSize.Width - 12, Math.Max(superficie.Width + 12, borde.X));
                popup.HorizontalOffset = derecha - borde.X;
            }
        }
        var desde = this.FindControl<CalendarDatePicker>("FiltroDesde")?.SelectedDate;
        var hasta = this.FindControl<CalendarDatePicker>("FiltroHasta")?.SelectedDate;
        var rangoInvalido = desde.HasValue && hasta.HasValue && desde.Value.Date > hasta.Value.Date;
        if (this.FindControl<Button>("LimpiarFiltrosButton") is { } limpiar) limpiar.IsEnabled = HayFiltros();
        if (this.FindControl<Expander>("FechasExpander") is { } fechas) fechas.Header = HayFiltroFechas() ? "Fechas · filtro activo" : "Fechas";
        if (this.FindControl<TextBlock>("FilterErrorText") is { } error) error.IsVisible = rangoInvalido;
        if (this.FindControl<StackPanel>("LoadingPanel") is { } cargando) cargando.IsVisible = IsLoading;
        if (this.FindControl<Border>("ErrorPanel") is { } errorPanel) errorPanel.IsVisible = !string.IsNullOrWhiteSpace(ErrorMessage);
        if (this.FindControl<TextBlock>("ErrorText") is { } errorTexto) errorTexto.Text = ErrorMessage;
        if (this.FindControl<Button>("RefreshButton") is { } actualizar)
        {
            actualizar.Command = RefreshCommand;
            actualizar.IsVisible = RefreshCommand is not null;
            actualizar.IsEnabled = !IsLoading;
        }
        var titulo = this.FindControl<TextBlock>("TitleText");
        if (titulo is not null)
        {
            titulo.Text = Title;
        }

        var marcar = this.FindControl<Button>("MarkAllButton");
        if (marcar is not null)
        {
            ToolTip.SetTip(marcar, MarkAllReadText);
            marcar.IsEnabled = UnreadCount > 0 && !IsLoading;
            marcar.Command = MarkAllReadCommand;
            marcar.IsVisible = ShowMarkAllRead && MarkAllReadCommand is not null;
        }

        var total = ContarNotificaciones();
        if (this.FindControl<TextBlock>("SummaryText") is { } resumen)
            resumen.Text = IsLoading ? "Consultando avisos de la sucursal…"
                : !string.IsNullOrWhiteSpace(ErrorMessage) ? "La lista no se pudo actualizar"
                : HayFiltros() ? $"{total} de {UnreadCount} avisos pendientes" : total == 1 ? "1 aviso pendiente" : $"{total} avisos pendientes";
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
            var visibles = ListarVisibles();
            DateOnly? ultimaFecha = null;
            foreach (var item in visibles.Take(_verTodas ? visibles.Count : CompactasVisibles))
            {
                if (item is null)
                {
                    continue;
                }

                Control visual;
                try
                {
                    if (item is SICAFIN.Application.Notificaciones.NotificacionDto dto)
                    {
                        if (ultimaFecha != dto.Fecha)
                        {
                            var encabezado = new TextBlock { Text = dto.Fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Margin = new Thickness(4, 8, 0, 4) };
                            encabezado.Classes.Add("micro-header");
                            panel.Children.Add(encabezado);
                            ultimaFecha = dto.Fecha;
                        }
                        var tarjeta = new NotificacionCard();
                        tarjeta.Configurar(dto.Tipo, dto.Mensaje, string.Empty, MarkOneReadCommand is not null && !IsLoading);
                        tarjeta.AlMarcarLeida = () =>
                        {
                            if (MarkOneReadCommand?.CanExecute(dto) != false)
                            {
                                MarkOneReadCommand?.Execute(dto);
                            }
                        };
                        var accion = dto.Tipo switch
                        {
                            "CreditoPorAprobar" => "Revisar solicitud →",
                            "CuotaVencida" => "Ver crédito y cuotas →",
                            "TurnoSinCerrar" => "Ver turno →",
                            _ => null
                        };
                        if (accion is not null && dto.ReferenciaId is { } referencia && referencia != Guid.Empty
                            && OpenNotificationCommand is not null && !IsLoading)
                            tarjeta.ConfigurarDestino(accion, () =>
                            {
                                if (OpenNotificationCommand?.CanExecute(dto) == true) OpenNotificationCommand.Execute(dto);
                            });
                        visual = tarjeta;
                    }
                    else
                    {
                        visual = NotificationTemplate?.Build(item) as Control
                            ?? new TextBlock { Text = item.ToString() };
                        visual.DataContext ??= item;
                    }
                }
                catch
                {
                    visual = new TextBlock { Text = item?.ToString() };
                }

                panel.Children.Add(visual);
            }
        }

        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.Title = HayFiltros() ? "Sin coincidencias" : EmptyTitle;
            empty.Message = total == 0 && HayFiltros()
                ? "No hay avisos con los filtros elegidos. Puede limpiarlos para ver los pendientes."
                : EmptyMessage;
            empty.IsVisible = total == 0 && !IsLoading && string.IsNullOrWhiteSpace(ErrorMessage);
        }
    }

    private System.Collections.Generic.List<object?> ListarVisibles()
    {
        var lista = new System.Collections.Generic.List<object?>();
        if (Notifications is null)
        {
            return lista;
        }

        foreach (var item in Notifications)
        {
            if (item is SICAFIN.Application.Notificaciones.NotificacionDto dto
                && (!PasaFiltroFechas(dto.Fecha) || !PasaFiltroTipo(dto.Tipo)))
            {
                continue;
            }

            lista.Add(item);
        }

        if (lista.All(item => item is SICAFIN.Application.Notificaciones.NotificacionDto))
            return lista.OrderByDescending(item => ((SICAFIN.Application.Notificaciones.NotificacionDto)item!).Fecha).ToList();
        return lista;
    }

    private const int CompactasVisibles = 4;

    private bool _verTodas;

    private int ContarNotificaciones() => ListarVisibles().Count;
}
