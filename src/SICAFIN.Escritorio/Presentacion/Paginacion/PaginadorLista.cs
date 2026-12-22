using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio.Presentacion.Paginacion;

/// <summary>
/// Paginador local reutilizable (máximo 8 filas por página por defecto).
///</summary>
/// <typeparam name="T">Tipo de cada fila mostrada en la tabla.</typeparam>
public sealed partial class PaginadorLista<T> : ObservableObject, IPaginable
{
    /// <summary>Tamaño estándar compartido por listados locales y de servidor.</summary>
    public const int TamanoPaginaPredeterminado = 8;

    private List<T> _fuente = [];
    private IReadOnlyList<T> _elementosPagina = [];
    private bool _suprimirNotificacionPagina;

    /// <summary>Inicializa el paginador con el tamaño de página indicado.</summary>
    public PaginadorLista(int tamanoPagina = TamanoPaginaPredeterminado)
    {
        TamanoPagina = Math.Max(1, tamanoPagina);
    }

    /// <summary>Cantidad máxima de registros mostrados por página.</summary>
    public int TamanoPagina { get; }

    /// <summary>Página activa (base 1).</summary>
    [ObservableProperty]
    public partial int PaginaActual { get; set; } = 1;

    /// <inheritdoc />
    public int TotalRegistros => _fuente.Count;

    /// <inheritdoc />
    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(TotalRegistros / (double)TamanoPagina));

    /// <inheritdoc />
    public int MostrandoDesde => TotalRegistros == 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;

    /// <inheritdoc />
    public int MostrandoHasta => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);

    /// <summary>Indica si no existen registros cargados ni filtrados.</summary>
    public bool Vacio => TotalRegistros == 0;

    /// <summary>Indica si existe al menos un registro visible.</summary>
    public bool HayResultados => TotalRegistros > 0;

    /// <summary>Elementos correspondientes a la página actual.</summary>
    public IReadOnlyList<T> Elementos => _elementosPagina;

    /// <inheritdoc />
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    private bool PuedeIrAnterior => PaginaActual > 1;

    private bool PuedeIrSiguiente => PaginaActual < TotalPaginas;

    /// <summary>Actualiza la colección conservando la página actual si sigue siendo válida.</summary>
    public void EstablecerFuente(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _fuente = [.. items];
        _suprimirNotificacionPagina = true;
        try
        {
            if (PaginaActual > TotalPaginas)
            {
                PaginaActual = TotalPaginas;
            }
        }
        finally
        {
            _suprimirNotificacionPagina = false;
        }

        RecalcularYNotificar();
    }

    /// <summary>Reemplaza la colección y reinicia la navegación a la primera página.</summary>
    public void RefrescarFuente(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _fuente = [.. items];
        _suprimirNotificacionPagina = true;
        try
        {
            PaginaActual = 1;
        }
        finally
        {
            _suprimirNotificacionPagina = false;
        }

        RecalcularYNotificar();
    }

    partial void OnPaginaActualChanged(int value)
    {
        if (!_suprimirNotificacionPagina)
        {
            RecalcularYNotificar();
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeIrAnterior))]
    private void PaginaAnterior()
    {
        if (PaginaActual > 1)
        {
            PaginaActual--;
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeIrSiguiente))]
    private void PaginaSiguiente()
    {
        if (PaginaActual < TotalPaginas)
        {
            PaginaActual++;
        }
    }

    [RelayCommand]
    private void IrAPagina(int pagina)
    {
        if (pagina >= 1 && pagina <= TotalPaginas && pagina != PaginaActual)
        {
            PaginaActual = pagina;
        }
    }

    private void RecalcularYNotificar()
    {
        _elementosPagina = _fuente.Count == 0
            ? []
            : [.. _fuente.Skip((PaginaActual - 1) * TamanoPagina).Take(TamanoPagina)];
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(Vacio));
        OnPropertyChanged(nameof(HayResultados));
        OnPropertyChanged(nameof(Elementos));
        OnPropertyChanged(nameof(NumerosPagina));
        PaginaAnteriorCommand.NotifyCanExecuteChanged();
        PaginaSiguienteCommand.NotifyCanExecuteChanged();
    }
}
