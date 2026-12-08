using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Contrato uniforme para pantallas que solicitan confirmación explícita en el modal de la carcasa.</summary>
public interface IConfirmacionOperacion
{
    bool MostrarConfirmacion { get; }
    string TituloConfirmacion { get; }
    string SubtituloConfirmacion { get; }
    string ResumenConfirmacion { get; }
    string TextoAceptarConfirmacion { get; }
    IAsyncRelayCommand ConfirmarOperacionCommand { get; }
    IRelayCommand CancelarConfirmacionCommand { get; }
}
