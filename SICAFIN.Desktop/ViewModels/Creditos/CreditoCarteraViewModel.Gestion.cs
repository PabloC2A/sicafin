using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Gestión de cartera: pausas de mora, cargos al crédito, verificación de
/// buró y reasignación de oficial/cartera.
/// </summary>
public sealed partial class CreditoCarteraViewModel
{
    [ObservableProperty]
    private GestionCarteraDto? _gestion;

    public ObservableCollection<PersonalDto> Oficiales { get; } = [];
    public ObservableCollection<CargoDto> CargosCatalogo { get; } = [];

    [ObservableProperty] private DateOnly? _pausaDesde;
    [ObservableProperty] private DateOnly? _pausaHasta;
    [ObservableProperty] private string _motivoPausa = string.Empty;

    [ObservableProperty] private Guid _cargoCreditoCatalogoId;
    [ObservableProperty] private string _cargoCreditoTipo = "GastoCobranza";
    [ObservableProperty] private string _cargoCreditoMomento = "Vencimiento";
    [ObservableProperty] private decimal? _cargoCreditoMonto;
    [ObservableProperty] private int _cargoCreditoCuota;

    [ObservableProperty] private string _buroFuente = string.Empty;
    [ObservableProperty] private int _buroScore = 700;
    [ObservableProperty] private int _buroScoreMinimo = 650;
    [ObservableProperty] private string? _buroRespuesta;

    [ObservableProperty] private Guid? _nuevoOficialId;
    [ObservableProperty] private string _motivoReasignacion = string.Empty;
    [ObservableProperty] private Guid? _carteraOrigenId;
    [ObservableProperty] private Guid? _carteraDestinoId;
    [ObservableProperty] private string _motivoReasignacionCartera = string.Empty;

    public string[] TiposCargoCredito { get; } = ["Apertura", "SeguroDesgravamen", "MoraCuota", "GastoCobranza"];
    public string[] MomentosCargoCredito { get; } = ["Desembolso", "Cuota", "Vencimiento"];

