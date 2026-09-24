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
    partial void OnPausaDesdeChanged(DateOnly? value) => OnPropertyChanged(nameof(PausaDesdeFecha));
    partial void OnPausaHastaChanged(DateOnly? value) => OnPropertyChanged(nameof(PausaHastaFecha));

    [RelayCommand]
    private async Task RegistrarPausaAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (PausaDesde is null || PausaHasta is null)
        {
            _navigationStore.ShowError("Seleccione el rango de fechas de la pausa.");
            return;
        }

        if (PausaHasta < PausaDesde)
        {
            _navigationStore.ShowError("La fecha fin no puede ser anterior al inicio.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoPausa))
        {
            _navigationStore.ShowError("El motivo de la pausa es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando pausa de mora...";
            var r = await _mediador.Send(new RegistrarPausaMora(
                Credito.Id, PausaDesde.Value, PausaHasta.Value,
                MotivoPausa.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Pausa de mora registrada. El proceso diario no subirá el peldaño en ese rango.");
            MotivoPausa = string.Empty;
            await CargarGestionAsync(ct);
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
    private async Task AplicarCargoCreditoAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        var catalogo = CargosCatalogo.FirstOrDefault(c => c.Id == CargoCreditoCatalogoId);
        if (catalogo is null)
        {
            _navigationStore.ShowError("Seleccione un cargo del catálogo.");
            return;
        }

        if (CargoCreditoMonto is null or <= 0)
        {
            _navigationStore.ShowError("El monto del cargo debe ser mayor a $ 0.00.");
            return;
        }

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

        try
        {
            Ocupado = true;
            BusyMessage = "Aplicando cargo al crédito...";
            var r = await _mediador.Send(new AplicarCargoCredito(
                Credito.Id, catalogo.Id, catalogo.Nombre, tipo, momento,
                CargoCreditoMonto.Value, UsuarioActual(),
                momento == MomentoCargoCredito.Cuota ? CargoCreditoCuota : null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess($"Cargo '{catalogo.Nombre}' aplicado al crédito.");
            CargoCreditoMonto = null;
            await CargarGestionAsync(ct);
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

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AnularCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Cargo del crédito anulado.");
            await CargarGestionAsync(ct);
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

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ExonerarCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Cargo del crédito exonerado.");
            await CargarGestionAsync(ct);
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
    private async Task RegistrarBuroAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (string.IsNullOrWhiteSpace(BuroFuente))
        {
            _navigationStore.ShowError("Indique la fuente (central de riesgo).");
            return;
        }

        if (BuroScore is < 0 or > 1000)
        {
            _navigationStore.ShowError("El score debe estar entre 0 y 1000.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando verificación de buró...";
            var r = await _mediador.Send(new RegistrarVerificacionBuro(
                Credito.Id, BuroFuente.Trim(), BuroScore, BuroRespuesta, BuroScoreMinimo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Verificación de buró registrada.");
            BuroRespuesta = null;
            await CargarGestionAsync(ct);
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
    private async Task ReasignarOficialAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Consulte un crédito primero.");
            return;
        }

        if (NuevoOficialId is null || NuevoOficialId == Guid.Empty)
        {
            _navigationStore.ShowError("Seleccione el nuevo oficial.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReasignacion))
        {
            _navigationStore.ShowError("El motivo de la reasignación es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Reasignando oficial...";
            var r = await _mediador.Send(new ReasignarOficial(
                Credito.Id, NuevoOficialId, MotivoReasignacion.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess("Oficial del crédito reasignado.");
            MotivoReasignacion = string.Empty;
            await CargarGestionAsync(ct);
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
    private async Task ReasignarCarteraAsync(CancellationToken ct)
    {
        if (CarteraOrigenId is null || CarteraOrigenId == Guid.Empty)
        {
            _navigationStore.ShowError("Seleccione el oficial origen.");
            return;
        }

        if (CarteraDestinoId is null || CarteraDestinoId == Guid.Empty)
        {
            _navigationStore.ShowError("Seleccione el oficial destino.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReasignacionCartera))
        {
            _navigationStore.ShowError("El motivo del traspaso de cartera es obligatorio.");
            return;
        }

        var origen = CarteraOrigenId.Value;
        var destino = CarteraDestinoId.Value;
        var motivo = MotivoReasignacionCartera.Trim();
        _navigationStore.ShowConfirmation(
            title: "Traspasar cartera",
            message: "¿Confirma mover todos los créditos activos del oficial origen al destino?",
            confirmText: "Traspasar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReasignacionCarteraAsync(origen, destino, motivo, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarReasignacionCarteraAsync(Guid origen, Guid destino, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Traspasando cartera...";
            var r = await _mediador.Send(new ReasignarCartera(origen, destino, motivo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess($"Cartera traspasada: {r.Valor} crédito(s) movidos.");
            MotivoReasignacionCartera = string.Empty;
            await CargarCarteraVencidaAsync(ct);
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
