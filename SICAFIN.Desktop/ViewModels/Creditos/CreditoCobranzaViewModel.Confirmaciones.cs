using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditoCobranzaViewModel
{
    private bool _requiereRecarga;
    public bool PuedeUsarCredito => Credito is not null && !IsBusy && !HayErrorCarga && !_requiereRecarga;
    public bool DatosReciboDisponibles => UltimoCobro is not null;
    public bool MostrarCabeceraCredito => Credito is not null && (!MostrarRecibo || DatosReciboDisponibles);
    public decimal MontoRecibido { get; private set; }
    partial void OnMostrarReciboChanged(bool value)
    { OnPropertyChanged(nameof(MostrarCabeceraCredito)); NotificarAccionesDisponibles(); }
    partial void OnUltimoCobroChanged(SICAFIN.Application.Creditos.Dtos.TransaccionDto? value)
    { OnPropertyChanged(nameof(DatosReciboDisponibles)); OnPropertyChanged(nameof(MostrarCabeceraCredito)); OnPropertyChanged(nameof(CodigoRecibo)); }

    private IAsyncRelayCommand CrearConfirmacionCobranza(IRequest<Resultado<Guid>> comando, Guid creditoId, string permiso,
        Func<CancellationToken, Task> alGuardar, Guid? turnoRevisado = null)
    {
        bool registrada = false;
        return CrearConfirmacionVigente(async ct =>
        {
            if (registrada || !PuedeUsarCredito || TokenVida.IsCancellationRequested || Credito?.Id != creditoId || !_sesion.Tiene(permiso)) return;
            await EjecutarOperacionAsync(async () =>
            {
                if (turnoRevisado.HasValue)
                {
                    await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                    if (TurnoActivo is not { EstaAbierto: true } || TurnoActivo.Id != turnoRevisado)
                    { _navigationStore.MostrarError("El turno cambió o ya no está abierto. Actualice y revise nuevamente la operación."); return; }
                }
                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    if ((comando is ReversarPagoCredito or ReembolsarFavor) && r.Errores.Any(e => e.Codigo == "CONFLICT"))
                        ErrorCarga = "Los datos cambiaron durante la operación. Vuelva al crédito y abra Cobranza para revisarlos.";
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }
                registrada = true; _requiereRecarga = true; _navigationStore.CloseModal();
                await alGuardar(ct);
            }, ex =>
            {
                if (registrada) ErrorCarga = "La operación se registró. No se pudo actualizar su detalle; consulte la ficha antes de operar de nuevo.";
                _navigationStore.MostrarErrorInesperado(ex);
            });
        });
    }
}
