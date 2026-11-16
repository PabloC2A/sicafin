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

            await CargaAdministracion.CargarAsync(Feriados, token => EnviarAsync(new ListarFeriados(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct, paginador: PaginadorFeriados);
            var calendario = await EnviarAsync(new ObtenerCalendario(), ct);
            if (calendario.EsExitoso)
            {
                CalendarioLunes = calendario.Valor.Lunes;
                CalendarioMartes = calendario.Valor.Martes;
                CalendarioMiercoles = calendario.Valor.Miercoles;
                CalendarioJueves = calendario.Valor.Jueves;
                CalendarioViernes = calendario.Valor.Viernes;
                CalendarioSabado = calendario.Valor.Sabado;
                CalendarioDomingo = calendario.Valor.Domingo;
                TrasladaVencimiento = calendario.Valor.TrasladaVencimiento;
            }
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando feriados...");
    }

    partial void OnCalendarioLunesChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioMartesChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioMiercolesChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioJuevesChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioViernesChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioSabadoChanged(bool value) => NotificarCalendarioLaboral();
    partial void OnCalendarioDomingoChanged(bool value) => NotificarCalendarioLaboral();

    private void NotificarCalendarioLaboral()
    {
        OnPropertyChanged(nameof(HayDiaLaborable));
        GuardarCalendarioCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarCalendario() => HayDiaLaborable && !Ocupado;

    [RelayCommand(CanExecute = nameof(PuedeGuardarCalendario))]
    private void GuardarCalendario()
    {
        if (!HayDiaLaborable)
        {
            _navigationStore.MostrarError("Seleccione al menos un día laborable.");
            return;
        }

        var dias = new[]
        {
            (CalendarioLunes, "lunes"), (CalendarioMartes, "martes"),
            (CalendarioMiercoles, "miércoles"), (CalendarioJueves, "jueves"),
            (CalendarioViernes, "viernes"), (CalendarioSabado, "sábado"),
            (CalendarioDomingo, "domingo")
        }.Where(d => d.Item1).Select(d => d.Item2);
        _navigationStore.ShowConfirmation(
            "Actualizar calendario laboral",
            $"Los días operativos serán: {string.Join(", ", dias)}. Esta regla se aplicará a los próximos cálculos de fechas.",
            "Guardar calendario",
            new AsyncRelayCommand(EjecutarGuardarCalendarioAsync),
            details: [("Traslado de vencimientos:", TrasladaVencimiento ? "Al siguiente día hábil" : "Sin traslado automático")]);
    }

    private async Task EjecutarGuardarCalendarioAsync(CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ActualizarCalendario(
                CalendarioLunes, CalendarioMartes, CalendarioMiercoles, CalendarioJueves,
                CalendarioViernes, CalendarioSabado, CalendarioDomingo, TrasladaVencimiento,
                _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito("Calendario laboral actualizado correctamente.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando calendario laboral...");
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
        valido &= ValidarRangoFechas(FechaFeriadoDesde, FechaFeriadoHasta, nameof(FechaFeriadoDesde), nameof(FechaFeriadoHasta));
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
            var r = await EnviarAsync(new CrearFeriado(NombreFeriado.Trim(), d, h, _sesion.UsuarioId, null, null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Feriado registrado correctamente.");
            await CargarFeriadosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando feriado...");
    }

    [RelayCommand]
    private void DesactivarFeriado(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar feriado", "El día volverá a considerarse laborable.", SICAFIN.Desktop.Presentation.Lifecycle.ConfirmacionVigente.Crear(_sesion, ct => EjecutarDesactivarFeriadoAsync(id, ct), () => !Ocupado, TokenVida));
    }

    private async Task EjecutarDesactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DesactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Feriado desactivado.");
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
            SICAFIN.Desktop.Presentation.Lifecycle.ConfirmacionVigente.Crear(_sesion, ct => EjecutarReactivarFeriadoAsync(id, ct), () => !Ocupado, TokenVida));
    }

    private async Task EjecutarReactivarFeriadoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ReactivarFeriado(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Feriado reactivado.");
            await CargarFeriadosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
