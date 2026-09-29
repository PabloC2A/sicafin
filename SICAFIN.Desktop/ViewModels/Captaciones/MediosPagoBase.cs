using CommunityToolkit.Mvvm.ComponentModel;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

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

    protected async Task CargarMediosPagoAsync(IMediator mediador, CancellationToken ct)
    {
        var m = await mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
        if (m.EsExitoso)
        {
            MediosPago.Clear();
            foreach (var medio in m.Valor)
            {
                MediosPago.Add(medio);
            }

            MedioPagoId = MediosPago.FirstOrDefault(x => x.EsEfectivo)?.Id
                ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
        }
    }

    partial void OnMedioPagoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(RequiereBancoYReferencia));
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
