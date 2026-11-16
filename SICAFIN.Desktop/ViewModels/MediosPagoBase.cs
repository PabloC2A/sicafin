using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Presentation.Validation;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Operaciones con forma de pago + turno (depósito, retiro, compra, cobro).
/// Centraliza MediosPago/MedioPagoId/Referencia/Banco, sus validaciones y
/// la carga del catálogo. Cambiar aquí aplica a todas las operaciones.
/// </summary>
public abstract partial class MediosPagoBase : TurnoCajaBase
{
    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private string? _referencia;

    [ObservableProperty]
    private string? _banco;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public bool RequiereBancoYReferencia =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId) is { EsEfectivo: false };

    /// <summary>Nombre de la forma elegida, para los resúmenes de confirmación.</summary>
    public string? MedioPagoNombre => MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.Nombre;

    /// <summary>Hook para refrescar CanExecute del comando de cada pantalla.</summary>
    protected virtual void AlCambiarMedioPago()
    {
    }

    protected bool ValidarMedioPago() =>
        ValidarSeleccion(MediosPago.Select(m => m.Id), MedioPagoId, nameof(MedioPagoId), TextosValidacion.ElijaFormaPago);

    protected bool ValidarReferencia()
    {
        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
        return ValidarReferenciaNoEfectivo(Referencia, medio is not null && !medio.EsEfectivo, nameof(Referencia));
    }

    protected Task CargarMediosPagoAsync(IMediator mediador, CancellationToken ct) =>
        CargarMediosPagoAsync(token => mediador.Send(new ListarMediosPago(SoloActivos: true), token), ct);

    protected async Task CargarMediosPagoAsync(Func<CancellationToken, Task<SICAFIN.Domain.Common.Resultado<IReadOnlyList<MedioPagoDto>>>> consulta, CancellationToken ct)
    {
        var resultado = await consulta(ct);
        ct.ThrowIfCancellationRequested();
        if (resultado.EsExitoso)
        {
            MediosPago.Clear();
            foreach (var medio in resultado.Valor) MediosPago.Add(medio);
            MedioPagoId = TurnoCaja.IdEfectivoPorDefecto(MediosPago);
            OnPropertyChanged(nameof(MedioPagoNombre));
        }
    }

    partial void OnMedioPagoIdChanged(Guid value)
    {
        if (MediosPago.FirstOrDefault(m => m.Id == value)?.EsEfectivo == true)
        {
            Referencia = null;
            Banco = null;
        }
        OnPropertyChanged(nameof(RequiereBancoYReferencia));
        OnPropertyChanged(nameof(MedioPagoNombre));
        RevalidarSiTieneError(nameof(MedioPagoId), ValidarMedioPago);
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        AlCambiarMedioPago();
    }

    partial void OnReferenciaChanged(string? value)
    {
        RevalidarSiTieneError(nameof(Referencia), ValidarReferencia);
        AlCambiarMedioPago();
    }
}
