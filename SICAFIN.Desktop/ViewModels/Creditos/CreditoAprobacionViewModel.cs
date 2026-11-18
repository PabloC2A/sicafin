using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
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
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var credito = Credito?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && credito == Credito?.Id;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, contexto, TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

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

    private bool _transicionRegistrada;
    public bool PuedeAprobar => PuedeEditar && !_transicionRegistrada && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar) && Credito?.PuedeAprobarse == true;
    public bool PuedeDesembolsar => PuedeEditar && !_transicionRegistrada && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosDesembolsar) && Credito?.PuedeDesembolsarse == true;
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
        if (IsBusy || _transicionRegistrada || HayErrorCarga || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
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
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarAprobacionAsync(creditoId, numero, token)),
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
        if (IsBusy || _transicionRegistrada || HayErrorCarga || Credito?.Id != creditoId || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new AprobarCredito(creditoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _transicionRegistrada = true;
            _navigationStore.MostrarExito($"Operación {numero} aprobada con éxito. Tabla de amortización generada.", "Crédito aprobado");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Aprobando operación y generando tabla francesa...");
    }

    [RelayCommand(CanExecute = nameof(PuedeRechazar))]
    private async Task RechazarAsync(CancellationToken ct)
    {
        if (IsBusy || _transicionRegistrada || HayErrorCarga || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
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
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarRechazoAsync(creditoId, numero, motivo, token)),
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
        if (IsBusy || _transicionRegistrada || HayErrorCarga || Credito?.Id != creditoId || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosAprobar)) return;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new RechazarCredito(creditoId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _transicionRegistrada = true;
            _navigationStore.MostrarExito($"Solicitud {numero} rechazada.");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando rechazo de la solicitud...");
    }

    [RelayCommand]
    private async Task DesembolsarAsync(CancellationToken ct)
    {
        if (IsBusy || _transicionRegistrada || HayErrorCarga || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosDesembolsar)) return;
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
        var turnoRevisado = medio.EsEfectivo ? TurnoActivo?.Id : null;
        _navigationStore.ShowConfirmation(
            title: "Entrega del crédito",
            message: $"¿Confirma desembolsar $ {monto:N2} de la operación {numero} y activar la cartera?",
            confirmText: "Entregar",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarDesembolsoAsync(creditoId, numero, medio, turnoRevisado, token)),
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
        _revisionCarga++;
        ErrorCarga = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                ErrorCarga = "No se pudo consultar el crédito. Intente nuevamente desde su ficha; los datos previos se conservan si existen.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            ct.ThrowIfCancellationRequested();
            Credito = r.Valor; _transicionRegistrada = false;

            MediosPago.Clear(); MedioPagoDesembolsoId = Guid.Empty;
            var m = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct);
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

            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
        }, ex => { ErrorCarga = "No se pudo completar la consulta del crédito."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task EjecutarDesembolsoAsync(Guid creditoId, string numero, MedioPagoDto medio, Guid? turnoRevisado, CancellationToken ct)
    {
        if (!PuedeDesembolsar || Credito?.Id != creditoId || TokenVida.IsCancellationRequested) return;
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            if (medio.EsEfectivo)
            {
                await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
                if (TurnoActivo is not { EstaAbierto: true } || TurnoActivo.Id != turnoRevisado)
                { _navigationStore.MostrarError("El turno cambió o ya no está abierto. Actualice y revise nuevamente el desembolso."); return; }
            }
            var turnoId = medio.EsEfectivo ? turnoRevisado : null;

            var r = await EnviarAsync(new DesembolsarCredito(creditoId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _transicionRegistrada = true;
            _navigationStore.MostrarExito($"¡Crédito {numero} entregado! Ya puedes cobrar sus cuotas.", "Entrega lista");
            _navigationStore.IrACreditos(creditoId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Entregando el dinero y activando el crédito...");
    }
}
