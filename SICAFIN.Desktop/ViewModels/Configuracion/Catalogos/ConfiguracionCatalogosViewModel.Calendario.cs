using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarFeriadosAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando feriados...";
            var r = await _mediador.Send(new ListarFeriados(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Feriados.Clear();
            foreach (var f in r.Valor) Feriados.Add(f);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void AbrirFeriado()
    {
        NombreFeriado = string.Empty;
        FechaFeriadoDesde = DateTime.Today;
        FechaFeriadoHasta = DateTime.Today;
        _navigationStore?.ShowModal(new CatalogoDialogViewModel(
            this, "Nuevo feriado", "Día no laborable para el calendario.",
            "Feriado", ConfirmarFeriadoCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    private async Task ConfirmarFeriadoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NombreFeriado))
        {
            _navigationStore?.ShowError("El nombre del feriado es obligatorio.");
            return;
        }

        if (FechaFeriadoDesde is null || FechaFeriadoHasta is null
            || FechaFeriadoHasta < FechaFeriadoDesde)
        {
            _navigationStore?.ShowError("Revise el rango de fechas del feriado.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Guardando feriado...";
            var desde = DateOnly.FromDateTime(FechaFeriadoDesde.Value.Date);
            var hasta = DateOnly.FromDateTime(FechaFeriadoHasta.Value.Date);
            var r = await _mediador.Send(new CrearFeriado(NombreFeriado.Trim(), desde, hasta, _sesion.UsuarioId, null, null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Feriado registrado correctamente.");
            await CargarFeriadosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void DesactivarFeriado(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar feriado",
            "El día volverá a considerarse laborable.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarFeriadoAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Feriado desactivado.");
            await CargarFeriadosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private void ReactivarFeriado(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Reactivar feriado",
            "El día volverá a considerarse no laborable.",
            "Reactivar",
            new AsyncRelayCommand(async ct => await EjecutarReactivarFeriadoAsync(id, ct)));
    }

    private async Task EjecutarReactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ReactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Feriado reactivado.");
            await CargarFeriadosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }
}
