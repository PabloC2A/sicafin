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
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.ViewModels.Socios;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>Recorrido informativo: no ejecuta operaciones ni cambia datos.</summary>
public sealed partial class SetupGuide : Grid
{
    private readonly Canvas shade = new() { Background = Brushes.Transparent };
    private readonly Border card = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(24) };
    private readonly StackPanel heading = new() { Spacing = 4 };
    private readonly StackPanel content = new() { Spacing = 16 };
    private readonly StackPanel footer = new();
    private readonly TextBlock aviso = Text(string.Empty, 14);
    private string? guideId;
    private string? selectedModule;
    private const string RecorridoCompleto = "full";
    private static readonly Lazy<GuideGroup[]> Catalogo = new(ObtenerGrupos);
    private sealed record GuideGroup(string Id, string Section, string Title, string Description, GuideStep[] Steps);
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
        AutomationProperties.SetLiveSetting(aviso, AutomationLiveSetting.Polite);
        card.Bind(Border.BackgroundProperty, new DynamicResourceExtension("SurfaceColor"));
        card.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("BorderColor"));
        card.BorderThickness = new Thickness(1);
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 16 };
        body.Children.Add(heading);
        var scroll = new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scroll, 1); body.Children.Add(scroll);
        Grid.SetRow(footer, 2); body.Children.Add(footer);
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
            Dispatcher.UIThread.Post(AbrirGuia, DispatcherPriority.Loaded);
        }
        else
        {
            Opacity = 0;
            IsHitTestVisible = false;
            var restore = previousFocus;
            previousFocus = null;
            Dispatcher.UIThread.Post(() =>
            {
                if (IsVisible || DataContext is Shell.MainShellViewModel { SesionBloqueada: true }) return;
                if (restore is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
                {
                    restore.BringIntoView();
                    restore.Focus();
                }
                else
                {
                    this.GetVisualAncestors().OfType<Shell.MainShellView>().FirstOrDefault()
                        ?.FindControl<ContentControl>("PageContent")?.Focus();
                }
            }, DispatcherPriority.Loaded);
        }
    }

    private void AbrirGuia()
    {
        if (!IsVisible) return;
        if (DataContext is Shell.MainShellViewModel vm && vm.TomarAperturaContextual()
            && vm.RutaGuiaActual is { } ruta)
        {
            var seleccion = PasosDePantalla(ruta);
            if (seleccion.Length > 0)
            {
                Start(null, seleccion);
                return;
            }
        }
        Render();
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
        AutomationProperties.SetName(button, text);
        button.Classes.Add(primary ? "primary-button" : "secondary-button");
        button.Click += (_, _) => action();
        return button;
    }

    private void Render()
    {
        if (!IsVisible) return;
        positioningPending = true;
        card.MaxHeight = Math.Max(0, Bounds.Height - 32);
        heading.Children.Clear();
        content.Children.Clear();
        footer.Children.Clear();
        target = null;

        var title = Text(step < 0 ? "Asistente de SICAFIN" : steps[step].Target, 24);
        title.FontWeight = FontWeight.SemiBold;
        heading.Children.Add(title);
        content.Spacing = step < 0 ? 16 : 12;
        card.Padding = new Thickness(24);

        MenuFlyout? restartMenu = null;
        if (step < 0)
        {
            restartMenu = RenderMenuInicio();
        }
        else if (!RenderPasoActual())
        {
            return;
        }

        ActualizarAviso();
        content.Children.Add(aviso);
        footer.Children.Add(ConstruirAcciones(restartMenu));
        ProgramarPosicionamientoYFoco();
    }

    private MenuFlyout? RenderMenuInicio()
    {
        heading.Children.Add(SecondaryText("Consulte la pantalla actual o elija una guía por módulo."));

        var vm = DataContext as Shell.MainShellViewModel;
        var reset = new MenuFlyout();
        int visited = 0, total = 0;

        var availableGroups = Catalogo.Value.Select(g => g with { Steps = PasosDisponibles(g.Steps) })
            .Where(g => g.Steps.Length > 0).ToArray();
        var allSteps = availableGroups.SelectMany(g => g.Steps).DistinctBy(StepKey).ToArray();
        var rutaActual = vm?.RutaGuiaActual;
        var tieneGuiaActual = rutaActual is not null && PasosDePantalla(rutaActual).Length > 0;
        var shortcuts = new AdaptiveFieldsGrid { MaxColumns = 3, MinColumnWidth = 190, ColumnSpacing = 10, RowSpacing = 10 };
        if (tieneGuiaActual)
            shortcuts.Children.Add(Action("Guía de esta pantalla", () =>
            {
                if (vm?.RutaGuiaActual == rutaActual && rutaActual is not null)
                    Start(null, PasosDePantalla(rutaActual));
            }, true));
        if (allSteps.Length > 0)
        {
            var guardado = Progress?.Get(RecorridoCompleto);
            var vistos = allSteps.Count(s => guardado?.Visited.Contains(StepKey(s)) == true);
            var nombre = vistos > 0 && vistos < allSteps.Length ? $"Retomar recorrido completo · {vistos} de {allSteps.Length}" : "Recorrido completo";
            shortcuts.Children.Add(Action(nombre, () => Start(RecorridoCompleto, allSteps)));
            if (guardado is not null) AgregarReinicio(reset, RecorridoCompleto, "Recorrido completo");
        }

        var caja = availableGroups.FirstOrDefault(g => g.Id == "caja");
        if (caja is not null)
            shortcuts.Children.Add(Action("Preparar y operar una caja", () => Start(caja.Id, caja.Steps)));
        foreach (var shortcut in shortcuts.Children.OfType<Button>())
        {
            var label = (string)shortcut.Content!;
            shortcut.Content = new TextBlock { Text = label, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
            shortcut.HorizontalAlignment = HorizontalAlignment.Stretch;
            shortcut.VerticalAlignment = VerticalAlignment.Stretch;
            shortcut.HorizontalContentAlignment = HorizontalAlignment.Center;
            shortcut.MinHeight = 44;
        }
        if (shortcuts.Children.Count > 0) content.Children.Add(shortcuts);
        if (tieneGuiaActual && allSteps.Length > 0)
            content.Children.Add(SecondaryText("Guarde los cambios pendientes antes de iniciar un recorrido que cambie de pantalla."));

        var sections = new TabControl { TabStripPlacement = Dock.Left };
        AutomationProperties.SetName(sections, "Módulos de ayuda");
        foreach (var section in availableGroups.GroupBy(g => g.Section))
        {
            var options = new AdaptiveFieldsGrid
            {
                MaxColumns = 2, CollapseWidth = 475, ColumnSpacing = 12, RowSpacing = 10,
                Margin = new Thickness(16, 0, 0, 0)
            };
            foreach (var group in section)
            {
                var saved = Progress?.Get(group.Id);
                var viewed = group.Steps.Count(s => saved?.Visited.Contains(StepKey(s)) == true);
                total += group.Steps.Length;
                visited += viewed;
                var completed = group.Steps.Length > 0 && viewed == group.Steps.Length && saved?.Finished == true;
                options.Children.Add(CrearBotonGrupo(group.Id, group.Title, group.Description, group.Steps, viewed, completed));
                if (saved is not null) AgregarReinicio(reset, group.Id, group.Title);
            }
            var categoria = new TabItem { Header = section.Key, Content = options };
            categoria.Classes.Add("guide-module");
            AutomationProperties.SetName(categoria, section.Key);
            sections.Items.Add(categoria);
        }
        if (sections.Items.Count > 0)
        {
            var modulesTitle = Text("Guías por módulo");
            modulesTitle.FontWeight = FontWeight.SemiBold;
            content.Children.Add(modulesTitle);
            sections.SelectedItem = sections.Items.OfType<TabItem>().FirstOrDefault(t => Equals(t.Header, selectedModule))
                ?? sections.Items[0];
            sections.SelectionChanged += (_, _) => selectedModule = (sections.SelectedItem as TabItem)?.Header as string;
            content.Children.Add(sections);
        }
        if (total > 0)
        {
            var percentage = (int)Math.Round(100d * visited / total);
            var progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = percentage, Height = 4 };
            AutomationProperties.SetName(progress, "Progreso de las guías");
            var estado = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            estado.Children.Add(Text($"Progreso de las guías · {percentage} %", 14));
            estado.Children.Add(progress);
            estado.Children.Add(SecondaryText("El avance se guarda por usuario en este equipo."));
            var preferencias = new AdaptiveFieldsGrid { CollapseWidth = 510, ColumnSpacing = 16, RowSpacing = 12 };
            preferencias.Children.Add(estado);
            if (vm is not null)
            {
                var sugerencias = new ToggleSwitch
                {
                    OnContent = "Activadas", OffContent = "Desactivadas",
                    IsChecked = vm.SugerenciasGuiaActivas
                };
                AutomationProperties.SetName(sugerencias, "Sugerencias de pantalla");
                sugerencias.Click += (_, _) =>
                {
                    vm.ConfigurarSugerenciasGuia(sugerencias.IsChecked == true);
                    sugerencias.IsChecked = vm.SugerenciasGuiaActivas;
                    ActualizarAviso();
                };
                preferencias.Children.Add(new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 4,
                    Children = { SecondaryText("Sugerencias de pantalla"), sugerencias }
                });
            }
            content.Children.Add(preferencias);
        }
        return reset.Items.Count > 0 ? reset : null;
    }

    private void ActualizarAviso()
    {
        aviso.Text = Progress?.Warning;
        aviso.IsVisible = !string.IsNullOrWhiteSpace(aviso.Text);
    }

    private static TextBlock SecondaryText(string text)
    {
        var label = new TextBlock { Text = text, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        label.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextSecondaryColor"));
        return label;
    }

    private void AgregarReinicio(MenuFlyout reset, string id, string titulo)
    {
        var boton = new MenuItem { Header = titulo };
        boton.Click += (_, _) => { Progress?.Reset(id); Render(); };
        reset.Items.Add(boton);
    }

    private static GuideGroup[] ObtenerGrupos() =>
    [
        new("main", "Inicio", "Pantalla principal", "Menús, búsqueda y preferencias", mainSteps),
        new("socios", "Institución", "Socios", "Buscar socios y consultar su ficha", sociosSteps),
        new("credit", "Institución", "Créditos", "Gestión de créditos", creditSteps),
        new("captacion", "Institución", "Ahorros y aportes", "Productos y cuentas", captacionSteps),
        new("caja", "Institución", "Caja", "Operaciones de caja", cajaSteps),
        new("accounting", "Contabilidad", "Contabilidad", "Cuentas, diario, balances y períodos", accountingSteps),
        new("accountingExtra", "Contabilidad", "Cierres y resúmenes", "Historial de cierres por agencia y resúmenes por año", accountingExtraSteps),
        new("reports", "Reportes", "Reportes", "Consultas y reportes", reportSteps),
        new("organization", "Administración", "Organización", "Sucursales y personal", organizationSteps),
        new("system", "Administración", "Sistema", "Usuarios, roles y configuración", systemSteps),
        new("products", "Administración", "Productos", "Créditos, ahorros, aportes y cargos", productSteps),
        new("administrationExtra", "Administración", "Configuración y respaldos", "Parámetros institucionales, servicios y respaldos", administrationExtraSteps)
    ];

    private GuideStep[] PasosDisponibles(GuideStep[] items)
    {
        var vm = DataContext as Shell.MainShellViewModel;
        return items.Where(s => s.Route is null || vm?.PuedeAbrirGuia(s.Route) == true).ToArray();
    }

    internal static bool TieneGuia(string ruta) => PasosAsociados(ruta).Any();

    private GuideStep[] PasosDePantalla(string ruta)
    {
        var fichaDisponible = DataContext is Shell.MainShellViewModel
        {
            CurrentViewModel: SocioFichaViewModel { PuedeUsarFicha: true }
        };
        return PasosAsociados(ruta)
            .Where(s => !s.RequiereFichaSocio || fichaDisponible)
            .DistinctBy(StepKey).Select(s => s with { Route = ruta }).ToArray();
    }

    private Shell.MainShellView? ShellVisual()
        => this.GetVisualAncestors().OfType<Shell.MainShellView>().FirstOrDefault();

    private static Control? BuscarAncla(Control? scope, GuideStep paso) =>
        scope?.GetVisualDescendants().OfType<Control>().FirstOrDefault(c =>
            paso.Anchor is { } anchor ? c.Name == anchor : c is Button && AutomationProperties.GetName(c) == paso.Target);

    private static IEnumerable<GuideStep> PasosAsociados(string ruta)
    {
        var canonica = Rutas.PantallaParaGuia(ruta);
        return Catalogo.Value.SelectMany(g => g.Steps).Concat(contextSteps).Where(s => s.Route == canonica);
    }

    private Button CrearBotonGrupo(string id, string title, string description, GuideStep[] available, int viewed, bool completed)
    {
        var button = Action(title, () => Start(id, available));
        button.Classes.Add("guide-card");
        button.Tag = id;
        button.IsEnabled = available.Length > 0;
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var estado = completed ? "Repasar guía"
            : viewed > 0 ? $"Retomar · {viewed} de {available.Length} pasos vistos"
            : $"{available.Length} {(available.Length == 1 ? "paso" : "pasos")}";
        var titulo = Text(title, 15);
        titulo.FontWeight = FontWeight.SemiBold;
        button.Content = new StackPanel
        {
            Spacing = 4,
            Children = { titulo, SecondaryText(description), SecondaryText(estado) }
        };
        AutomationProperties.SetHelpText(button, $"{description}. {estado}");
        return button;
    }

    private bool RenderPasoActual()
    {
        var vm = DataContext as Shell.MainShellViewModel;
        if (steps[step].Route is { } route)
        {
            if (vm?.PuedeAbrirGuia(route) != true)
            {
                step = -1;
                Render();
                return false;
            }
            if (route != vm.RutaGuiaActual)
            {
                // Una guía contextual se limita al registro que ya está a la vista.
                if (guideId is null)
                {
                    step = -1;
                    Render();
                    return false;
                }
                vm.NavigateToCommand.Execute(route);
                if (vm.RutaGuiaActual != route)
                {
                    step = -1;
                    Render();
                    return false;
                }
            }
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
        var actions = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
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
            if (!IsVisible) return;
            ResolveTarget();
            positioningPending = false;
            Position();
            Opacity = 1;
            IsHitTestVisible = true;
            var buttons = (step < 0 ? content : footer).GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled);
            (step < 0 ? buttons.FirstOrDefault() : buttons.LastOrDefault())?.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void Start(string? id, GuideStep[] selected)
    {
        if (selected.Length == 0) return;
        steps = selected;
        guideId = id;
        var saved = id is null ? null : Progress?.Get(id);
        var resume = saved is null ? -1 : Array.FindIndex(selected, s => StepKey(s) == saved.LastStep);
        var completed = saved?.Finished == true && selected.All(s => saved.Visited.Contains(StepKey(s)));
        step = !completed && resume >= 0 ? resume : 0;
        Render();
    }

    private void ResolveTarget()
    {
        target = null;
        if (step < 0) return;
        var paso = steps[step];
        var root = ShellVisual();
        Control? scope = paso.Route is null
            ? root?.GetVisualDescendants().OfType<Header>().FirstOrDefault()
            : root?.FindControl<ContentControl>("PageContent");
        target = BuscarAncla(scope, paso);
        if (paso.Anchor == "GuideProductsBreadcrumb")
            target = scope?.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => AutomationProperties.GetName(b) == "Ir a Productos");
        if (paso.Route is not null && target is not { IsEffectivelyVisible: true })
            target = scope?.GetVisualDescendants().OfType<PageHeader>().FirstOrDefault(c => c.IsEffectivelyVisible);
        // Resolve by meaning: a page introduction points to its title and a
        // search step points to the input, never the first unrelated button.
        if (target is PageHeader header)
            target = header.FindControl<TextBlock>("TitleText") ?? target;
        else if (paso.Anchor is "GuideFilter" or "GuideRoleSearch" or "GuidePermissionSearch")
            target = target?.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(c => c.IsEffectivelyVisible) ?? target;
        else if (paso.Anchor == "GuideSections")
        {
            var pageHeader = scope?.GetVisualDescendants().OfType<PageHeader>().FirstOrDefault();
            target = pageHeader?.FindControl<TextBlock>("TitleText") ?? target;
        }
        target?.BringIntoView();
    }

}
