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
public partial class DetailTabs : UserControl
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
    }
}
