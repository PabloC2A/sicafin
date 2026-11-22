using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Automation;
using Avalonia.Threading;

namespace SICAFIN.Desktop.Controls.Notificaciones;

/// <summary>
/// Bandeja de notificaciones (equivale a shared/notifications-tray de Mifos).
/// Campana con contador + popup. Pensada para reemplazar el icono estático
/// de campana en <c>Controls/Layout/Header.axaml</c> durante la migración.
/// </summary>
public sealed partial class BandejaNotificaciones : UserControl
{
    public static readonly StyledProperty<ICommand?> AbrirCentroCommandProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, ICommand?>(nameof(AbrirCentroCommand));
    public ICommand? AbrirCentroCommand { get => GetValue(AbrirCentroCommandProperty); set => SetValue(AbrirCentroCommandProperty, value); }

    public static readonly StyledProperty<ICommand?> VerDetalleCommandProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, ICommand?>(nameof(VerDetalleCommand));
    public ICommand? VerDetalleCommand { get => GetValue(VerDetalleCommandProperty); set => SetValue(VerDetalleCommandProperty, value); }
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, string>(nameof(Titulo), "Notificaciones");

    public static readonly StyledProperty<IEnumerable?> NotificacionesProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, IEnumerable?>(nameof(Notificaciones));

    public static readonly StyledProperty<IDataTemplate?> PlantillaNotificacionProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, IDataTemplate?>(nameof(PlantillaNotificacion));

    public static readonly StyledProperty<int> CantidadNoLeidasProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, int>(nameof(CantidadNoLeidas), 0);

    /// <summary>
    /// Comando por aviso (estilo Mifos "Mark as Read"): recibe el item.
    /// Null = la tarjeta oculta su check individual.
    /// </summary>
    public static readonly StyledProperty<ICommand?> MarcarUnaLeidaCommandProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, ICommand?>(nameof(MarcarUnaLeidaCommand));

    public static readonly StyledProperty<string> TituloVacioProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, string>(nameof(TituloVacio), "Sin notificaciones");

    public static readonly StyledProperty<string> MensajeVacioProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, string>(nameof(MensajeVacio), "No tiene notificaciones pendientes.");

    public static readonly StyledProperty<bool> EstaAbiertaProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, bool>(nameof(EstaAbierta), false);

    /// <summary>
    /// Color del icono de campana. Null = hereda del contenedor
    /// (útil sobre barras oscuras pasando un brush claro).
    /// </summary>
    public static readonly StyledProperty<IBrush?> PrimerPlanoIconoProperty =
        AvaloniaProperty.Register<BandejaNotificaciones, IBrush?>(nameof(PrimerPlanoIcono));

    public static readonly StyledProperty<bool> EstaCargandoProperty = AvaloniaProperty.Register<BandejaNotificaciones, bool>(nameof(EstaCargando));
    public static readonly StyledProperty<string> MensajeErrorProperty = AvaloniaProperty.Register<BandejaNotificaciones, string>(nameof(MensajeError), string.Empty);
    public static readonly StyledProperty<ICommand?> ActualizarCommandProperty = AvaloniaProperty.Register<BandejaNotificaciones, ICommand?>(nameof(ActualizarCommand));
    public bool EstaCargando { get => GetValue(EstaCargandoProperty); set => SetValue(EstaCargandoProperty, value); }
    public string MensajeError { get => GetValue(MensajeErrorProperty); set => SetValue(MensajeErrorProperty, value); }
    public ICommand? ActualizarCommand { get => GetValue(ActualizarCommandProperty); set => SetValue(ActualizarCommandProperty, value); }

    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    public IEnumerable? Notificaciones
    {
        get => GetValue(NotificacionesProperty);
        set => SetValue(NotificacionesProperty, value);
    }

    public IDataTemplate? PlantillaNotificacion
    {
        get => GetValue(PlantillaNotificacionProperty);
        set => SetValue(PlantillaNotificacionProperty, value);
    }

    public int CantidadNoLeidas
    {
        get => GetValue(CantidadNoLeidasProperty);
        set => SetValue(CantidadNoLeidasProperty, value);
    }

