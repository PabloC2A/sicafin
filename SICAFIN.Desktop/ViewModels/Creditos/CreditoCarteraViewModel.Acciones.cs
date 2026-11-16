using System;
using System.Threading;
using System.Collections.Generic;
using System.Threading.Tasks;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditoCarteraViewModel
{
    public ReestructuraCarteraPresenter Reestructura { get; }
    public GarantesCarteraPresenter Garantes { get; }
    public GestionCarteraPresenter GestionCredito { get; }

    CancellationToken IContextoAccionesCartera.Vida => TokenVida;
    Func<bool> IContextoAccionesCartera.CapturarVigencia() => CapturarContexto();
    Guid? IContextoAccionesCartera.SolicitudAvisoId => _solicitudAvisoId;
    IReadOnlyList<MedioPagoDto> IContextoAccionesCartera.MediosPago => MediosPago;
    void IContextoAccionesCartera.ActualizarCredito(CreditoDto credito) => Credito = credito;
    void IContextoAccionesCartera.MarcarErrorCredito(string mensaje) => ErrorCredito = mensaje;
    Task IContextoAccionesCartera.RecargarGestionAsync(CancellationToken ct) => GestionCredito.CargarGestionVigenteAsync(ct);
    Task IContextoAccionesCartera.RecargarCarteraAsync(CancellationToken ct) => CargarCarteraVencidaAsync(ct);
    Task IContextoAccionesCartera.EjecutarAccionAsync(Func<Task> operacion, Action<Exception> alFallar, string? mensaje, bool tragarCancelacion)
        => EjecutarOperacionAsync(operacion, alFallar, mensaje, tragarCancelacion);
}
