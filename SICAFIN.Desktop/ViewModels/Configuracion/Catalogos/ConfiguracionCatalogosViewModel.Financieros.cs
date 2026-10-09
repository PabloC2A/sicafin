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

            await CargaAdministracion.CargarAsync(MediosPago, token => _mediador.Send(new ListarMediosPago(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            await CargaAdministracion.CargarAsync(Cargos, token => _mediador.Send(new ListarCargos(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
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
        valido &= ValidarMontoPositivo(MontoCargo, nameof(MontoCargo), "monto del cargo"); return valido;
    }

    // ---- Medio de pago ----
    [RelayCommand]
    private void AbrirMedio()
    {
        NombreMedioPago = string.Empty;
        DescripcionMedioPago = null;
        EsEfectivo = false;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nueva forma de pago", "Medio aceptado en ventanilla y operaciones.",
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
            _navigationStore.MostrarExito("Medio de pago registrado correctamente.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando forma de pago...");
    }

    [RelayCommand]
    private void DesactivarMedioPago(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar forma de pago", "El medio quedará inactivo y no podrá usarse en operaciones.", new AsyncRelayCommand(async ct => await EjecutarDesactivarMedioAsync(id, ct)));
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
            _navigationStore.MostrarExito("Medio de pago desactivado.");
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

                _navigationStore.MostrarExito("Cargo actualizado correctamente.");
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

                _navigationStore.MostrarExito("Cargo creado correctamente.");
            }

            _navigationStore.CloseModal();
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void DesactivarCargo(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar cargo", "El cargo quedará inactivo y no podrá aplicarse.", new AsyncRelayCommand(async ct => await EjecutarDesactivarCargoAsync(id, ct)));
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
            _navigationStore.MostrarExito("Cargo desactivado.");
            await CargarMediosCargosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