    public ICommand? MarcarUnaLeidaCommand
    {
        get => GetValue(MarcarUnaLeidaCommandProperty);
        set => SetValue(MarcarUnaLeidaCommandProperty, value);
    }

    public string TituloVacio
    {
        get => GetValue(TituloVacioProperty);
        set => SetValue(TituloVacioProperty, value);
    }

    public string MensajeVacio
    {
        get => GetValue(MensajeVacioProperty);
        set => SetValue(MensajeVacioProperty, value);
    }

    public bool EstaAbierta
    {
        get => GetValue(EstaAbiertaProperty);
        set => SetValue(EstaAbiertaProperty, value);
    }

    public IBrush? PrimerPlanoIcono
    {
        get => GetValue(PrimerPlanoIconoProperty);
        set => SetValue(PrimerPlanoIconoProperty, value);
    }

    private INotifyCollectionChanged? _coleccionObservada;
    private TopLevel? _ventanaObservada;
    private bool _actualizacionPendiente;

    public BandejaNotificaciones()
    {
        InitializeComponent();
        ActualizarContador();
        ActualizarVisibilidadVacio();
        this.FindControl<Border>("TraySurface")!.KeyDown += AlPresionarTeclaEnBandeja;
        this.FindControl<Button>("BellButton")!.KeyDown += AlPresionarTeclaEnBandeja;
        this.FindControl<Button>("CloseTrayButton")!.Click += (_, _) => CerrarYEnfocarCampana();
        this.FindControl<Button>("AbrirCentroButton")!.Click += (_, _) =>
        {
            if (AbrirCentroCommand?.CanExecute(null) != true) return;
            EstaAbierta = false;
            AbrirCentroCommand.Execute(null);
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CantidadNoLeidasProperty)
        {
            ActualizarContador();
            ActualizarContenido();
        }
        else if (change.Property == NotificacionesProperty
            || change.Property == PlantillaNotificacionProperty
            || change.Property == EstaCargandoProperty
            || change.Property == MensajeErrorProperty
            || change.Property == ActualizarCommandProperty
            || change.Property == TituloProperty
            || change.Property == MarcarUnaLeidaCommandProperty
            || change.Property == AbrirCentroCommandProperty
            || change.Property == VerDetalleCommandProperty
            || change.Property == TituloVacioProperty
            || change.Property == MensajeVacioProperty)
        {
            if (change.Property == NotificacionesProperty) ObservarColeccion();
            ActualizarContenido();
        }
        else if (change.Property == EstaAbiertaProperty)
        {
            if (this.FindControl<TextBlock>("SummaryText") is { } resumen)
                AutomationProperties.SetLiveSetting(resumen, AutomationLiveSetting.Off);
            if (EstaAbierta)
            {
                ActualizarContenido();
                if (this.FindControl<TextBlock>("SummaryText") is { } abierto)
                    AutomationProperties.SetLiveSetting(abierto, AutomationLiveSetting.Polite);
            }
        }
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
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
        if (e.Property == TopLevel.ClientSizeProperty && EstaAbierta) ActualizarContenido();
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
        _coleccionObservada = Notificaciones as INotifyCollectionChanged;
        if (_coleccionObservada is not null) _coleccionObservada.CollectionChanged += AlCambiarColeccion;
    }

