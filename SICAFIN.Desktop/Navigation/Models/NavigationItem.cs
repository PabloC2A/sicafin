using CommunityToolkit.Mvvm.ComponentModel;
using Material.Icons;

namespace SICAFIN.Desktop.Navigation.Models;

public sealed partial class NavigationItem : ObservableObject
{
    public NavigationItem(
        string title,
        string routeKey,
        bool isSelected = false,
        MaterialIconKind iconKey = MaterialIconKind.CircleOutline)
    {
        Title = title;
        RouteKey = routeKey;
        _isSelected = isSelected;
        IconKey = iconKey;
    }

    public string Title { get; }

    public string RouteKey { get; }

    public MaterialIconKind IconKey { get; }

    [ObservableProperty]
    private bool _isSelected;

    public System.Collections.ObjectModel.ObservableCollection<NavigationItem> Children { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChevronIcon))]
    private bool _isExpanded;

    public bool HasChildren => Children.Count > 0;

    public MaterialIconKind ChevronIcon => IsExpanded ? MaterialIconKind.ChevronDown : MaterialIconKind.ChevronRight;
}