using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace SICAFIN.Desktop.Navigation.Models;

public sealed class NavigationSection
{
    public NavigationSection(string title, IEnumerable<NavigationItem> items)
    {
        Title = title;
        Items = new ObservableCollection<NavigationItem>(items);
    }

    public string Title { get; }

    public ObservableCollection<NavigationItem> Items { get; }
}