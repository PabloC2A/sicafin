using System.ComponentModel;
using System.Windows.Input;

namespace SICAFIN.Escritorio.Presentacion.Paginacion;

/// <summary>
/// Contrato que consume <c>PaginacionControl</c> para enlazar listas paginadas de forma compilada.
/// </summary>
public interface IPaginable : INotifyPropertyChanged
{
    /// <summary>Número de página activa (base 1).</summary>
    int PaginaActual { get; }

    /// <summary>Cantidad total de páginas disponibles.</summary>
    int TotalPaginas { get; }

    /// <summary>Índice inicial visible en la página actual.</summary>
    int MostrandoDesde { get; }

    /// <summary>Índice final visible en la página actual.</summary>
    int MostrandoHasta { get; }

    /// <summary>Cantidad total de registros filtrados.</summary>
    int TotalRegistros { get; }

    /// <summary>Ventana de números de página mostrada en los botones.</summary>
    IEnumerable<int> NumerosPagina { get; }

    /// <summary>Comando para retroceder a la página anterior.</summary>
    ICommand PaginaAnteriorCommand { get; }

    /// <summary>Comando para avanzar a la página siguiente.</summary>
    ICommand PaginaSiguienteCommand { get; }

    /// <summary>Comando para navegar directamente a una página específica.</summary>
    ICommand IrAPaginaCommand { get; }
}
