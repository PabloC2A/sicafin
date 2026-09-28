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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarFeriados(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Feriados.Clear();
            foreach (var f in r.Valor) Feriados.Add(f);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando feriados...");
    }

    partial void OnNombreFeriadoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreFeriado), ValidarFeriado);
        ConfirmarFeriadoCommand.NotifyCanExecuteChanged();
    }

    partial void OnFechaFeriadoDesdeChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(FechaFeriadoDesde), ValidarFeriado);
        RevalidarSiTieneError(nameof(FechaFeriadoHasta), ValidarFeriado);
        ConfirmarFeriadoCommand.NotifyCanExecuteChanged();
    }

    partial void OnFechaFeriadoHastaChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(FechaFeriadoDesde), ValidarFeriado);
        RevalidarSiTieneError(nameof(FechaFeriadoHasta), ValidarFeriado);
        ConfirmarFeriadoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmarFeriado() =>
        ObtenerError(nameof(NombreFeriado)) is null
        && ObtenerError(nameof(FechaFeriadoDesde)) is null
        && ObtenerError(nameof(FechaFeriadoHasta)) is null;

    private bool ValidarFeriado()
    {
        bool valido = ValidarRequerido(NombreFeriado, nameof(NombreFeriado), "nombre del feriado");

        if (FechaFeriadoDesde is null || FechaFeriadoHasta is null)
        {
            AsignarError(nameof(FechaFeriadoDesde), FechaFeriadoDesde is null ? "Seleccione la fecha inicial." : null);
            AsignarError(nameof(FechaFeriadoHasta), FechaFeriadoHasta is null ? "Seleccione la fecha final." : null);
            return false;
        }

        if (FechaFeriadoHasta < FechaFeriadoDesde)
        {
            AsignarError(nameof(FechaFeriadoDesde), "La fecha inicial no puede ser posterior a la final.");
            AsignarError(nameof(FechaFeriadoHasta), null);
            return false;
        }

        AsignarError(nameof(FechaFeriadoDesde), null);
        AsignarError(nameof(FechaFeriadoHasta), null);
        return valido;
    }

    [RelayCommand]
    private void AbrirFeriado()
    {
        NombreFeriado = string.Empty;
        FechaFeriadoDesde = _fecha.Ahora.Date;
        FechaFeriadoHasta = _fecha.Ahora.Date;
        _dialogos.MostrarDialogoCatalogo(
            this, "Nuevo feriado", "Día no laborable para el calendario.",
            ModoDialogoCatalogo.Feriado, ConfirmarFeriadoCommand, CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmarFeriado))]
    private async Task ConfirmarFeriadoAsync(CancellationToken ct)
    {
        if (!ValidarFeriado())
        {
            ConfirmarFeriadoCommand.NotifyCanExecuteChanged();
            return;
        }

        var desde = FechaFeriadoDesde;
        var hasta = FechaFeriadoHasta;
        if (desde is null || hasta is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var d = DateOnly.FromDateTime(desde.Value.Date);
            var h = DateOnly.FromDateTime(hasta.Value.Date);
            var r = await _mediador.Send(new CrearFeriado(NombreFeriado.Trim(), d, h, _sesion.UsuarioId, null, null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Feriado registrado correctamente.");
            await CargarFeriadosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando feriado...");
    }

    [RelayCommand]
    private void DesactivarFeriado(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar feriado",
            "El día volverá a considerarse laborable.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarFeriadoAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Feriado desactivado.");
            await CargarFeriadosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void ReactivarFeriado(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Reactivar feriado",
            "El día volverá a considerarse no laborable.",
            "Reactivar",
            new AsyncRelayCommand(async ct => await EjecutarReactivarFeriadoAsync(id, ct)));
    }

    private async Task EjecutarReactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ReactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Feriado reactivado.");
            await CargarFeriadosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
