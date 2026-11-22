using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Views.Dialogs;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Controls.Forms;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellView : UserControl
{
    private IInputElement? _previousFocus;
    private bool _navegacionPorTeclado;

    public MainShellView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnGlobalShortcut, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnActividadOperador, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnActividadOperador, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        ActualThemeVariantChanged += (_, _) => (DataContext as MainShellViewModel)?.RefreshThemeColors();
        this.FindControl<Grid>("ModalOverlay")!.PropertyChanged += ModalChanged;
        this.FindControl<ContentControl>("ModalContent")!.PropertyChanged += ModalContentChanged;
        this.FindControl<ContentControl>("PageContent")!.PropertyChanged += PageContentChanged;
        this.FindControl<Grid>("SessionLockOverlay")!.PropertyChanged += BloqueoSesionChanged;
        this.FindControl<Border>("NuevoAvisoSurface")!.PropertyChanged += (_, e) =>
        {
            if (e.Sender is Border toast && DataContext is MainShellViewModel shell &&
                (e.Property == IsPointerOverProperty || e.Property == IsKeyboardFocusWithinProperty || e.Property == IsVisibleProperty))
                shell.ToastAvisoEnUso = toast.IsVisible && (toast.IsPointerOver || toast.IsKeyboardFocusWithin);
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // Parent bounds can grow after the overlay was arranged with its previous size.
        if (change.Property == BoundsProperty && this.FindControl<Grid>("ModalOverlay") is { IsVisible: true })
            UpdateModalSize();
    }

    private void OnActividadOperador(object? sender, RoutedEventArgs e)
    {
        _navegacionPorTeclado = false;
        (DataContext as MainShellViewModel)?.RegistrarActividadOperador();
    }

    private void BloqueoSesionChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty || sender is not Grid { IsVisible: true }) return;
        Dispatcher.UIThread.Post(
            () => this.FindControl<PasswordField>("SessionUnlockPassword")?.FocusInput(),
            DispatcherPriority.Loaded);
    }

    private void PageContentChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ContentControl.ContentProperty || sender is not ContentControl pagina) return;
        var contenido = pagina.Content;
        var moverFoco = _navegacionPorTeclado;
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(pagina.Content, contenido)) return;
            this.FindControl<ScrollViewer>("PageScroll")!.Offset = default;
            if (contenido is null || DataContext is not MainShellViewModel
                { SesionBloqueada: false, IsModalOpen: false, AsistenteAbierto: false }) return;
            var actual = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (moverFoco && _navegacionPorTeclado)
                pagina.Focus(NavigationMethod.Tab);
            else if (e.OldValue is null && actual is null or TopLevel)
                pagina.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void ModalChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not Grid overlay) return;
        if (e.Property == BoundsProperty)
        {
            UpdateModalSize();
            return;
        }
        if (e.Property != IsVisibleProperty) return;
        if (overlay.IsVisible)
        {
            _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            UpdateModalSize();
            Dispatcher.UIThread.Post(FocusModal, DispatcherPriority.Loaded);
        }
        else
        {
            this.FindControl<DrawerSurface>("ModalSurface")!.ResetPresentation();
            if (_previousFocus is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } previous)
                previous.Focus();
            _previousFocus = null;
        }
    }

    private void ModalContentChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ContentControl.ContentProperty) return;
        UpdateModalSize();
        Dispatcher.UIThread.Post(FocusModal, DispatcherPriority.Loaded);
    }

    private void FocusModal()
    {
        var overlay = this.FindControl<Grid>("ModalOverlay")!;
        if (!overlay.IsVisible) return;
        UpdateModalSize();
        var confirmation = overlay.GetVisualDescendants().OfType<ConfirmationDialogView>().FirstOrDefault();
        Control? target = confirmation?.FindControl<Button>("CancelButton");
        target ??= overlay.GetVisualDescendants().OfType<Control>().FirstOrDefault(c =>
            c is TextBox or ComboBox or CalendarDatePicker or NumericUpDown or RadioButton
            && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.Focusable
            && c is not TextBox { IsReadOnly: true }
            && c is not NumericUpDown { IsReadOnly: true });
        target ??= overlay.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled);
        target?.Focus();
    }

    private void UpdateModalSize()
    {
        var overlay = this.FindControl<Grid>("ModalOverlay")!;
        var surface = this.FindControl<DrawerSurface>("ModalSurface")!;
        var preferred = overlay.GetVisualDescendants().OfType<SocioSelectorDialogView>().Any() ? 760
            : overlay.GetVisualDescendants().OfType<ConfirmationDialogView>().Any() ? 480
            : overlay.GetVisualDescendants().OfType<BusquedaGlobalView>().Any() ? 680 : 640;
        if (overlay.GetVisualDescendants().OfType<AparienciaDialogView>().Any()) preferred = 520;
        var presentation = (DataContext as MainShellViewModel)?.CurrentModalViewModel;
        surface.Configure(presentation is IDrawerDialog { UseDrawer: true }, Bounds.Size, preferred, presentation);
        var results = overlay.GetVisualDescendants().OfType<ListBox>().FirstOrDefault(c => c.Name == "SocioResults");
        if (results is not null) results.MaxHeight = System.Math.Clamp(overlay.Bounds.Height - 300, 80, 300);
        foreach (var scroll in overlay.GetVisualDescendants().OfType<ScrollViewer>())
        {
            if (scroll.Name == "MessageScroll") scroll.MaxHeight = System.Math.Clamp(overlay.Bounds.Height - 240, 60, 360);
            if (scroll.Name == "SearchResultsScroll") scroll.MaxHeight = System.Math.Clamp(overlay.Bounds.Height - 280, 60, 300);
        }
    }

    private void OnGlobalShortcut(object? sender, KeyEventArgs e)
    {
        _navegacionPorTeclado = true;
        (DataContext as MainShellViewModel)?.RegistrarActividadOperador();
        if (DataContext is MainShellViewModel { SesionBloqueada: true }) return;
        // El campo de fecha puede conservar el foco al abrir el calendario.
        // En ese caso el popup no recibe Escape: cerrarlo antes del modal o los atajos.
        if (!e.Handled && e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            var calendar = this.GetVisualDescendants().OfType<CalendarDatePicker>()
                .FirstOrDefault(c => c.IsEffectivelyVisible && c.IsDropDownOpen);
            if (calendar is not null)
            {
                calendar.IsDropDownOpen = false;
                calendar.GetVisualDescendants().OfType<TextBox>()
                    .FirstOrDefault(t => t.Name == "PART_TextBox")?.Focus();
                e.Handled = true;
                return;
            }
        }
        if (DataContext is MainShellViewModel { AsistenteAbierto: true } guideVm)
        {
            if (e.Key == Key.Escape) { guideVm.AsistenteAbierto = false; e.Handled = true; }
            return;
        }
        if (AdvanceTextField(e)) { e.Handled = true; return; }
        if (e.Handled || DataContext is not MainShellViewModel vm || vm.IsModalOpen || vm.IsBusy) return;
        if (this.GetVisualDescendants().OfType<ComboBox>().Any(c => c.IsDropDownOpen)
            || this.GetVisualDescendants().OfType<CalendarDatePicker>().Any(c => c.IsDropDownOpen)) return;
        var action = vm.AtajosTeclado?.Resolver(e);
        if (action is not null && vm.ExecuteShortcut(action)) e.Handled = true;
    }

    private bool AdvanceTextField(KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || e.Handled
            || DataContext is not MainShellViewModel { AtajosTeclado.EnterAvanza: true } vm || vm.IsBusy) return false;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is not TextBox input || input.AcceptsReturn || (input.PasswordChar is { } password && password != '\0')
            || input.Name?.Contains("Search", System.StringComparison.OrdinalIgnoreCase) == true
            || input.PlaceholderText?.Contains("busca", System.StringComparison.OrdinalIgnoreCase) == true
            || input.KeyBindings.Any(b => b.Gesture?.Key == Key.Enter)
            || input.GetVisualAncestors().Any(c => c is SocioSelectorDialogView or BusquedaGlobalView or AtajosTecladoDialogView or SICAFIN.Desktop.Controls.Forms.PasswordField or NumericUpDown or CalendarDatePicker)) return false;
        // Reutiliza la navegación Tab del framework: respeta orden, controles deshabilitados y ciclo del modal.
        var tab = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Tab, KeyModifiers = KeyModifiers.None };
        input.RaiseEvent(tab);
        return !ReferenceEquals(TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement(), input);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (AdvanceTextField(e)) { e.Handled = true; return; }
        var overlay = this.FindControl<Grid>("ModalOverlay")!;
        if (e.Handled || e.Key != Key.Escape || !overlay.IsVisible) return;
        // Escape pertenece primero a calendarios y desplegables abiertos.
        if (overlay.GetVisualDescendants().OfType<CalendarDatePicker>().Any(c => c.IsDropDownOpen)
            || overlay.GetVisualDescendants().OfType<ComboBox>().Any(c => c.IsDropDownOpen)) return;
        var close = overlay.GetVisualDescendants().OfType<DialogHeader>().FirstOrDefault()?.FindControl<Button>("CloseButton");
        if (close is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && close.Command?.CanExecute(close.CommandParameter) == true)
        {
            close.Command.Execute(close.CommandParameter);
            e.Handled = true;
        }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
