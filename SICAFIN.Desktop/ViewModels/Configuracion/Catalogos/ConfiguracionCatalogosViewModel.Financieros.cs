using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarMediosCargosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var rM = await _mediador.Send(new ListarMediosPago(), ct);
            if (rM.EsExitoso) { MediosPago.Clear(); foreach (var m in rM.Valor) MediosPago.Add(m); }
            var rC = await _mediador.Send(new ListarCargos(), ct);
            if (rC.EsExitoso) { Cargos.Clear(); foreach (var c in rC.Valor) Cargos.Add(c); }
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando medios de pago y cargos...");
    }

    partial void OnNombreMedioPagoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreMedioPago), ValidarMedioPago);
        ConfirmarMedioPagoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNombreCargoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreCargo), ValidarCargo);
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCargoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCargo), ValidarCargo);
        ConfirmarCargoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmarMedioPago() => ObtenerError(nameof(NombreMedioPago)) is null;

    private bool PuedeConfirmarCargo() =>
        ObtenerError(nameof(NombreCargo)) is null
        && ObtenerError(nameof(MontoCargo)) is null;

    private bool ValidarMedioPago() =>
        ValidarRequerido(NombreMedioPago, nameof(NombreMedioPago), "nombre");

    private bool ValidarCargo()
    {
        bool valido = ValidarRequerido(NombreCargo, nameof(NombreCargo), "nombre del cargo");
        if (MontoCargo is null or <= 0)
        {
            AsignarError(nameof(MontoCargo), "El monto del cargo debe ser mayor a cero.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(MontoCargo), null);
        }

        return valido;
    }

    // ---- Medio de pago ----
    [RelayCommand]
    private void AbrirMedio()
    {
        NombreMedioPago = string.Empty;
        DescripcionMedioPago = null;
        EsEfectivo = false;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nuevo medio de pago", "Medio aceptado en ventanilla y operaciones.",
            ModoDialogoCatalogo.Medio, ConfirmarMedioPagoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarMedioPago))]
    private async Task ConfirmarMedioPagoAsync(CancellationToken ct)
    {
        if (!ValidarMedioPago())
        {
            ConfirmarMedioPagoCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearMedioPago(NombreMedioPago.Trim(), EsEfectivo, _sesion.UsuarioId, 0, DescripcionMedioPago?.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Medio de pago registrado correctamente.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando medio de pago...");
    }

    [RelayCommand]
    private void DesactivarMedioPago(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar medio de pago",
            "El medio quedará inactivo y no podrá usarse en operaciones.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarMedioAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarMedioAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarMedioPago(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Medio de pago desactivado.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    // ---- Cargo ----
    [RelayCommand]
    private void AbrirCargo()
    {
        EsEdicionCargo = false;
        _cargoIdEdicion = Guid.Empty;
        NombreCargo = string.Empty;
        DescripcionCargo = null;
        MontoCargo = null;
        AplicaCargoA = "Cliente";
        MomentoCargo = "Manual";
        EsMultaCargo = false;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nuevo cargo", "Cargo aplicable a socios y operaciones.",
            ModoDialogoCatalogo.Cargo, ConfirmarCargoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand]
    private void EditarCargo(CargoDto item)
    {
        if (item is null)
        {
            return;
        }

        EsEdicionCargo = true;
        _cargoIdEdicion = item.Id;
        NombreCargo = item.Nombre;
        DescripcionCargo = item.Descripcion;
        MontoCargo = item.Monto;
        AplicaCargoA = item.AplicaA;
        MomentoCargo = item.Momento;
        EsMultaCargo = item.EsMulta;
        _dialogos.MostrarDialogoCatalogo(
            this, "Editar cargo", "Solo monto y descripción son editables.",
            ModoDialogoCatalogo.Cargo, ConfirmarCargoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarCargo))]
    private async Task ConfirmarCargoAsync(CancellationToken ct)
    {
        if (!ValidarCargo())
        {
            ConfirmarCargoCommand.NotifyCanExecuteChanged();
            return;
        }

        var monto = MontoCargo;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionCargo ? "Actualizando cargo..." : "Creando cargo...";

            if (EsEdicionCargo)
            {
                var r = await _mediador.Send(new ActualizarCargo(
                    _cargoIdEdicion, montoValor, _sesion.UsuarioId,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Cargo actualizado correctamente.");
            }
            else
            {
                var r = await _mediador.Send(new CrearCargo(
                    NombreCargo.Trim(), montoValor, AplicaCargoA, MomentoCargo,
                    _sesion.UsuarioId, EsMultaCargo,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Cargo creado correctamente.");
            }

            _navigationStore.CloseModal();
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void DesactivarCargo(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar cargo",
            "El cargo quedará inactivo y no podrá aplicarse.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarCargoAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarCargoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarCargo(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Cargo desactivado.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
