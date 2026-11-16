using System;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class GestionCarteraPresenter
{
    partial void OnPausaDesdeChanged(DateOnly? value)
    {
        OnPropertyChanged(nameof(PausaDesdeFecha));
        RevalidarSiTieneError(nameof(PausaDesde), ValidarPausa);
        RevalidarSiTieneError(nameof(PausaHasta), ValidarPausa);
        RegistrarPausaCommand.NotifyCanExecuteChanged();
    }

    partial void OnPausaHastaChanged(DateOnly? value)
    {
        OnPropertyChanged(nameof(PausaHastaFecha));
        RevalidarSiTieneError(nameof(PausaDesde), ValidarPausa);
        RevalidarSiTieneError(nameof(PausaHasta), ValidarPausa);
        RegistrarPausaCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoPausaChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoPausa), ValidarPausa);
        RegistrarPausaCommand.NotifyCanExecuteChanged();
    }

    partial void OnCargoCreditoCatalogoIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(CargoCreditoCatalogoId), ValidarCargoCredito);
        AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnCargoCreditoMontoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(CargoCreditoMonto), ValidarCargoCredito);
        AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnCargoCreditoMomentoChanged(string value)
    {
        RevalidarSiTieneError(nameof(CargoCreditoCuota), ValidarCargoCredito);
        AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnCargoCreditoCuotaChanged(int value)
    {
        RevalidarSiTieneError(nameof(CargoCreditoCuota), ValidarCargoCredito);
        AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnBuroFuenteChanged(string value)
    {
        RevalidarSiTieneError(nameof(BuroFuente), ValidarBuro);
        RegistrarBuroCommand.NotifyCanExecuteChanged();
    }

    partial void OnBuroScoreChanged(int value)
    {
        RevalidarSiTieneError(nameof(BuroScore), ValidarBuro);
        RegistrarBuroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoOficialIdChanged(Guid? value)
    {
        RevalidarSiTieneError(nameof(NuevoOficialId), ValidarReasignacionOficial);
        ReasignarOficialCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoReasignacionChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReasignacion), ValidarReasignacionOficial);
        ReasignarOficialCommand.NotifyCanExecuteChanged();
    }

    partial void OnCarteraOrigenIdChanged(Guid? value)
    {
        RevalidarSiTieneError(nameof(CarteraOrigenId), ValidarTraspaso);
        ReasignarCarteraCommand.NotifyCanExecuteChanged();
    }

    partial void OnCarteraDestinoIdChanged(Guid? value)
    {
        RevalidarSiTieneError(nameof(CarteraDestinoId), ValidarTraspaso);
        ReasignarCarteraCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoReasignacionCarteraChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReasignacionCartera), ValidarTraspaso);
        ReasignarCarteraCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrarPausa() =>
        PuedeGestionarCredito && !PausaDesdeInvalida && !PausaHastaInvalida
        && ObtenerError(nameof(PausaDesde)) is null
        && ObtenerError(nameof(PausaHasta)) is null
        && ObtenerError(nameof(MotivoPausa)) is null;

    private bool PuedeAplicarCargoCredito() =>
        PuedeGestionarCredito && ObtenerError(nameof(CargoCreditoCatalogoId)) is null
        && ObtenerError(nameof(CargoCreditoMonto)) is null
        && ObtenerError(nameof(CargoCreditoCuota)) is null;

    private bool PuedeRegistrarBuro() =>
        PuedeUsarCredito && Sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosSolicitar) && ObtenerError(nameof(BuroFuente)) is null
        && ObtenerError(nameof(BuroScore)) is null;

    private bool PuedeReasignarOficial() =>
        PuedeGestionarCredito && ObtenerError(nameof(NuevoOficialId)) is null
        && ObtenerError(nameof(MotivoReasignacion)) is null;

    private bool PuedeReasignarCartera() =>
        PuedeGestionarCredito && ObtenerError(nameof(CarteraOrigenId)) is null
        && ObtenerError(nameof(CarteraDestinoId)) is null
        && ObtenerError(nameof(MotivoReasignacionCartera)) is null;

    private bool ValidarPausa()
    {
        bool valido = ValidarRequerido(MotivoPausa, nameof(MotivoPausa), "motivo de la pausa");
        valido &= ValidarRangoFechas(PausaDesde, PausaHasta, nameof(PausaDesde), nameof(PausaHasta));
        return valido && !PausaDesdeInvalida && !PausaHastaInvalida;
    }

    private bool ValidarCargoCredito()
    {
        var catalogo = CargosCatalogo.FirstOrDefault(c => c.Id == CargoCreditoCatalogoId);
        bool valido = catalogo is not null;
        AsignarError(nameof(CargoCreditoCatalogoId), valido ? null : "Elija un cargo del catálogo.");

        if (!ValidarMontoPositivo(CargoCreditoMonto, nameof(CargoCreditoMonto), "monto del cargo"))
        {
            valido = false;
        }

        bool esPorCuota = Enum.TryParse<MomentoCargoCredito>(CargoCreditoMomento, out var momento)
            && momento == MomentoCargoCredito.Cuota;
        if (esPorCuota && CargoCreditoCuota <= 0)
        {
            AsignarError(nameof(CargoCreditoCuota), "El cargo por cuota exige número de cuota.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(CargoCreditoCuota), null);
        }

        return valido;
    }

    private bool ValidarBuro()
    {
        bool valido = ValidarRequerido(BuroFuente, nameof(BuroFuente), "fuente (central de riesgo)");
        if (BuroScore is < 0 or > 1000)
        {
            AsignarError(nameof(BuroScore), "El score debe estar entre 0 y 1000.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(BuroScore), null);
        }

        return valido;
    }

    private bool ValidarReasignacionOficial()
    {
        bool valido = ValidarSeleccion(NuevoOficialId, nameof(NuevoOficialId), "Elija el nuevo oficial.");

        valido &= ValidarRequerido(MotivoReasignacion, nameof(MotivoReasignacion), "motivo de la reasignación");
        return valido;
    }

    private bool ValidarTraspaso()
    {
        bool valido = ValidarSeleccion(CarteraOrigenId, nameof(CarteraOrigenId), "Elija el oficial origen.");

        bool destinoOk = ValidarSeleccion(CarteraDestinoId, nameof(CarteraDestinoId), "Elija el oficial destino.");

        valido &= destinoOk;
        valido &= ValidarRequerido(MotivoReasignacionCartera, nameof(MotivoReasignacionCartera), "motivo del traspaso");
        return valido;
    }

}