    private void AlCambiarColeccion(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess()) ProgramarActualizacion();
        else Dispatcher.UIThread.Post(ProgramarActualizacion);
    }

    private void ProgramarActualizacion()
    {
        if (!EstaAbierta || _actualizacionPendiente) return;
        _actualizacionPendiente = true;
        Dispatcher.UIThread.Post(() =>
        {
            _actualizacionPendiente = false;
            if (EstaAbierta) ActualizarContenido();
        }, DispatcherPriority.Render);
    }

    private void AlPulsarCampana(object? sender, RoutedEventArgs e)
    {
        EstaAbierta = !EstaAbierta;
        if (EstaAbierta)
            Dispatcher.UIThread.Post(() => { if (EstaAbierta) this.FindControl<Button>("AbrirCentroButton")?.Focus(); }, DispatcherPriority.Input);
    }

    private void CerrarYEnfocarCampana()
    {
        EstaAbierta = false;
        Dispatcher.UIThread.Post(() => this.FindControl<Button>("BellButton")?.Focus(), DispatcherPriority.Input);
    }

    private void AlPresionarTeclaEnBandeja(object? sender, KeyEventArgs e)
    {
        if (!EstaAbierta || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return;
        CerrarYEnfocarCampana();
        e.Handled = true;
    }

    private void ActualizarContador()
    {
        var badge = this.FindControl<Border>("CountBadge");
        var text = this.FindControl<TextBlock>("CountText");
        if (badge is null || text is null)
        {
            return;
        }

        badge.IsVisible = CantidadNoLeidas > 0;
        text.Text = CantidadNoLeidas > 9 ? "9+" : CantidadNoLeidas.ToString(CultureInfo.InvariantCulture);
        if (this.FindControl<Button>("BellButton") is { } campana)
            Avalonia.Automation.AutomationProperties.SetName(campana, CantidadNoLeidas == 1
                ? "Notificaciones, 1 aviso pendiente" : $"Notificaciones, {CantidadNoLeidas} avisos pendientes");
    }

    private void ActualizarVisibilidadVacio()
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is not null)
        {
            empty.IsVisible = !Colecciones.TieneElementos(Notificaciones);
        }
    }

    /// <summary>
    /// Puebla el contenido del popup en código: vive en otro root visual y
    /// ningún binding interno alcanzaría al tray. Se invoca al abrir y ante
    /// cualquier cambio de datos o textos.
    /// </summary>
    private void ActualizarContenido()
    {
        AjustarGeometriaPopup();
        var visibles = ListarVisibles();
        ActualizarEncabezado(visibles.Count);
        PoblarElementos(visibles);
        ActualizarEstadoVacio(visibles.Count);
    }

    private void AjustarGeometriaPopup()
    {
        if (this.FindControl<Border>("TraySurface") is not { } superficie) return;
        var ventana = TopLevel.GetTopLevel(this);
        (superficie.Width, superficie.MaxHeight) = GeometriaBandeja.Dimensionar(
            ventana?.ClientSize.Width ?? 484, ventana?.ClientSize.Height ?? 780);
        if (ventana is not null && this.FindControl<Button>("BellButton") is { } campana
            && campana.TranslatePoint(new Point(campana.Bounds.Width, campana.Bounds.Height), ventana) is { } borde
            && this.FindControl<Popup>("TrayPopup") is { } popup)
        {
            // Alinea el borde derecho al disparador y corrige desbordes dentro de la ventana.
            popup.HorizontalOffset = GeometriaBandeja.AlinearBordeDerecho(
                ventana.ClientSize.Width, superficie.Width, borde.X);
        }
    }

    private void ActualizarEncabezado(int total)
    {
        if (this.FindControl<StackPanel>("LoadingPanel") is { } cargando) cargando.IsVisible = EstaCargando;
        if (this.FindControl<Border>("ErrorPanel") is { } errorPanel) errorPanel.IsVisible = !string.IsNullOrWhiteSpace(MensajeError);
        if (this.FindControl<TextBlock>("ErrorText") is { } errorTexto) errorTexto.Text = MensajeError;
        if (this.FindControl<Button>("RefreshButton") is { } actualizar)
        {
            actualizar.Command = ActualizarCommand;
            actualizar.IsVisible = ActualizarCommand is not null;
            actualizar.IsEnabled = !EstaCargando;
        }
        if (this.FindControl<TextBlock>("TitleText") is { } titulo) titulo.Text = Titulo;
        if (this.FindControl<Button>("AbrirCentroButton") is { } centro)
            centro.IsEnabled = AbrirCentroCommand?.CanExecute(null) == true;
        if (this.FindControl<TextBlock>("SummaryText") is { } resumen)
            resumen.Text = ObtenerTextoResumen(total);

    }

    private string ObtenerTextoResumen(int total)
    {
        if (EstaCargando) return "Consultando avisos de las sucursales…";
        if (!string.IsNullOrWhiteSpace(MensajeError)) return MensajeError;
        return total == 1 ? "1 aviso pendiente" : $"{total} avisos pendientes";
    }

    private void PoblarElementos(List<object?> visibles)
    {
        var panel = this.FindControl<StackPanel>("ItemsPanel");
        if (panel is null) return;

        // Al leer un aviso su tarjeta desaparece. Devuelve el foco a un control estable del popup.
        if (EstaAbierta && panel.IsKeyboardFocusWithin)
            (this.FindControl<Button>("AbrirCentroButton") is { IsEnabled: true } centro
                ? centro : this.FindControl<Button>("CloseTrayButton"))?.Focus();
        panel.Children.Clear();
        DateOnly? ultimaFecha = null;
        foreach (var item in visibles.Take(CompactasVisibles))
        {
            if (item is null) continue;
            panel.Children.Add(CrearControlElemento(item, panel, ref ultimaFecha));
        }
    }

    private Control CrearControlElemento(object item, StackPanel panel, ref DateOnly? ultimaFecha)
    {
        try
        {
            if (item is SICAFIN.Application.Notificaciones.NotificacionDto dto)
            {
                AgregarEncabezadoFechaSiCambia(panel, dto.Fecha, ref ultimaFecha);
                return CrearTarjetaNotificacion(dto);
            }

            var visual = PlantillaNotificacion?.Build(item) as Control
                ?? new TextBlock { Text = "No se pudo mostrar este aviso. Actualice la bandeja.", TextWrapping = TextWrapping.Wrap };
            visual.DataContext ??= item;
            return visual;
        }
        catch (Exception)
        {
            System.Diagnostics.Trace.TraceWarning("[BandejaNotificaciones] No se pudo presentar un aviso.");
            return new TextBlock { Text = "No se pudo mostrar este aviso. Actualice la bandeja.", TextWrapping = TextWrapping.Wrap };
        }
    }

    private static void AgregarEncabezadoFechaSiCambia(StackPanel panel, DateOnly fecha, ref DateOnly? ultimaFecha)
    {
        if (ultimaFecha == fecha) return;
        var encabezado = new TextBlock { Text = fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Margin = new Thickness(4, 8, 0, 4) };
        encabezado.Classes.Add("micro-header");
        panel.Children.Add(encabezado);
        ultimaFecha = fecha;
    }

    private NotificacionCard CrearTarjetaNotificacion(SICAFIN.Application.Notificaciones.NotificacionDto dto)
    {
        var tarjeta = new NotificacionCard();
        var subtitulo = string.IsNullOrWhiteSpace(dto.SucursalNombre) ? string.Empty : $"Agencia: {dto.SucursalNombre}";
        tarjeta.Configurar(dto.Tipo, dto.Mensaje, subtitulo, MarcarUnaLeidaCommand is not null && !EstaCargando, compacta: true);
        tarjeta.AlMarcarLeida = () =>
        {
            if (MarcarUnaLeidaCommand?.CanExecute(dto) != false) MarcarUnaLeidaCommand?.Execute(dto);
        };

        if (VerDetalleCommand is not null && !EstaCargando)
        {
            tarjeta.ConfigurarDestino("Ver detalle", () =>
            {
                if (VerDetalleCommand?.CanExecute(dto) != true) return;
                EstaAbierta = false;
                VerDetalleCommand.Execute(dto);
            });
        }
        return tarjeta;
    }

    private void ActualizarEstadoVacio(int total)
    {
        var empty = this.FindControl<Controls.Primitives.EmptyState>("EmptyPanel");
        if (empty is null) return;
        empty.Title = TituloVacio;
        empty.Message = MensajeVacio;
        empty.IsVisible = total == 0 && !EstaCargando && string.IsNullOrWhiteSpace(MensajeError);
    }

    private List<object?> ListarVisibles()
    {
        var lista = new List<object?>();
        if (Notificaciones is null)
        {
            return lista;
        }

        foreach (var item in Notificaciones)
        {
            lista.Add(item);
        }

        if (lista.All(item => item is SICAFIN.Application.Notificaciones.NotificacionDto))
            return lista.OrderByDescending(item => ((SICAFIN.Application.Notificaciones.NotificacionDto)item!).Fecha).ToList();
        return lista;
    }

    private const int CompactasVisibles = 4;


}
