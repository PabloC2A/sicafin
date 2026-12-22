using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Fila de datos de solo lectura de un registro.</summary>
public sealed record CampoDetalleRegistro(string Etiqueta, string Valor);

/// <summary>Presentación efímera de un registro sin acciones de edición.</summary>
public sealed partial class DetalleRegistroModal(
    string titulo,
    IReadOnlyList<CampoDetalleRegistro> campos,
    Action? alCerrar = null) : ObservableObject
{
    /// <summary>Título visible del registro.</summary>
    public string Titulo { get; } = titulo;

    /// <summary>Campos en orden de lectura.</summary>
    public IReadOnlyList<CampoDetalleRegistro> Campos { get; } = campos;

    /// <summary>Estado de la presentación.</summary>
    [ObservableProperty]
    public partial bool Abierto { get; private set; } = true;

    [RelayCommand]
    private void Cerrar()
    {
        Abierto = false;
        alCerrar?.Invoke();
    }
}
