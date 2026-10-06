using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Desktop.Controls.Wizard;
public sealed partial class StepperWizard
{
    public static readonly StyledProperty<bool> IsVerticalProperty = AvaloniaProperty.Register<StepperWizard, bool>(nameof(IsVertical));
    public bool IsVertical { get => GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }
    private readonly System.Collections.Generic.Dictionary<int, Border> _stepBadges = [];
    private ContentControl? _verticalContent;
    private int _renderedVerticalIndex = -1;

    private void RefreshVerticalSteps()
    {
        var panel = this.FindControl<StackPanel>("VerticalStepsPanel");
        if (panel is null) return;
        if (_verticalContent is not null) _verticalContent.Content = null;
        _verticalContent = null; panel.Children.Clear(); _stepBadges.Clear();
        if (!IsVertical) return;
        Button? activeHeader = null;
        foreach (var header in StepHeaders)
        {
            var row = new StackPanel { Spacing = 0 };
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(16, 14), Command = GoToStepCommand, CommandParameter = header.Index, IsEnabled = header.CanNavigate
            };
            button.Classes.Add("wizard-step");
            Avalonia.Automation.AutomationProperties.SetName(button, header.AccessibleName);
            var badgeText = new TextBlock { Text = header.Badge };
            var circle = new Border { Child = badgeText }; circle.Classes.Add("step-circle");
            if (header.IsCurrent) circle.Classes.Add("current");
            if (header.IsCompleted) circle.Classes.Add("done");
            _stepBadges[header.Index] = circle;
            var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = header.Title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
            title.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextPrimaryColor"));
            text.Children.Add(title);
            var summary = header.IsCompleted && Steps[header.Index] is WizardStep step && !string.IsNullOrWhiteSpace(step.Summary)
                ? step.Summary : header.StatusText;
            var caption = new TextBlock { Text = summary, TextWrapping = TextWrapping.Wrap }; caption.Classes.Add("caption-text"); text.Children.Add(caption);
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
            grid.Children.Add(circle); Grid.SetColumn(text, 1); grid.Children.Add(text); button.Content = grid;
            row.Children.Add(button);
            if (header.IsCurrent)
            {
                activeHeader = button;
                _verticalContent = new ContentControl { Content = Steps[header.Index], HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(16, 0, 16, 16) };
                row.Children.Add(_verticalContent);
            }
            if (header.Index < StepHeaders.Count - 1)
            {
                var line = new Border { Width = 1, Height = 14, Margin = new Thickness(32, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                line.Bind(Border.BackgroundProperty, new DynamicResourceExtension("BorderColor")); row.Children.Add(line);
            }
            panel.Children.Add(row);
        }
        if (_renderedVerticalIndex != CurrentStepIndex && activeHeader is not null)
        {
            var index = CurrentStepIndex;
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsVertical || CurrentStepIndex != index || TopLevel.GetTopLevel(this) is null) return;
                activeHeader.BringIntoView();
                var input = _verticalContent?.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c is TextBox or ComboBox && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
                input?.Focus();
            });
        }
        ActualizarValidacionPasos();
        _renderedVerticalIndex = CurrentStepIndex;
    }
    private void ActualizarValidacionPasos()
    {
        foreach(var par in _stepBadges)
        {
            if(Steps[par.Key] is not WizardStep step || par.Value.Child is not TextBlock text)continue;
            var estado=step.ValidationState;
            par.Value.Classes.Set("invalid",estado=="error");
            par.Value.Classes.Set("done",estado=="valid" || (estado!="error" && par.Key<CurrentStepIndex));
            text.Text=estado=="error" ? "×" : estado=="valid" || par.Key<CurrentStepIndex ? "✓" : (par.Key+1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
