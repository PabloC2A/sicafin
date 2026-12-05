using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.D11;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra la fuente y versión de una lista de control (SCRUM-89).</summary>
public sealed partial class PantallaListasControlViewModel(CanalServicio canal) : PantallaRegistroD11ViewModel(canal), IPantalla
{
    public string Titulo => "Listas de control";
    public string Modulo => "Prevención de lavado";
    protected override string Tabla => "pla_lista_control";
    protected override string Entidad => "el registro de la lista";
    protected override string DetalleComprobanteInvalido => "El servicio no devolvió un comprobante válido de la lista.";
    protected override string MensajeConfirmado(Guid id) => $"Versión registrada. Identificador de la lista: {id:D}.";

    [ObservableProperty] public partial string? Fuente { get; set; }
    [ObservableProperty] public partial DateTimeOffset? Version { get; set; }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Fuente?.Trim() is not { Length: > 0 and <= 200 } fuente || Version is not { } fecha
            || fecha.Date == DateTime.MinValue)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fuente y la fecha de versión de la lista.");
            return Task.CompletedTask;
        }

        return RegistrarElementoAsync(new MantenerElementoDeLavadoSolicitud
        {
            ListaControl = new DatosListaControl { Fuente = fuente, FechaVersion = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) },
        }, ct);
    }

    protected override void LimpiarFormulario()
    {
        Fuente = null;
        Version = null;
    }

    protected override void AlCambiarUsuario() => CancelarRegistro();
    protected override void AlLiberar() => CancelarRegistro();

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
