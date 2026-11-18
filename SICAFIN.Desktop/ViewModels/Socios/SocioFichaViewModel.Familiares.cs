using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Presentation.Formatting;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Tab Familiares: alta y baja de familiares, garantes o referencias del socio.
/// </summary>
public sealed partial class SocioFichaViewModel
{
    private Guid? _familiarEditado;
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
        if (!PuedeEditarDatos)
        {
            return;
        }

        _familiarEditado = null;
        DlgFamNombres = string.Empty;
        DlgFamApellidos = null;
        DlgFamParentesco = "Referencia";
        DlgFamTelefono = null;
        DlgFamFechaNac = null;
        DlgFamGenero = null;
        DlgFamEsDependiente = false;
        DlgFamOcupacion = null;
        _dialogos.MostrarDialogoSocio(
            this, "Agregar familiar", "Familiar, garante o referencia del socio.",
            ModoDialogoSocio.Familiar, ConfirmarFamiliarCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private void VerFamiliar(FamiliarDto familiar)
    {
        if (familiar is null)
        {
            return;
        }

        _familiarEditado = null;
        CargarFormularioFamiliar(familiar);
        _dialogos.MostrarDialogoSocio(this, "Ver familiar", "Solo lectura.", ModoDialogoSocio.VerFamiliar, CancelarDialogoCommand, CancelarDialogoCommand, "Cerrar");
    }

    [RelayCommand]
    private void EditarFamiliar(FamiliarDto familiar)
    {
        if (!PuedeEditarDatos) return;
        _familiarEditado = familiar.Id;
        CargarFormularioFamiliar(familiar);
        _dialogos.MostrarDialogoSocio(this, "Editar familiar", "Actualice los datos del familiar o referencia.", ModoDialogoSocio.Familiar, ConfirmarFamiliarCommand, CancelarDialogoCommand);
    }
    private void CargarFormularioFamiliar(FamiliarDto familiar)
    {
        DlgFamNombres = familiar.Nombres; DlgFamApellidos = familiar.Apellidos;
        DlgFamParentesco = ParentescoSocioUi.Nombre(familiar.Parentesco);
        DlgFamTelefono = familiar.Telefono; DlgFamFechaNac = familiar.FechaNacimiento;
        DlgFamGenero = familiar.Genero; DlgFamEsDependiente = familiar.EsDependiente; DlgFamOcupacion = familiar.Ocupacion;
    }

    private string ParentescoComando => ParentescoSocioUi.Codigo(DlgFamParentesco);

    [RelayCommand]
    private async Task ConfirmarFamiliarAsync(CancellationToken ct)
    {
        if (!PuedeEditarDatos || Detalle is not { } detalle)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgFamNombres))
        {
            _navigationStore.MostrarError("Escriba los nombres del familiar.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            IComando<Guid> comando = _familiarEditado is { } id
                ? new ActualizarFamiliar(detalle.Id, id, DlgFamNombres.Trim(), ParentescoComando, UsuarioActual(),
                    DlgFamApellidos, DlgFamTelefono, DlgFamFechaNac, DlgFamGenero, DlgFamEsDependiente, DlgFamOcupacion)
                : new AgregarFamiliar(detalle.Id, DlgFamNombres.Trim(), ParentescoComando, UsuarioActual(),
                    DlgFamApellidos, DlgFamTelefono, DlgFamFechaNac, DlgFamGenero, DlgFamEsDependiente, DlgFamOcupacion);
            var r = await EnviarAsync(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(_familiarEditado.HasValue ? "Familiar actualizado correctamente." : "Familiar agregado correctamente.");
            await RecargarFichaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void EliminarFamiliar(Guid familiarId)
    {
        if (!PuedeEditarDatos)
        {
            return;
        }

        var id = Detalle!.Id;
        _navigationStore.ShowConfirmation(
            "Quitar familiar",
            "Se quitará al familiar de la ficha del socio.",
            "Quitar",
            CrearConfirmacionSocio(async ct => await EjecutarCambioEstadoAsync(
                new EliminarFamiliar(id, familiarId, UsuarioActual()),
                "Familiar eliminado.", ct)),
            isDanger: true);
    }
}
