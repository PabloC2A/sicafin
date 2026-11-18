using System.Linq;
using System;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>Recorrido informativo: no ejecuta operaciones ni cambia datos.</summary>
public sealed partial class SetupGuide : Grid
{
    private readonly Canvas shade = new() { Background = Brushes.Transparent };
    private readonly Border card = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(24) };
    private readonly StackPanel content = new() { Spacing = 16 };
    private readonly StackPanel footer = new();
    private string? guideRoute;
    private string? guideId;
    private SICAFIN.Desktop.Services.GuideProgressService? Progress => (DataContext as Shell.MainShellViewModel)?.GuideProgress;
    private static string StepKey(GuideStep item) => (item.Route ?? "Header") + "|" + (item.Anchor ?? item.Target);
    private int step = -1;
    private Control? previousFocus;
    private Control? target;
    private bool positioningPending;

    public SetupGuide()
    {
        // El control se crea antes de que el binding de AsistenteAbierto reciba
        // su primer valor. Mantenerlo transparente evita mostrar durante un
        // fotograma el overlay y la tarjeta todavía sin medir ni posicionar.
        IsVisible = false;
        Opacity = 0;
        IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        card.Bind(Border.BackgroundProperty, new DynamicResourceExtension("SurfaceColor"));
        card.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("BorderColor"));
        card.BorderThickness = new Thickness(1);
        var body = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), RowSpacing = 16 };
        body.Children.Add(new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Grid.SetRow(footer, 1); body.Children.Add(footer);
        card.Child = body;
        Children.Add(shade);
        Children.Add(card);
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            ResolveTarget();
            Position();
        }, DispatcherPriority.Loaded);
        card.SizeChanged += (_, _) => Position();
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape) { SetCurrentValue(IsVisibleProperty, false); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private ScrollViewer? pageScroll;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        pageScroll = this.GetVisualAncestors().OfType<Shell.MainShellView>()
            .FirstOrDefault()?.FindControl<ScrollViewer>("PageScroll");
        if (pageScroll is not null) pageScroll.ScrollChanged += PageScrollChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (pageScroll is not null) pageScroll.ScrollChanged -= PageScrollChanged;
        pageScroll = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void PageScrollChanged(object? sender, ScrollChangedEventArgs e) => Position();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsVisibleProperty || card is null) return;
        if (IsVisible)
        {
            Opacity = 0;
            IsHitTestVisible = false;
            previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
            step = -1;
            guideRoute = null;
            Dispatcher.UIThread.Post(Render, DispatcherPriority.Loaded);
        }
        else
        {
            Opacity = 0;
            IsHitTestVisible = false;
            var restore = previousFocus;
            previousFocus = null;
            Dispatcher.UIThread.Post(() =>
            {
                if (restore is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }) return;
                restore.BringIntoView();
                restore.Focus();
            }, DispatcherPriority.Loaded);
        }
    }

    private static TextBlock Text(string text, int size = 16)
    {
        var result = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        result.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextPrimaryColor"));
        return result;
    }

    private static Button Action(string text, Action action, bool primary = false)
    {
        var button = new Button { Content = text };
        button.Classes.Add(primary ? "primary-button" : "secondary-button");
        button.Click += (_, _) => action();
        return button;
    }

    private void Render()
    {
        if (!IsVisible) return;
        positioningPending = true;
        card.MaxHeight = Math.Max(0, Bounds.Height - 32);
        content.Children.Clear();
        footer.Children.Clear();
        target = null;

        var title = Text(step < 0 ? "Bienvenido a SICAFIN" : steps[step].Target, 24);
        title.FontWeight = FontWeight.SemiBold;
        title.TextAlignment = TextAlignment.Center;
        content.Children.Add(title);
        content.Spacing = step < 0 ? 24 : 16;
        card.Padding = new Thickness(step < 0 ? 32 : 24);

        MenuFlyout? restartMenu = null;
        if (step < 0)
        {
            restartMenu = RenderMenuInicio(title);
        }
        else if (!RenderPasoActual())
        {
            return;
        }

        if (Progress?.Warning is { } warning) content.Children.Add(Text(warning, 14));
        footer.Children.Add(ConstruirAcciones(restartMenu));
        ProgramarPosicionamientoYFoco();
    }

    private MenuFlyout? RenderMenuInicio(TextBlock title)
    {
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.TextAlignment = TextAlignment.Center;
        title.FontSize = 28;
        var introduction = Text("Siga las guías para conocer SICAFIN y configurar su institución.");
        introduction.TextAlignment = TextAlignment.Center;
        introduction.Margin = new Thickness(0, 8, 0, 8);
        content.Children.Add(introduction);

        var vm = DataContext as Shell.MainShellViewModel;
        var groups = new[]
        {
            (Id: "main", Title: "Pantalla principal", Description: "Menús, búsqueda y preferencias", Steps: mainSteps),
            (Id: "organization", Title: "Organización", Description: "Sucursales y personal", Steps: organizationSteps),
            (Id: "system", Title: "Sistema", Description: "Usuarios, roles y configuración", Steps: systemSteps),
            (Id: "accounting", Title: "Contabilidad", Description: "Cuentas, diario, balances y períodos", Steps: accountingSteps),
            (Id: "products", Title: "Productos", Description: "Créditos, ahorros, aportes y cargos", Steps: productSteps)
        };
        var options = new AdaptiveFieldsGrid { MaxColumns = 3, ColumnSpacing = 14, RowSpacing = 14 };
        var reset = new MenuFlyout();
        int visited = 0, total = 0;

        foreach (var group in groups)
        {
            var available = group.Steps.Where(s => s.Route is null || vm?.PuedeAbrirGuia(s.Route) == true).ToArray();
            var saved = Progress?.Get(group.Id);
            var viewed = available.Count(s => saved?.Visited.Contains(StepKey(s)) == true);
            total += available.Length;
            visited += viewed;
            var completed = available.Length > 0 && viewed == available.Length && saved?.Finished == true;
            options.Children.Add(CrearBotonGrupo(group.Id, group.Title, group.Description, available, viewed, completed));
            if (saved is not null)
            {
                var entry = new MenuItem { Header = group.Title };
                entry.Click += (_, _) => { Progress?.Reset(group.Id); Render(); };
                reset.Items.Add(entry);
            }
        }

        content.Children.Add(options);
        var percentage = total == 0 ? 0 : (int)Math.Round(100d * visited / total);
        content.Children.Add(Text($"Progreso del recorrido: {percentage}%", 14));
        content.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = percentage, Height = 4 });
        var note = Text("El avance se guarda por usuario en este equipo. Completar una guía no modifica la configuración.", 13);
        note.TextAlignment = TextAlignment.Center;
        content.Children.Add(note);
        return reset.Items.Count > 0 ? reset : null;
    }

    private Button CrearBotonGrupo(string id, string title, string description, GuideStep[] available, int viewed, bool completed)
    {
        var button = Action(title + (completed ? " ✓" : ""), () => Start(id, available), true);
        button.Tag = id;
        button.IsEnabled = available.Length > 0;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.MinHeight = 54;
        var estado = available.Length == 0 ? "Sin acceso"
            : completed ? "Repasar guía"
            : viewed > 0 ? $"Retomar · {viewed} de {available.Length} pasos vistos"
            : "Comenzar guía";
        ToolTip.SetTip(button, $"{description} · {estado}");
        return button;
    }

    private bool RenderPasoActual()
    {
        var vm = DataContext as Shell.MainShellViewModel;
        if (steps[step].Route is { } route && route != guideRoute)
        {
            if (vm?.PuedeAbrirGuia(route) != true)
            {
                step = -1;
                Render();
                return false;
            }
            vm.NavigateToCommand.Execute(route);
            guideRoute = route;
        }
        if (guideId is not null) Progress?.Visit(guideId, StepKey(steps[step]));
        content.Children.Add(Text($"Paso {step + 1} de {steps.Length}", 14));
        var description = Text(steps[step].Description);
        description.TextAlignment = TextAlignment.Center;
        content.Children.Add(description);
        return true;
    }

    private WrapPanel ConstruirAcciones(MenuFlyout? restartMenu)
    {
        var actions = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (restartMenu is not null)
        {
            var resetButton = Action("Reiniciar una guía", () => { });
            resetButton.Flyout = restartMenu;
            actions.Children.Add(resetButton);
        }
        actions.Children.Add(Action("Salir", () => SetCurrentValue(IsVisibleProperty, false)));
        if (step >= 0)
        {
            actions.Children.Add(Action("Atrás", () => { step--; Render(); }));
            actions.Children.Add(Action(step == steps.Length - 1 ? "Finalizar" : "Siguiente →", AvanzarOFormalizar, true));
        }
        foreach (var button in actions.Children) button.Margin = new Thickness(0, 0, 8, 8);
        return actions;
    }

    private void AvanzarOFormalizar()
    {
        if (step == steps.Length - 1)
        {
            if (guideId is not null) Progress?.Finish(guideId);
            step = -1;
        }
        else
        {
            step++;
        }
        Render();
    }

    private void ProgramarPosicionamientoYFoco()
    {
        Dispatcher.UIThread.Post(() =>
        {
            ResolveTarget();
            positioningPending = false;
            Position();
            Opacity = 1;
            IsHitTestVisible = true;
            var buttons = (step < 0 ? content : footer).GetVisualDescendants().OfType<Button>();
            (step < 0 ? buttons.FirstOrDefault() : buttons.LastOrDefault())?.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void Start(string id, GuideStep[] selected)
    {
        if (selected.Length == 0) return;
        steps = selected;
        guideId = id;
        var saved = Progress?.Get(id);
        var resume = saved is null ? -1 : Array.FindIndex(selected, s => StepKey(s) == saved.LastStep);
        var completed = saved?.Finished == true && selected.All(s => saved.Visited.Contains(StepKey(s)));
        step = !completed && resume >= 0 ? resume : 0;
        guideRoute = null;
        Render();
    }

    private void ResolveTarget()
    {
        target = null;
        if (step < 0) return;
        var root = this.GetVisualAncestors().OfType<Shell.MainShellView>().FirstOrDefault();
        Control? scope = steps[step].Route is null
            ? root?.GetVisualDescendants().OfType<Header>().FirstOrDefault()
            : root?.FindControl<ContentControl>("PageContent");
        target = scope?.GetVisualDescendants().OfType<Control>().FirstOrDefault(c =>
            steps[step].Anchor is { } anchor ? c.Name == anchor : c is Button && AutomationProperties.GetName(c) == steps[step].Target);
        if (steps[step].Anchor == "GuideProductsBreadcrumb")
            target = scope?.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == "Ir a Productos");
        // Resolve by meaning: a page introduction points to its title and a
        // search step points to the input, never the first unrelated button.
        if (target is PageHeader header)
            target = header.FindControl<TextBlock>("TitleText") ?? target;
        else if (steps[step].Anchor is "GuideFilter" or "GuideRoleSearch" or "GuidePermissionSearch")
            target = target?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(c => c.IsEffectivelyVisible) ?? target;
        else if (steps[step].Anchor == "GuideSections")
        {
            var pageHeader = scope?.GetVisualDescendants().OfType<PageHeader>().FirstOrDefault();
            target = pageHeader?.FindControl<TextBlock>("TitleText") ?? target;
        }
        target?.BringIntoView();
    }

}
