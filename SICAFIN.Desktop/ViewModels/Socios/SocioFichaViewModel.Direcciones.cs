using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Direcciones: alta y baja de direcciones del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    public string[] TiposDireccion { get; } = ["Domicilio", "Trabajo", "Negocio", "Otra"];

    [ObservableProperty] private string _dlgDirTipo = "Domicilio";
    [ObservableProperty] private string _dlgDirCiudad = string.Empty;
    [ObservableProperty] private string _dlgDirProvincia = string.Empty;
    [ObservableProperty] private string? _dlgDirCalle;
    [ObservableProperty] private string? _dlgDirRecinto;
    [ObservableProperty] private string? _dlgDirPais;
    [ObservableProperty] private string? _dlgDirPostal;
    [ObservableProperty] private string? _dlgDirObservacion;

    [RelayCommand]
    private void AbrirDireccion()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgDirTipo = "Domicilio";
        DlgDirCiudad = Detalle.Ciudad ?? string.Empty;
        DlgDirProvincia = Detalle.Provincia ?? string.Empty;
        DlgDirCalle = Detalle.Calle;
        DlgDirRecinto = null;
        DlgDirPais = "Ecuador";
        DlgDirPostal = null;
        DlgDirObservacion = null;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Agregar dirección", "Dirección adicional del socio.",
            "Direccion", ConfirmarDireccionCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarDireccionAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgDirCiudad) || string.IsNullOrWhiteSpace(DlgDirProvincia))
        {
            _navigationStore.ShowError("Ciudad y provincia son obligatorias.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarDireccion(
                Detalle.Id, DlgDirTipo, DlgDirCiudad.Trim(), DlgDirProvincia.Trim(), UsuarioActual(),
                Calle: string.IsNullOrWhiteSpace(DlgDirCalle) ? null : DlgDirCalle.Trim(),
                Recinto: string.IsNullOrWhiteSpace(DlgDirRecinto) ? null : DlgDirRecinto.Trim(),
                Pais: string.IsNullOrWhiteSpace(DlgDirPais) ? null : DlgDirPais.Trim(),
                CodigoPostal: string.IsNullOrWhiteSpace(DlgDirPostal) ? null : DlgDirPostal.Trim(),
                Observacion: string.IsNullOrWhiteSpace(DlgDirObservacion) ? null : DlgDirObservacion.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Dirección agregada correctamente.");
            await RecargarFichaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void DesactivarDireccion(Guid direccionId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore.ShowConfirmation(
            "Desactivar dirección",
            "La dirección quedará inactiva en la ficha del socio.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarDireccion(id, direccionId, UsuarioActual()),
                "Dirección desactivada.", ct)),
            isDanger: true);
    }
}
