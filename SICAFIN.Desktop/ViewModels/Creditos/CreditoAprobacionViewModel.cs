using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Aprobación gerencial, rechazo motivado y desembolso con validación de caja.
/// </summary>
public sealed partial class CreditoAprobacionViewModel : TurnoCajaBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    [ObservableProperty]
    private Guid _medioPagoDesembolsoId;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public bool PuedeAprobar => Credito?.PuedeAprobarse == true;
    public bool PuedeDesembolsar => Credito?.PuedeDesembolsarse == true;
    public string MedioDesembolsoResumen => MediosPago.FirstOrDefault(m => m.Id == MedioPagoDesembolsoId)?.Nombre ?? "Sin seleccionar";
    public bool NecesitaTurnoDesembolso =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoDesembolsoId)?.EsEfectivo == true && TurnoActivo is null;

    public CreditoAprobacionViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando crédito...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        OnPropertyChanged(nameof(PuedeAprobar));
        OnPropertyChanged(nameof(PuedeDesembolsar));
    }

    partial void OnMotivoRechazoChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoRechazo), ValidarMotivoRechazo);
        RechazarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMedioPagoDesembolsoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(MedioDesembolsoResumen));
        OnPropertyChanged(nameof(NecesitaTurnoDesembolso));
    }

    private bool PuedeRechazar() => ObtenerError(nameof(MotivoRechazo)) is null;

    private bool ValidarMotivoRechazo()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoRechazo);
        AsignarError(nameof(MotivoRechazo), valido ? null : "Indique por qué se rechaza.");
        return valido;
    }

    public void Inicializar(CreditoParams? parametros)
    {
        if (parametros != null)
        {
            IniciarCarga(ct => CargarAsync(parametros.CreditoId, ct), _navigationStore.MostrarErrorInesperado);
        }
    }

    [RelayCommand]
    private async Task AprobarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.MostrarError("Elija un crédito para aprobar.");
            return;
        }

        if (!Credito.PuedeAprobarse)
        {
            _navigationStore.MostrarError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se aprueban operaciones en estado 'Solicitado'.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var monto = Credito.MontoSolicitado;
        _navigationStore.ShowConfirmation(
            title: "Confirmar aprobación",
            message: $"¿Aprobar la operación {numero} por $ {monto:N2} y generar su plan de pagos?",
            confirmText: "Aprobar crédito",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAprobacionAsync(creditoId, numero, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto solicitado:", $"$ {monto:N2}"),
                ("Plazo:", $"{Credito.PlazoMeses} meses"),
                ("Tasa anual:", $"{Credito.TasaAnual:N2} %"),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAprobacionAsync(Guid creditoId, string numero, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new AprobarCredito(creditoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Operación {numero} aprobada con éxito. Tabla de amortización generada.", "Crédito aprobado");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Aprobando operación y generando tabla francesa...");
    }

    [RelayCommand(CanExecute = nameof(PuedeRechazar))]
    private async Task RechazarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.MostrarError("Elija un crédito para rechazar.");
            return;
        }

        if (!Credito.PuedeAprobarse)
        {
            _navigationStore.MostrarError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se rechazan operaciones en estado 'Solicitado'.");
            return;
        }

        if (!ValidarMotivoRechazo())
        {
            RechazarCommand.NotifyCanExecuteChanged();
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var motivo = MotivoRechazo.Trim();
        _navigationStore.ShowConfirmation(
            title: "Confirmar rechazo",
            message: $"¿Rechazar la solicitud {numero}? Esta decisión quedará registrada con su motivo.",
            confirmText: "Rechazar solicitud",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarRechazoAsync(creditoId, numero, motivo, token)),
            isDanger: true,
            details:
            [
                ("Operación:", numero),
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoAsync(Guid creditoId, string numero, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new RechazarCredito(creditoId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Solicitud {numero} rechazada.");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando rechazo de la solicitud...");
    }

    [RelayCommand]
    private async Task DesembolsarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.MostrarError("Elija un crédito para entregar.");
            return;
        }

        if (!Credito.PuedeDesembolsarse)
        {
            _navigationStore.MostrarError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se desembolsan créditos previamente aprobados.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoDesembolsoId);
        if (medio is null)
        {
            _navigationStore.MostrarError("No hay formas de pago disponibles para la entrega.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.MostrarError("Para entregar efectivo en ventanilla se necesita un turno de caja abierto.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var monto = Credito.MontoAprobado;
        _navigationStore.ShowConfirmation(
            title: "Entrega del crédito",
            message: $"¿Confirma desembolsar $ {monto:N2} de la operación {numero} y activar la cartera?",
            confirmText: "Entregar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesembolsoAsync(creditoId, numero, medio, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {monto:N2}"),
                ("Forma de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "No aplica"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore.IrACreditos();
            return;
        }

        _navigationStore.IrACreditos(Credito.Id);
    }

    private async Task CargarAsync(Guid creditoId, CancellationToken ct)
    {
        ErrorCarga = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Credito = r.Valor;

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }

                MedioPagoDesembolsoId = MediosPago.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
            }

            await CargarTurnoAsync(_mediador, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarDesembolsoAsync(Guid creditoId, string numero, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = TurnoIdParaEfectivo(medio.EsEfectivo);

            var r = await _mediador.Send(new DesembolsarCredito(creditoId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"¡Crédito {numero} entregado! Ya puedes cobrar sus cuotas.", "Entrega lista");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Entregando el dinero y activando el crédito...");
    }
}
