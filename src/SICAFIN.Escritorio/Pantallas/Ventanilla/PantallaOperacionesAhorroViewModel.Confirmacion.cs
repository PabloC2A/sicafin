using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaOperacionesAhorroViewModel
{
    private CapturaConfirmacion? _confirmacion;

    [ObservableProperty] public partial bool MostrarConfirmacion { get; private set; }
    [ObservableProperty] public partial string TituloConfirmacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenConfirmacion { get; private set; } = string.Empty;

    partial void OnIndicePestanaChanged(int value) => CancelarConfirmacion();

    private void PrepararConfirmacion(string titulo, string cuentas, long centavos,
        Func<CancellationToken, Task> enviar, Func<bool> autorizada)
    {
        CancelarConfirmacion();
        if (UsuarioActualId is not { } usuario || !PuedeEditar || !autorizada())
        {
            return;
        }

        // La solicitud ya validada y el resumen no se vuelven a construir desde los campos editables.
        _confirmacion = new CapturaConfirmacion(usuario, enviar, autorizada);
        TituloConfirmacion = titulo;
        ResumenConfirmacion = $"{cuentas}\nImporte: {FormatosOperativos.FormatearDolares(centavos)}";
        MostrarConfirmacion = true;
    }

    [RelayCommand]
    private async Task ConfirmarOperacionAsync(CancellationToken ct)
    {
        var captura = _confirmacion;
        CancelarConfirmacion();
        if (captura is null || captura.Usuario != UsuarioActualId || !PuedeEditar || !captura.Autorizada())
        {
            return;
        }

        await captura.Enviar(ct);
    }

    [RelayCommand]
    internal void CancelarConfirmacion()
    {
        _confirmacion = null;
        MostrarConfirmacion = false;
        TituloConfirmacion = ResumenConfirmacion = string.Empty;
    }

    private sealed record CapturaConfirmacion(Guid Usuario, Func<CancellationToken, Task> Enviar, Func<bool> Autorizada);
}
