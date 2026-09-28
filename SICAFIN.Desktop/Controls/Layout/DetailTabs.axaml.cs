using System.Collections.Generic;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Contenedor de pestañas de ficha (equivale a shared/tabs/* y a los
/// *-navigation de Mifos). Aplica los estilos de Themes/Tabs.axaml.
/// Uso:
/// <code>
/// &lt;layout:DetailTabs&gt;
///     &lt;layout:DetailTabs.Tabs&gt;
///         &lt;TabItem Header="General"&gt;...&lt;/TabItem&gt;
///     &lt;/layout:DetailTabs.Tabs&gt;
/// &lt;/layout:DetailTabs&gt;
/// </code>
/// </summary>
public sealed partial class DetailTabs : UserControl
{
    public static readonly StyledProperty<int> SelectedTabIndexProperty =
        AvaloniaProperty.Register<DetailTabs, int>(nameof(SelectedTabIndex), 0);

    public int SelectedTabIndex
    {
        get => GetValue(SelectedTabIndexProperty);
        set => SetValue(SelectedTabIndexProperty, value);
    }

    public IList<object> Tabs { get; } = new AvaloniaList<object>();

    public DetailTabs()
    {
        InitializeComponent();
        if (Tabs is System.Collections.Specialized.INotifyCollectionChanged observable)
        {
            observable.CollectionChanged += OnTabsChanged;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedTabIndexProperty)
        {
            SyncSelectionToTabs();
        }
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);
        var tabs = this.FindControl<TabControl>("InnerTabs");
        if (tabs is not null)
        {
            tabs.SelectionChanged -= OnInnerSelectionChanged;
            tabs.SelectionChanged += OnInnerSelectionChanged;
        }

        SyncSelectionToTabs();
    }

    private void OnTabsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        SyncSelectionToTabs();
    }

    private void OnInnerSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var tabs = this.FindControl<TabControl>("InnerTabs");
        if (tabs is not null && tabs.SelectedIndex != SelectedTabIndex)
        {
            SetCurrentValue(SelectedTabIndexProperty, tabs.SelectedIndex);
        }
    }

    private void SyncSelectionToTabs()
    {
        var tabs = this.FindControl<TabControl>("InnerTabs");
        if (tabs is null)
        {
            return;
        }

        var index = SelectedTabIndex;
        if (index < 0 || index >= tabs.ItemCount)
        {
            index = tabs.ItemCount > 0 ? 0 : -1;
        }

        if (tabs.SelectedIndex != index)
        {
            tabs.SelectedIndex = index;
        }
    }
}
