using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Compra de certificados en ventanilla. Respeta la Regla de Ventanilla.
/// </summary>
public sealed partial class AporteCompraViewModel : MediosPagoBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private int _certificados = 1;

    public decimal TotalCalculado => Cuenta != null ? Certificados * Cuenta.ValorNominal : 0m;

    public AporteCompraViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando compra de certificados...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCertificadosChanged(int value)
    {
        OnPropertyChanged(nameof(TotalCalculado));
        RevalidarSiTieneError(nameof(Certificados), ValidarCertificados);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaChanged(CuentaAporteDto? value) => OnPropertyChanged(nameof(TotalCalculado));

    protected override void AlCambiarMedioPago() => ConfirmarCommand.NotifyCanExecuteChanged();

    private bool PuedeConfirmar() => !HasErrors;

    private bool ValidarCertificados()
    {
        bool valido = Certificados > 0;
        AsignarError(nameof(Certificados), valido ? null : "La cantidad de certificados a comprar debe ser mayor a 0.");
        return valido;
    }

    public void Inicializar(AporteCuentaParams parametros)
    {
        IniciarCarga(ct => CargarAsync(parametros, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.ShowError("Sin cuenta de aportes cargada para operar.");
            return;
        }

        if (!Cuenta.EstaActiva)
        {
            _navigationStore.ShowError($"La cuenta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }

        bool valido = ValidarCertificados();
        valido &= ValidarMedioPago();
        valido &= ValidarReferencia();
        if (!valido)
        {
            ConfirmarCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.First(m => m.Id == MedioPagoId);
        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var socioId = Cuenta.ClienteId;
        var cantidad = Certificados;
        var total = TotalCalculado;
        _navigationStore.ShowConfirmation(
            title: "Compra de certificados",
            message: $"¿Confirma la compra de {cantidad} certificado(s) por $ {total:N2}?",
            confirmText: "Confirmar compra",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAsync(numero, socioId, cantidad, medio, token)),
            isDanger: false,
            details:
            [
                ("Cuenta:", numero),
                ("Certificados:", cantidad.ToString(CultureInfo.InvariantCulture)),
                ("Total:", $"$ {total:N2}"),
                ("Medio de pago:", medio.Nombre),
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "N/A"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void Volver()
    {
        if (Cuenta is null)
        {
            _navigationStore.IrAAportes();
            return;
        }

        _navigationStore.IrAAportes(Cuenta.ClienteId);
    }

    private async Task CargarAsync(AporteCuentaParams parametros, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarCuentasAporte(parametros.SocioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.FirstOrDefault(c => c.EstaActiva)
                ?? (r.Valor.Count > 0 ? r.Valor[0] : null);
            if (Cuenta is null)
            {
                _navigationStore.ShowError("El socio no posee cuentas de aportación registradas.");
                return;
            }

            await CargarMediosPagoAsync(_mediador, ct);

            await CargarTurnoAsync(_mediador, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarAsync(string numero, Guid socioId, int cantidad, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = TurnoIdParaEfectivo(medio.EsEfectivo);

            var r = await _mediador.Send(new ComprarCertificados(
                Cuenta!.Id, cantidad, medio.Id, usuarioId, turnoId,
                string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"¡Compra de {cantidad} certificado(s) registrada con éxito!");
            _navigationStore.IrAAportes(socioId);
        }, _navigationStore.MostrarErrorInesperado);
    }
}
