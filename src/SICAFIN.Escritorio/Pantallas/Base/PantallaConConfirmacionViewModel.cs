using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Base reutilizable para pantallas operativas que requieren confirmación modal explícita antes de enviar.</summary>
public abstract partial class PantallaConConfirmacionViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IConfirmacionOperacion
{
    private CapturaConfirmacion? _confirmacion;

    [ObservableProperty] public partial bool MostrarConfirmacion { get; private set; }
    [ObservableProperty] public partial string TituloConfirmacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string SubtituloConfirmacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string ResumenConfirmacion { get; private set; } = string.Empty;
    [ObservableProperty] public partial string TextoAceptarConfirmacion { get; private set; } = "Confirmar";

    protected void PrepararConfirmacion(
        string titulo,
        string subtitulo,
        string resumen,
        string textoAceptar,
        Func<CancellationToken, Task> enviar,
        Func<bool> autorizada)
    {
        CancelarConfirmacion();
        if (UsuarioActualId is not { } usuario || !PuedeEditar || !autorizada())
        {
            return;
        }

        _confirmacion = new CapturaConfirmacion(usuario, enviar, autorizada);
        TituloConfirmacion = titulo;
        SubtituloConfirmacion = subtitulo;
        ResumenConfirmacion = resumen;
        TextoAceptarConfirmacion = textoAceptar;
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
        TituloConfirmacion = SubtituloConfirmacion = ResumenConfirmacion = string.Empty;
        TextoAceptarConfirmacion = "Confirmar";
    }

    protected override void AlCambiarUsuario()
    {
        CancelarConfirmacion();
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarConfirmacion();
        base.AlLiberar();
    }

    private sealed record CapturaConfirmacion(Guid Usuario, Func<CancellationToken, Task> Enviar, Func<bool> Autorizada);
}
