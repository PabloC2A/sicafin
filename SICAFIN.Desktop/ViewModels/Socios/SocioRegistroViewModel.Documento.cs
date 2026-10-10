using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Clientes.Consultas;
namespace SICAFIN.Desktop.ViewModels.Socios;
public sealed partial class SocioRegistroViewModel
{
    [ObservableProperty] private bool _verificandoDocumento;
    [ObservableProperty] private string _estadoDocumento = string.Empty;
    private string? _documentoVerificado;
    private int _versionDocumento;
    public string EstadoPasoIdentidad
    {
        get
        {
            if(ObtenerError(nameof(NumeroDocumento)) is not null || ObtenerError(nameof(Nombres)) is not null || ObtenerError(nameof(Apellidos)) is not null) return "error";
            if(string.IsNullOrWhiteSpace(NumeroDocumento) || string.IsNullOrWhiteSpace(Nombres) || string.IsNullOrWhiteSpace(Apellidos)) return "";
            var valido=TipoDocumento switch { "Cedula"=>SICAFIN.Domain.Clientes.ValidadorCedula.EsValida(NumeroDocumento.Trim()), "RUC"=>SICAFIN.Domain.Clientes.ValidadorCedula.EsRucValido(NumeroDocumento.Trim()), "Pasaporte"=>NumeroDocumento.Trim().Length is >=6 and <=20, _=>false };
            return valido ? "valid" : "error";
        }
    }
    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(EstadoPasoIdentidad));
        if (propiedad == nameof(SucursalId)) OnPropertyChanged(nameof(EstadoPasoContacto));
    }
    public bool DocumentoNumerico => TipoDocumento != "Pasaporte";
    public int LongitudDocumento => TipoDocumento == "Cedula" ? 10 : TipoDocumento == "RUC" ? 13 : 20;
    public Func<int, Task<bool>> ValidadorPasoAsync => ValidarPasoAsync;

    partial void OnVerificandoDocumentoChanged(bool value) => RegistrarCommand.NotifyCanExecuteChanged();

    partial void OnTipoDocumentoChanged(string value)
    {
        InvalidarVerificacionDocumento();
        OnPropertyChanged(nameof(DocumentoNumerico)); OnPropertyChanged(nameof(LongitudDocumento));
    }
    private void InvalidarVerificacionDocumento()
    {
        _versionDocumento++; _documentoVerificado = null; EstadoDocumento = string.Empty;
        AsignarError(nameof(NumeroDocumento), null);
        RegistrarCommand.NotifyCanExecuteChanged();
    }
    private async Task<bool> ValidarPasoAsync(int paso) => paso != 0 || await VerificarDocumentoAsync();

    public async Task<bool> VerificarDocumentoAsync()
    {
        var token = TokenVida;
        if (VerificandoDocumento || token.IsCancellationRequested || !ValidarNumeroDocumento()) return false;
        var clave = TipoDocumento + ":" + NumeroDocumento.Trim();
        if (_documentoVerificado == clave) return true;
        var version = _versionDocumento;
        VerificandoDocumento = true; EstadoDocumento = "Verificando documento…";
        try
        {
            var r = await _mediador.Send(new VerificarDocumentoDisponible(TipoDocumento, NumeroDocumento.Trim()), token);
            if (token.IsCancellationRequested || version != _versionDocumento) return false;
            if (!r.EsExitoso)
            {
                EstadoDocumento = "No se pudo verificar. Pulsa Siguiente para reintentar.";
                return false;
            }
            if (!r.Valor)
            {
                EstadoDocumento = string.Empty;
                AsignarError(nameof(NumeroDocumento), "Este documento ya está registrado en otro socio.");
                return false;
            }
            _documentoVerificado = clave; EstadoDocumento = "Documento disponible.";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (version == _versionDocumento && !token.IsCancellationRequested)
            {
                EstadoDocumento = "No se pudo verificar. Pulsa Siguiente para reintentar.";
                _navigationStore.RegistrarErrorInesperado(ex, "Verificar documento del socio");
            }
            return false;
        }
        finally
        {
            if (version == _versionDocumento && EstadoDocumento == "Verificando documento…") EstadoDocumento = string.Empty;
            VerificandoDocumento = false; RegistrarCommand.NotifyCanExecuteChanged();
        }
    }
}
