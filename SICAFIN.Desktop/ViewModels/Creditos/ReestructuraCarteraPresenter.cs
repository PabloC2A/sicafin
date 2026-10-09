using MediatR;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Reestructuración con principio de cuatro ojos: solicitud, aprobación,
/// rechazo y aplicación (recalcula la tabla de amortización sobre el saldo).
/// </summary>
public sealed partial class ReestructuraCarteraPresenter : AccionCarteraPresenter
{
    private long _revisionCargaSolicitudes;

    public ReestructuraCarteraPresenter(IMediator mediador, SesionActual sesion,
        NavigationStore navigationStore, IContextoAccionesCartera contexto)
        : base(mediador, sesion, navigationStore, contexto)
    {
    }

    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;

    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    public ObservableCollection<SolicitudReestructuraDto> Solicitudes { get; } = [];

    partial void OnMotivoReestructuraChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoReestructura), ValidarMotivoReestructura);
        SolicitarReestructuraCommand.NotifyCanExecuteChanged();
    }

    partial void OnMotivoRechazoChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoRechazo), ValidarMotivoRechazo);
        RechazarSolicitudCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeSolicitarReestructura() => ObtenerError(nameof(MotivoReestructura)) is null;

    private bool PuedeRechazarSolicitud() => ObtenerError(nameof(MotivoRechazo)) is null;

    private bool ValidarMotivoReestructura()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoReestructura);
        AsignarError(
            nameof(MotivoReestructura),
            valido ? null : "Debe ingresar la justificación técnica de la reestructuración.");
        return valido;
    }

    private bool ValidarMotivoRechazo()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoRechazo);
        AsignarError(
            nameof(MotivoRechazo),
            valido ? null : "Escriba el motivo del rechazo antes de rechazar la solicitud.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeSolicitarReestructura))]
    private async Task SolicitarReestructuraAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            Navigation.MostrarError("Consulte un crédito activo primero.");
            return;
        }

        if (!Credito.PuedeReestructurarse)
        {
            Navigation.MostrarError($"El crédito está en estado '{Credito.Estado}'. Solo se reestructuran créditos activos con saldo.");
            return;
        }

        if (!ValidarMotivoReestructura())
        {
            SolicitarReestructuraCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await Mediador.Send(new SolicitarReestructura(
                Credito.Id, TipoReestructura.ExtensionPlazo, MesesExtra, MesesGracia,
                null, MotivoReestructura.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).");
            MotivoReestructura = string.Empty;
            await CargarSolicitudesAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Enviando solicitud de reestructura a gerencia...");
    }

    [RelayCommand]
    private async Task AprobarSolicitudAsync(Guid solicitudId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await Mediador.Send(new AprobarReestructura(solicitudId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Solicitud aprobada. Ahora puede presionar 'Aplicar' para recalcular las cuotas sobre el saldo.");
            await CargarSolicitudesAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Aprobando solicitud de reestructura...", tragarCancelacion: false);
    }

    [RelayCommand(CanExecute = nameof(PuedeRechazarSolicitud))]
    private async Task RechazarSolicitudAsync(Guid solicitudId)
    {
        if (!ValidarMotivoRechazo())
        {
            RechazarSolicitudCommand.NotifyCanExecuteChanged();
            return;
        }

        var motivo = MotivoRechazo.Trim();
        Navigation.ShowConfirmation(
            title: "Rechazar reestructura",
            message: "¿Confirma rechazar la solicitud de reestructuración? Esta decisión es definitiva.",
            confirmText: "Rechazar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarRechazoAsync(solicitudId, motivo, token)),
            isDanger: true,
            details:
            [
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoAsync(Guid solicitudId, string motivo, CancellationToken ct)
    {
        Navigation.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await Mediador.Send(new RechazarReestructura(solicitudId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Solicitud de reestructuración rechazada.");
            MotivoRechazo = string.Empty;
            await CargarSolicitudesAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Rechazando solicitud de reestructura...");
    }

    [RelayCommand]
    private async Task AplicarSolicitudAsync(Guid solicitudId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await Mediador.Send(new AplicarReestructura(solicitudId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("¡Reestructuración aplicada exitosamente! Se generaron las nuevas cuotas y se preservó el histórico.");
            if (Credito != null)
            {
                var recarga = await Mediador.Send(new ObtenerCredito(Credito.Id), ct);
                if (recarga.EsExitoso)
                {
                    Contexto.ActualizarCredito(recarga.Valor);
                }
            }

            await CargarSolicitudesAsync(ct);
            await Contexto.RecargarGestionAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Regenerando tabla de amortización sobre el saldo de capital...", tragarCancelacion: false);
    }

    public async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        var revision = ++_revisionCargaSolicitudes;
        var credito = Credito?.Id;
        Solicitudes.Clear();
        if (credito is null)
        {
            return;
        }

        var s = await Mediador.Send(new ListarSolicitudesReestructura(credito.Value), ct);
        if (ct.IsCancellationRequested || revision != _revisionCargaSolicitudes || Credito?.Id != credito) return;
        if (s.EsExitoso)
        {
            foreach (var sol in s.Valor.OrderByDescending(sol => sol.Id == Contexto.SolicitudAvisoId))
            {
                Solicitudes.Add(sol);
            }
        }
    }
    public override void NotificarCreditoActualizado()
    {
        _revisionCargaSolicitudes++;
        Solicitudes.Clear();
        base.NotificarCreditoActualizado();
    }
}
