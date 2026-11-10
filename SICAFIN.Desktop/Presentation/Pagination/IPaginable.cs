using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;

namespace SICAFIN.Desktop.Presentation.Pagination;

/// <summary>
/// Contrato que consume <c>PaginationControl</c>: lo implementan las listas paginadas
/// (en memoria vía <see cref="PagedViewModelBase{T}"/> o en servidor) para que el
/// control compile sus bindings contra un tipo y no dependa de nombres por convención.
/// </summary>
public interface IPaginable : INotifyPropertyChanged
{
    int CurrentPage { get; }
    int TotalPages { get; }
    int ShowingFrom { get; }
    int ShowingTo { get; }
    int TotalItems { get; }
    IEnumerable<int> PageNumbers { get; }
    ICommand PreviousPageCommand { get; }
    ICommand NextPageCommand { get; }
    ICommand GoToPageCommand { get; }
}
