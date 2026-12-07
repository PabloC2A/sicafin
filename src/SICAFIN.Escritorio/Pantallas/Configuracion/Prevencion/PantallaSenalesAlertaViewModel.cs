using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.D11;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra una definición de señal de alerta de cumplimiento.</summary>
public sealed partial class PantallaSenalesAlertaViewModel(CanalServicio canal) : PantallaRegistroD11ViewModel(canal), IPantalla
{
    public string Titulo => "Señales de alerta";
    public string Modulo => "Prevención de lavado";
    protected override string Tabla => "pla_senal_alerta";
    protected override string Entidad => "el registro de la señal";
    protected override string MensajeConfirmado(Guid id) => $"Señal registrada. Identificador: {id:D}.";

    [ObservableProperty] public partial string? Codigo { get; set; }
    [ObservableProperty] public partial string? Descripcion { get; set; }
    [ObservableProperty] public partial string? Tipologia { get; set; }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Codigo?.Trim() is not { Length: > 0 and <= 200 } codigo ||
            Descripcion?.Trim() is not { Length: > 0 and <= 2000 } descripcion ||
            Tipologia?.Trim() is not { Length: > 0 and <= 2000 } tipologia)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el código, la descripción y la tipología de la señal.");
            return Task.CompletedTask;
        }

        return RegistrarElementoAsync(new MantenerElementoDeLavadoSolicitud
        {
            SenalAlerta = new DatosSenalAlerta { Codigo = codigo, Descripcion = descripcion, Tipologia = tipologia },
        }, ct);
    }

    protected override void LimpiarFormulario() => Codigo = Descripcion = Tipologia = null;
    protected override void AlCambiarUsuario() => CancelarRegistro();
    protected override void AlLiberar() => CancelarRegistro();

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }
}
