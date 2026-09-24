using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Identificadores: alta y baja de documentos adicionales del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    public string[] TiposIdentificador { get; } = ["Cédula", "RUC", "Pasaporte", "Licencia de conducir", "Planilla de servicio", "Otro"];

    [ObservableProperty] private string _dlgIdTipo = "Cédula";
    [ObservableProperty] private string _dlgIdNumero = string.Empty;
    [ObservableProperty] private string? _dlgIdDescripcion;
    [ObservableProperty] private DateOnly? _dlgIdEmision;
    [ObservableProperty] private DateOnly? _dlgIdVencimiento;

    public DateTime? DlgIdEmisionFecha
    {
        get => DlgIdEmision?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdEmision = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public DateTime? DlgIdVencimientoFecha
    {
        get => DlgIdVencimiento?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdVencimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    partial void OnDlgIdEmisionChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdEmisionFecha));
    partial void OnDlgIdVencimientoChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdVencimientoFecha));

    [RelayCommand]
    private void AbrirIdentificador()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgIdTipo = "Cédula";
        DlgIdNumero = string.Empty;
        DlgIdDescripcion = null;
        DlgIdEmision = null;
        DlgIdVencimiento = null;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Agregar identificador", "Documento adicional del socio.",
            "Identificador", ConfirmarIdentificadorCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarIdentificadorAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgIdNumero))
        {
            _navigationStore.ShowError("El número del identificador es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarIdentificador(
                Detalle.Id, DlgIdTipo, DlgIdNumero.Trim(), UsuarioActual(),
                Descripcion: string.IsNullOrWhiteSpace(DlgIdDescripcion) ? null : DlgIdDescripcion.Trim(),
                FechaEmision: DlgIdEmision,
                FechaVencimiento: DlgIdVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Identificador agregado correctamente.");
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
    private void DesactivarIdentificador(Guid identificadorId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore.ShowConfirmation(
            "Desactivar identificador",
            "El identificador quedará inactivo en la ficha del socio.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarIdentificador(id, identificadorId, UsuarioActual()),
                "Identificador desactivado.", ct)),
            isDanger: true);
    }
}
