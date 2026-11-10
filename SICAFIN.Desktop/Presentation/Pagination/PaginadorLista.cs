using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Desktop.Presentation.Pagination;

/// <summary>
/// Paginador local reutilizable para las listas que no usan
/// <see cref="PagedViewModelBase{T}"/>: expone la rebanada (<see cref="Elementos"/>)
/// y el contrato <see cref="IPaginable"/> que consume <c>PaginationControl</c>.
/// Regla visual: máximo 8 filas por página, sin scroll interno.
/// </summary>
public sealed partial class PaginadorLista<T> : ObservableObject, IPaginable
{
    private List<T> _fuente = [];

    public int TamanoPagina { get; }

    [ObservableProperty]
    private int _paginaActual = 1;

    public PaginadorLista(int tamanoPagina = 8)
    {
        TamanoPagina = Math.Max(1, tamanoPagina);
    }

    public int TotalItems => _fuente.Count;
    public int CurrentPage => PaginaActual;

    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)TamanoPagina));
    int IPaginable.TotalPages => TotalPaginas;

    public int ShowingFrom => TotalItems == 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;

    public int ShowingTo => Math.Min(PaginaActual * TamanoPagina, TotalItems);

    public bool Vacio => TotalItems == 0;

    public bool HayResultados => TotalItems > 0;

    public IReadOnlyList<T> Elementos => _fuente
        .Skip((PaginaActual - 1) * TamanoPagina)
        .Take(TamanoPagina)
        .ToList();

    public IEnumerable<int> PageNumbers
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    ICommand IPaginable.PreviousPageCommand => PreviousPageCommand;
    ICommand IPaginable.NextPageCommand => NextPageCommand;
    ICommand IPaginable.GoToPageCommand => GoToPageCommand;

    /// <summary>Cambia la fuente conservando la página (recorta si ya no existe).</summary>
    public void EstablecerFuente(IEnumerable<T> items)
    {
        _fuente = items.ToList();
        if (PaginaActual > TotalPaginas)
        {
            PaginaActual = TotalPaginas;
        }

        Notificar();
    }

    /// <summary>Cambia la fuente y vuelve a la primera página (filtros).</summary>
    public void RefrescarFuente(IEnumerable<T> items)
    {
        _fuente = items.ToList();
        PaginaActual = 1;
        Notificar();
    }

    partial void OnPaginaActualChanged(int value) => Notificar();

    [RelayCommand]
    private void PreviousPage()
    {
        if (PaginaActual > 1)
        {
            PaginaActual--;
        }
    }

    [RelayCommand]
    private void NextPage()
    {
        if (PaginaActual < TotalPaginas)
        {
            PaginaActual++;
        }
    }

    [RelayCommand]
    private void GoToPage(int pagina)
    {
        if (pagina >= 1 && pagina <= TotalPaginas && pagina != PaginaActual)
        {
            PaginaActual = pagina;
        }
    }

    private void Notificar()
    {
        OnPropertyChanged(nameof(CurrentPage));
        OnPropertyChanged(nameof(TotalItems));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(IPaginable.TotalPages));
        OnPropertyChanged(nameof(ShowingFrom));
        OnPropertyChanged(nameof(ShowingTo));
        OnPropertyChanged(nameof(Vacio));
        OnPropertyChanged(nameof(HayResultados));
        OnPropertyChanged(nameof(Elementos));
        OnPropertyChanged(nameof(PageNumbers));
    }
}
