using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Escritorio.Presentacion.Paginacion;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Fila de texto con hasta cinco columnas para tablas de consulta de solo lectura.</summary>
public sealed record FilaTexto(string C1, string C2 = "", string C3 = "", string C4 = "", string C5 = "", string? Id = null);

/// <summary>Tabla paginada de texto con encabezados definidos por la pantalla que la usa.</summary>
public sealed partial class TablaTextoViewModel : ObservableObject
{
    /// <summary>Crea la tabla con los títulos de columna indicados (hasta cinco).</summary>
    public TablaTextoViewModel(params string[] encabezados)
    {
        E1 = encabezados.ElementAtOrDefault(0) ?? string.Empty;
        E2 = encabezados.ElementAtOrDefault(1) ?? string.Empty;
        E3 = encabezados.ElementAtOrDefault(2) ?? string.Empty;
        E4 = encabezados.ElementAtOrDefault(3) ?? string.Empty;
        E5 = encabezados.ElementAtOrDefault(4) ?? string.Empty;
    }

    public string E1 { get; }
    public string E2 { get; }
    public string E3 { get; }
    public string E4 { get; }
    public string E5 { get; }

    /// <summary>Fila actualmente seleccionada en la tabla.</summary>
    [ObservableProperty]
    public partial FilaTexto? Seleccionada { get; set; }

    /// <summary>Evento emitido cuando el usuario selecciona una fila de la tabla.</summary>
    public event Action<FilaTexto>? FilaSeleccionada;

    partial void OnSeleccionadaChanged(FilaTexto? value)
    {
        if (value is not null)
        {
            FilaSeleccionada?.Invoke(value);
        }
    }

    /// <summary>Paginador local de 8 filas.</summary>
    public PaginadorLista<FilaTexto> Paginador { get; } = new(8);

    /// <summary>Reemplaza las filas mostradas y vuelve a la primera página.</summary>
    public void Cargar(IEnumerable<FilaTexto> filas)
    {
        Seleccionada = null;
        Paginador.RefrescarFuente(filas);
    }

    /// <summary>Quita todas las filas.</summary>
    public void Limpiar()
    {
        Seleccionada = null;
        Paginador.RefrescarFuente([]);
    }
}
