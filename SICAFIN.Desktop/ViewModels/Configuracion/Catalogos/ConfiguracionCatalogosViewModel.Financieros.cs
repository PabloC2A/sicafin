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
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando medios de pago y cargos...";
            var rM = await _mediador.Send(new ListarMediosPago(), ct);
            if (rM.EsExitoso) { MediosPago.Clear(); foreach (var m in rM.Valor) MediosPago.Add(m); }
            var rC = await _mediador.Send(new ListarCargos(), ct);
            if (rC.EsExitoso) { Cargos.Clear(); foreach (var c in rC.Valor) Cargos.Add(c); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    // ---- Medio de pago ----
    [RelayCommand]
    private void AbrirMedio()
    {
        NombreMedioPago = string.Empty;
        DescripcionMedioPago = null;
        EsEfectivo = false;
        _navigationStore?.ShowModal(new CatalogoDialogViewModel(
            this, "Nuevo medio de pago", "Medio aceptado en ventanilla y operaciones.",
            "Medio", ConfirmarMedioPagoCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    private async Task ConfirmarMedioPagoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NombreMedioPago))
        {
            _navigationStore?.ShowError("El nombre es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Guardando medio de pago...";
            var r = await _mediador.Send(new CrearMedioPago(NombreMedioPago.Trim(), EsEfectivo, _sesion.UsuarioId, 0, DescripcionMedioPago?.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Medio de pago registrado correctamente.");
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void DesactivarMedioPago(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar medio de pago",
            "El medio quedará inactivo y no podrá usarse en operaciones.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarMedioAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarMedioAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarMedioPago(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Medio de pago desactivado.");
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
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
        _navigationStore?.ShowModal(new CatalogoDialogViewModel(
            this, "Nuevo cargo", "Cargo aplicable a socios y operaciones.",
            "Cargo", ConfirmarCargoCommand, CancelarDialogoCommand, "Crear"));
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
        _navigationStore?.ShowModal(new CatalogoDialogViewModel(
            this, "Editar cargo", "Solo monto y descripción son editables.",
            "Cargo", ConfirmarCargoCommand, CancelarDialogoCommand, "Guardar"));
    }

    [RelayCommand]
    private async Task ConfirmarCargoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NombreCargo))
        {
            _navigationStore?.ShowError("El nombre del cargo es obligatorio.");
            return;
        }

        if (MontoCargo is null or <= 0)
        {
            _navigationStore?.ShowError("El monto del cargo debe ser mayor a cero.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = EsEdicionCargo ? "Actualizando cargo..." : "Creando cargo...";

            if (EsEdicionCargo)
            {
                var r = await _mediador.Send(new ActualizarCargo(
                    _cargoIdEdicion, MontoCargo.Value, _sesion.UsuarioId,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Cargo actualizado correctamente.");
            }
            else
            {
                var r = await _mediador.Send(new CrearCargo(
                    NombreCargo.Trim(), MontoCargo.Value, AplicaCargoA, MomentoCargo,
                    _sesion.UsuarioId, EsMultaCargo,
                    string.IsNullOrWhiteSpace(DescripcionCargo) ? null : DescripcionCargo.Trim()), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Cargo creado correctamente.");
            }

            _navigationStore?.CloseModal();
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void DesactivarCargo(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar cargo",
            "El cargo quedará inactivo y no podrá aplicarse.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarCargoAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarCargoAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarCargo(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Cargo desactivado.");
            await CargarMediosCargosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }
}
