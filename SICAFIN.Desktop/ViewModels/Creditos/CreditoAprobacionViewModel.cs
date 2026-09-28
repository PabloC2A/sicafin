using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Aprobación gerencial, rechazo motivado y desembolso con validación de caja.
/// </summary>
public sealed partial class CreditoAprobacionViewModel : ViewModelBase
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

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public bool PuedeAprobar => Credito?.PuedeAprobarse == true;
    public bool PuedeDesembolsar => Credito?.PuedeDesembolsarse == true;

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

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

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    partial void OnMotivoRechazoChanged(string value)
    {
        RevalidarSiTieneError(nameof(MotivoRechazo), ValidarMotivoRechazo);
        RechazarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRechazar() => ObtenerError(nameof(MotivoRechazo)) is null;

    private bool ValidarMotivoRechazo()
    {
        bool valido = !string.IsNullOrWhiteSpace(MotivoRechazo);
        AsignarError(nameof(MotivoRechazo), valido ? null : "Debe justificar el motivo del rechazo del crédito.");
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
            _navigationStore.ShowError("Seleccione un crédito para aprobar.");
            return;
        }

        if (!Credito.PuedeAprobarse)
        {
            _navigationStore.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se aprueban operaciones en estado 'Solicitado'.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new AprobarCredito(Credito.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Operación {Credito.NumeroCredito} aprobada con éxito. Tabla de amortización generada.", "Crédito Aprobado");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(Credito.Id));
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Aprobando operación y generando tabla francesa...");
    }

    [RelayCommand(CanExecute = nameof(PuedeRechazar))]
    private async Task RechazarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Seleccione un crédito para rechazar.");
            return;
        }

        if (!Credito.PuedeAprobarse)
        {
            _navigationStore.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se rechazan operaciones en estado 'Solicitado'.");
            return;
        }

        if (!ValidarMotivoRechazo())
        {
            RechazarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new RechazarCredito(Credito.Id, MotivoRechazo.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Solicitud {Credito.NumeroCredito} rechazada.");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(Credito.Id));
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando rechazo de la solicitud...");
    }

    [RelayCommand]
    private async Task DesembolsarAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore.ShowError("Seleccione un crédito para desembolsar.");
            return;
        }

        if (!Credito.PuedeDesembolsarse)
        {
            _navigationStore.ShowError($"El crédito se encuentra en estado '{Credito.Estado}'. Solo se desembolsan créditos previamente aprobados.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoDesembolsoId);
        if (medio is null)
        {
            _navigationStore.ShowError("No hay medios de pago disponibles para el desembolso.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("Para desembolsar efectivo en ventanilla se requiere un turno de caja abierto.");
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var monto = Credito.MontoAprobado;
        _navigationStore.ShowConfirmation(
            title: "Desembolso del crédito",
            message: $"¿Confirma desembolsar $ {monto:N2} de la operación {numero} y activar la cartera?",
            confirmText: "Desembolsar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDesembolsoAsync(creditoId, numero, medio, token)),
            isDanger: false,
            details:
            [
                ("Operación:", numero),
                ("Monto:", $"$ {monto:N2}"),
                ("Medio de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "N/A"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(Credito.Id));
    }

    private async Task CargarAsync(Guid creditoId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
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

            var t = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor;
            }
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarDesembolsoAsync(Guid creditoId, string numero, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new DesembolsarCredito(creditoId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"¡Crédito {numero} desembolsado! Ya se encuentra activo para cobro de cuotas.", "Desembolso Exitoso");
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos, new CreditoParams(creditoId));
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desembolsando fondos y activando cartera...");
    }
}
