using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.Views.Dialogs;

namespace SICAFIN.Desktop.Shell;

public sealed partial class MainShellView : UserControl
{
    private IInputElement? _previousFocus;

    public MainShellView()
    {
        InitializeComponent();
        this.FindControl<Grid>("ModalOverlay")!.PropertyChanged += ModalChanged;
        this.FindControl<ContentControl>("PageContent")!.PropertyChanged += PageContentChanged;
    }

    private void PageContentChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ContentControl.ContentProperty) return;
        // Only a change of screen resets scrolling; modals and refreshes retain position.
        Dispatcher.UIThread.Post(() =>
            this.FindControl<ScrollViewer>("PageScroll")!.Offset = default,
            DispatcherPriority.Loaded);
    }

    private void ModalChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is not Grid overlay) return;
        if (e.Property == BoundsProperty)
        {
            this.FindControl<Border>("ModalSurface")!.MaxHeight = System.Math.Max(0, overlay.Bounds.Height - 48);
            return;
        }
        if (e.Property != IsVisibleProperty) return;
        if (overlay.IsVisible)
        {
            _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() =>
            {
                if (!overlay.IsVisible) return;
                var confirmation = overlay.GetVisualDescendants().OfType<ConfirmationDialogView>().FirstOrDefault();
                Control? target = confirmation?.FindControl<Button>("CancelButton");
                target ??= overlay.GetVisualDescendants().OfType<Control>().FirstOrDefault(c =>
                    c is TextBox or ComboBox or CalendarDatePicker or NumericUpDown
                    && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.Focusable
                    && c is not TextBox { IsReadOnly: true }
                    && c is not NumericUpDown { IsReadOnly: true });
                target ??= overlay.GetVisualDescendants().OfType<Button>().FirstOrDefault(b =>
                    b.IsEffectivelyVisible && b.IsEffectivelyEnabled);
                target?.Focus();
            }, DispatcherPriority.Loaded);
        }
        else
        {
            if (_previousFocus is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } previous)
                previous.Focus();
            _previousFocus = null;
        }
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
