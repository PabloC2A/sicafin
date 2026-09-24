using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Familiares: alta y baja de familiares, garantes o referencias del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    public string[] Parentescos { get; } = ["Padre", "Madre", "Hijo/a", "Hermano/a", "Cónyuge", "Otro familiar", "Garante", "Referencia"];
    public string[] GenerosDisponibles { get; } = ["Masculino", "Femenino", "Otro"];

    [ObservableProperty] private string _dlgFamNombres = string.Empty;
    [ObservableProperty] private string? _dlgFamApellidos;
    [ObservableProperty] private string _dlgFamParentesco = "Referencia";
    [ObservableProperty] private string? _dlgFamTelefono;
    [ObservableProperty] private DateOnly? _dlgFamFechaNac;
    [ObservableProperty] private string? _dlgFamGenero;
    [ObservableProperty] private bool _dlgFamEsDependiente;
    [ObservableProperty] private string? _dlgFamOcupacion;

    public DateTime? DlgFamFechaNacFecha
    {
        get => DlgFamFechaNac?.ToDateTime(TimeOnly.MinValue);
        set => DlgFamFechaNac = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    partial void OnDlgFamFechaNacChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgFamFechaNacFecha));

    [RelayCommand]
    private void AbrirFamiliar()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgFamNombres = string.Empty;
        DlgFamApellidos = null;
        DlgFamParentesco = "Referencia";
        DlgFamTelefono = null;
        DlgFamFechaNac = null;
        DlgFamGenero = null;
        DlgFamEsDependiente = false;
        DlgFamOcupacion = null;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Agregar familiar", "Familiar, garante o referencia del socio.",
            "Familiar", ConfirmarFamiliarCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarFamiliarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgFamNombres))
        {
            _navigationStore.ShowError("Los nombres del familiar son obligatorios.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarFamiliar(
                Detalle.Id, DlgFamNombres.Trim(), DlgFamParentesco, UsuarioActual(),
                Apellidos: string.IsNullOrWhiteSpace(DlgFamApellidos) ? null : DlgFamApellidos.Trim(),
                Telefono: string.IsNullOrWhiteSpace(DlgFamTelefono) ? null : DlgFamTelefono.Trim(),
                FechaNacimiento: DlgFamFechaNac,
                Genero: DlgFamGenero,
                EsDependiente: DlgFamEsDependiente,
                Ocupacion: string.IsNullOrWhiteSpace(DlgFamOcupacion) ? null : DlgFamOcupacion.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Familiar agregado correctamente.");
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
    private void EliminarFamiliar(Guid familiarId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore.ShowConfirmation(
            "Eliminar familiar",
            "Se quitará al familiar de la ficha del socio.",
            "Eliminar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new EliminarFamiliar(id, familiarId, UsuarioActual()),
                "Familiar eliminado.", ct)),
            isDanger: true);
    }
}
