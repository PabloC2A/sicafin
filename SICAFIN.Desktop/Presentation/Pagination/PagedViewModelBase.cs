using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Presentation.Pagination;

/// <summary>
/// Base clase reutilizable para ViewModels con tabla paginada y búsqueda.
/// Elimina la duplicación de lógica de paginación en cada lista.
/// </summary>
public abstract partial class PagedViewModelBase<T> : SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase, IPaginable
{
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private int currentPage = 1;
    [ObservableProperty] private int totalPages = 1;
    [ObservableProperty] private int totalItems = 0;
    [ObservableProperty] private int itemsPerPage = 8;
    [ObservableProperty] private int showingFrom = 0;
    [ObservableProperty] private int showingTo = 0;
    [ObservableProperty] private ObservableCollection<int> pageNumbers = new();
    [ObservableProperty] private ObservableCollection<T> displayedItems = new();

    IEnumerable<int> IPaginable.PageNumbers => PageNumbers;
    ICommand IPaginable.PreviousPageCommand => PreviousPageCommand;
    ICommand IPaginable.NextPageCommand => NextPageCommand;
    ICommand IPaginable.GoToPageCommand => GoToPageCommand;

    /// <summary>
    /// Implementar en cada ViewModel para filtrar la colección fuente según el texto de búsqueda.
    /// </summary>
    protected abstract IEnumerable<T> FilterItems(string search);

    [RelayCommand]
    private void NextPage()
    {
        if (CurrentPage < TotalPages)
        {
            CurrentPage++;
            UpdatePagination();
        }
    }

    [RelayCommand]
    private void PreviousPage()
    {
        if (CurrentPage > 1)
        {
            CurrentPage--;
            UpdatePagination();
        }
    }

    [RelayCommand]
    private void GoToPage(int page)
    {
        if (page >= 1 && page <= TotalPages && page != CurrentPage)
        {
            CurrentPage = page;
            UpdatePagination();
        }
    }

    protected void UpdatePagination()
    {
        var filtered = FilterItems(SearchText).ToList();

        TotalItems = filtered.Count;
        TotalPages = Math.Max(1, (int)Math.Ceiling((double)TotalItems / ItemsPerPage));
        if (CurrentPage > TotalPages) CurrentPage = TotalPages;

        DisplayedItems = new ObservableCollection<T>(
            filtered.Skip((CurrentPage - 1) * ItemsPerPage).Take(ItemsPerPage));

        ShowingFrom = TotalItems == 0 ? 0 : (CurrentPage - 1) * ItemsPerPage + 1;
        ShowingTo = Math.Min(CurrentPage * ItemsPerPage, TotalItems);

        // Ventana deslizante de 5 páginas: con miles de filas, renderizar un
        // botón por página colgaría el paginador (PaginationControl).
        var inicio = Math.Max(1, Math.Min(CurrentPage - 2, TotalPages - 4));
        var fin = Math.Min(TotalPages, inicio + 4);
        PageNumbers = new ObservableCollection<int>(Enumerable.Range(inicio, fin - inicio + 1));
    }

    partial void OnSearchTextChanged(string value)
    {
        CurrentPage = 1;
        UpdatePagination();
    }
}
