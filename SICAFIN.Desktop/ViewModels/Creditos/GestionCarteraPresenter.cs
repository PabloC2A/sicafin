using MediatR;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed record OpcionCargoCredito(string Codigo, string Nombre);

/// <summary>
/// Gestión de cartera: pausas de mora, cargos al crédito, verificación de
/// buró y reasignación de oficial/cartera.
/// </summary>
public sealed partial class GestionCarteraPresenter : AccionCarteraPresenter
{
    private long _revisionCargaGestion;
    public bool PuedeGestionarCredito => PuedeUsarCredito && Sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar);

    public void NotificarDisponibilidad()
    {
        OnPropertyChanged(nameof(PuedeGestionarCredito));
        RegistrarPausaCommand.NotifyCanExecuteChanged(); AplicarCargoCreditoCommand.NotifyCanExecuteChanged();
        RegistrarBuroCommand.NotifyCanExecuteChanged(); ReasignarOficialCommand.NotifyCanExecuteChanged();
        ReasignarCarteraCommand.NotifyCanExecuteChanged(); AnularCargoCreditoCommand.NotifyCanExecuteChanged();
        ExonerarCargoCreditoCommand.NotifyCanExecuteChanged();
    }


    public GestionCarteraPresenter(IMediator mediador, SesionActual sesion,
        NavigationStore navigationStore, IContextoAccionesCartera contexto)
        : base(mediador, sesion, navigationStore, contexto)
    {
    }

    [ObservableProperty]
    private GestionCarteraDto? _gestion;

    public ObservableCollection<PersonalDto> Oficiales { get; } = [];
    public ObservableCollection<CargoDto> CargosCatalogo { get; } = [];

    [ObservableProperty] private DateOnly? _pausaDesde;
    [ObservableProperty] private DateOnly? _pausaHasta;
    [ObservableProperty] private bool _pausaDesdeInvalida;
    [ObservableProperty] private bool _pausaHastaInvalida;
    partial void OnPausaDesdeInvalidaChanged(bool value) => RegistrarPausaCommand.NotifyCanExecuteChanged();
    partial void OnPausaHastaInvalidaChanged(bool value) => RegistrarPausaCommand.NotifyCanExecuteChanged();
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

    public IReadOnlyList<OpcionCargoCredito> TiposCargoCredito { get; } =
        [new("Apertura", "Apertura"), new("SeguroDesgravamen", "Seguro de desgravamen"),
         new("MoraCuota", "Mora de cuota"), new("GastoCobranza", "Gasto de cobranza")];
    public IReadOnlyList<OpcionCargoCredito> MomentosCargoCredito { get; } =
        [new("Desembolso", "Al entregar el crédito"), new("Cuota", "En una cuota"), new("Vencimiento", "Al vencer")];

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
    public async Task CargarGestionAsync(CancellationToken ct)
    {
        try { await CargarGestionVigenteAsync(ct); }
        catch (OperationCanceledException) { }
    }

    internal async Task CargarGestionVigenteAsync(CancellationToken ct)
    {
        var revision = ++_revisionCargaGestion;
        var credito = Credito?.Id;
        Gestion = null;
        if (credito is null)
        {
            return;
        }

        var g = await EnviarAsync(new ObtenerGestionCartera(credito.Value), ct);
        if (ct.IsCancellationRequested || revision != _revisionCargaGestion || Credito?.Id != credito) return;
        if (g.EsExitoso)
        {
            Gestion = g.Valor;
        }

        var p = await EnviarAsync(new ListarPersonal(SoloActivos: true, SoloOficiales: true), ct);
        if (ct.IsCancellationRequested || revision != _revisionCargaGestion || Credito?.Id != credito) return;
        if (p.EsExitoso)
        {
            Oficiales.Clear();
            foreach (var o in p.Valor)
            {
                Oficiales.Add(o);
            }
        }

        var c = await EnviarAsync(new ListarCargos(SoloActivos: true), ct);
        if (ct.IsCancellationRequested || revision != _revisionCargaGestion || Credito?.Id != credito) return;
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
    public override void NotificarCreditoActualizado()
    {
        _revisionCargaGestion++;
        Gestion = null;
        base.NotificarCreditoActualizado();
        NotificarDisponibilidad();
    }
}