    public DateTime? PausaDesdeFecha
    {
        get => PausaDesde?.ToDateTime(TimeOnly.MinValue);
        set => PausaDesde = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public DateTime? PausaHastaFecha
    {
        get => PausaHasta?.ToDateTime(TimeOnly.MinValue);
        set => PausaHasta = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public string OficialActualTexto => Gestion?.NombreOficial ?? "Sin oficial asignado";

    partial void OnGestionChanged(GestionCarteraDto? value) => OnPropertyChanged(nameof(OficialActualTexto));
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
        ObtenerError(nameof(PausaDesde)) is null
        && ObtenerError(nameof(PausaHasta)) is null
        && ObtenerError(nameof(MotivoPausa)) is null;

    private bool PuedeAplicarCargoCredito() =>
        ObtenerError(nameof(CargoCreditoCatalogoId)) is null
        && ObtenerError(nameof(CargoCreditoMonto)) is null
        && ObtenerError(nameof(CargoCreditoCuota)) is null;

    private bool PuedeRegistrarBuro() =>
        ObtenerError(nameof(BuroFuente)) is null
        && ObtenerError(nameof(BuroScore)) is null;

    private bool PuedeReasignarOficial() =>
        ObtenerError(nameof(NuevoOficialId)) is null
        && ObtenerError(nameof(MotivoReasignacion)) is null;

    private bool PuedeReasignarCartera() =>
        ObtenerError(nameof(CarteraOrigenId)) is null
        && ObtenerError(nameof(CarteraDestinoId)) is null
        && ObtenerError(nameof(MotivoReasignacionCartera)) is null;

    private bool ValidarPausa()
    {
        bool valido = ValidarRequerido(MotivoPausa, nameof(MotivoPausa), "motivo de la pausa");

        if (PausaDesde is null || PausaHasta is null)
        {
            AsignarError(nameof(PausaDesde), PausaDesde is null ? "Seleccione la fecha inicial." : null);
            AsignarError(nameof(PausaHasta), PausaHasta is null ? "Seleccione la fecha final." : null);
            return false;
        }

        if (PausaHasta < PausaDesde)
        {
            AsignarError(nameof(PausaDesde), "La fecha fin no puede ser anterior al inicio.");
            AsignarError(nameof(PausaHasta), null);
            return false;
        }

        AsignarError(nameof(PausaDesde), null);
        AsignarError(nameof(PausaHasta), null);
        return valido;
    }

    private bool ValidarCargoCredito()
    {
        var catalogo = CargosCatalogo.FirstOrDefault(c => c.Id == CargoCreditoCatalogoId);
        bool valido = catalogo is not null;
        AsignarError(nameof(CargoCreditoCatalogoId), valido ? null : "Seleccione un cargo del catálogo.");

        if (CargoCreditoMonto is null or <= 0)
        {
            AsignarError(nameof(CargoCreditoMonto), "El monto del cargo debe ser mayor a $ 0.00.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(CargoCreditoMonto), null);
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
        bool valido = NuevoOficialId is not null && NuevoOficialId != Guid.Empty;
        AsignarError(nameof(NuevoOficialId), valido ? null : "Seleccione el nuevo oficial.");
        valido &= ValidarRequerido(MotivoReasignacion, nameof(MotivoReasignacion), "motivo de la reasignación");
        return valido;
    }

    private bool ValidarTraspaso()
    {
        bool valido = CarteraOrigenId is not null && CarteraOrigenId != Guid.Empty;
        AsignarError(nameof(CarteraOrigenId), valido ? null : "Seleccione el oficial origen.");
        bool destinoOk = CarteraDestinoId is not null && CarteraDestinoId != Guid.Empty;
        AsignarError(nameof(CarteraDestinoId), destinoOk ? null : "Seleccione el oficial destino.");
        valido &= destinoOk;
        valido &= ValidarRequerido(MotivoReasignacionCartera, nameof(MotivoReasignacionCartera), "motivo del traspaso");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrarPausa))]
    private async Task RegistrarPausaAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarPausa())
        {
            RegistrarPausaCommand.NotifyCanExecuteChanged();
            return;
        }

        var pausaDesde = PausaDesde;
        var pausaHasta = PausaHasta;
        if (pausaDesde is null || pausaHasta is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new RegistrarPausaMora(
                Credito.Id, pausaDesde.Value, pausaHasta.Value,
                MotivoPausa.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Pausa de mora registrada. El proceso diario no subirá el peldaño en ese rango.");
            MotivoPausa = string.Empty;
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando pausa de mora...");
    }

    [RelayCommand(CanExecute = nameof(PuedeAplicarCargoCredito))]
    private async Task AplicarCargoCreditoAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarCargoCredito())
        {
            AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
            return;
        }

        var catalogo = CargosCatalogo.First(c => c.Id == CargoCreditoCatalogoId);

        if (!Enum.TryParse<TipoCargoCredito>(CargoCreditoTipo, out var tipo))
        {
            _navigationStore.ShowError("Tipo de cargo inválido.");
            return;
        }

        if (!Enum.TryParse<MomentoCargoCredito>(CargoCreditoMomento, out var momento))
        {
            _navigationStore.ShowError("Momento del cargo inválido.");
            return;
        }

        if (momento == MomentoCargoCredito.Cuota && CargoCreditoCuota <= 0)
        {
            _navigationStore.ShowError("El cargo por cuota exige número de cuota.");
            return;
        }

        var monto = CargoCreditoMonto;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AplicarCargoCredito(
                Credito.Id, catalogo.Id, catalogo.Nombre, tipo, momento,
                montoValor, UsuarioActual(),
                momento == MomentoCargoCredito.Cuota ? CargoCreditoCuota : null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Cargo '{catalogo.Nombre}' aplicado al crédito.");
            CargoCreditoMonto = null;
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Aplicando cargo al crédito...");
    }

    [RelayCommand]
    private async Task AnularCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        _navigationStore.ShowConfirmation(
            title: "Anular cargo del crédito",
            message: "¿Confirma anular el cargo? Solo cargos pendientes.",
            confirmText: "Anular",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAnularCargoCreditoAsync(creditoId, indice, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarAnularCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AnularCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Cargo del crédito anulado.");
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task ExonerarCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        _navigationStore.ShowConfirmation(
            title: "Exonerar cargo del crédito",
            message: "¿Confirma exonerar el cargo? Solo cargos pendientes.",
            confirmText: "Exonerar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarExonerarCargoCreditoAsync(creditoId, indice, token)),
            isDanger: false);
        await Task.CompletedTask;
    }

    private async Task EjecutarExonerarCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ExonerarCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Cargo del crédito exonerado.");
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrarBuro))]
    private async Task RegistrarBuroAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarBuro())
        {
            RegistrarBuroCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new RegistrarVerificacionBuro(
                Credito.Id, BuroFuente.Trim(), BuroScore, BuroRespuesta, BuroScoreMinimo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Verificación de buró registrada.");
            BuroRespuesta = null;
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando verificación de buró...");
    }

    [RelayCommand(CanExecute = nameof(PuedeReasignarOficial))]
    private async Task ReasignarOficialAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarReasignacionOficial())
        {
            ReasignarOficialCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ReasignarOficial(
                Credito.Id, NuevoOficialId, MotivoReasignacion.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Oficial del crédito reasignado.");
            MotivoReasignacion = string.Empty;
            await CargarGestionAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Reasignando oficial...");
    }

    [RelayCommand(CanExecute = nameof(PuedeReasignarCartera))]
    private async Task ReasignarCarteraAsync(CancellationToken ct)
    {
        if (!ValidarTraspaso())
        {
            ReasignarCarteraCommand.NotifyCanExecuteChanged();
            return;
        }

        var origen = CarteraOrigenId;
        var destino = CarteraDestinoId;
        if (origen is null || destino is null)
        {
            return;
        }

        Guid origenValor = origen.Value;
        Guid destinoValor = destino.Value;
        var motivo = MotivoReasignacionCartera.Trim();
        _navigationStore.ShowConfirmation(
            title: "Traspasar cartera",
            message: "¿Confirma mover todos los créditos activos del oficial origen al destino?",
            confirmText: "Traspasar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReasignacionCarteraAsync(origenValor, destinoValor, motivo, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarReasignacionCarteraAsync(Guid origen, Guid destino, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ReasignarCartera(origen, destino, motivo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Cartera traspasada: {r.Valor} crédito(s) movidos.");
            MotivoReasignacionCartera = string.Empty;
            await CargarCarteraVencidaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Traspasando cartera...");
    }

    private async Task CargarGestionAsync(CancellationToken ct)
    {
        Gestion = null;
        if (Credito is null)
        {
            return;
        }

        var g = await _mediador.Send(new ObtenerGestionCartera(Credito.Id), ct);
        if (g.EsExitoso)
        {
            Gestion = g.Valor;
        }

        var p = await _mediador.Send(new ListarPersonal(SoloActivos: true, SoloOficiales: true), ct);
        if (p.EsExitoso)
        {
            Oficiales.Clear();
            foreach (var o in p.Valor)
            {
                Oficiales.Add(o);
            }
        }

        var c = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
        if (c.EsExitoso)
        {
            CargosCatalogo.Clear();
            foreach (var cargo in c.Valor)
            {
                CargosCatalogo.Add(cargo);
            }

            if (CargoCreditoCatalogoId == Guid.Empty && CargosCatalogo.Count > 0)
            {
                CargoCreditoCatalogoId = CargosCatalogo[0].Id;
            }
        }
    }
}
