using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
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
using SICAFIN.Desktop.Navigation.Routes;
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

    [ObservableProperty]
    private MovimientoAporteDto? _ultimoMovimiento;

    [ObservableProperty]
    private Guid _idUltimoMovimiento;

    [ObservableProperty]
    private bool _mostrarRecibo;

    public decimal TotalCalculado => Cuenta != null ? Certificados * Cuenta.ValorNominal : 0m;
    public string MedioPagoResumen => MedioPagoNombre ?? "Sin seleccionar";

    /// <summary>Efectivo elegido sin turno abierto: se avisa antes de operar.</summary>
    public bool NecesitaTurno =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId)?.EsEfectivo == true && TurnoActivo is null;

    public string CajeroActual => _sesion.UsuarioId;

    public string CodigoRecibo => IdUltimoMovimiento == Guid.Empty
        ? string.Empty
        : $"N° {IdUltimoMovimiento.ToString()[..8].ToUpperInvariant()}";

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

    protected override void AlCambiarMedioPago()
    {
        OnPropertyChanged(nameof(NecesitaTurno));
        OnPropertyChanged(nameof(MedioPagoResumen));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmar() => !HasErrors;

    private bool ValidarCertificados()
    {
        return ValidarEnteroPositivo(Certificados, nameof(Certificados), "número de certificados a comprar");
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
            _navigationStore.MostrarError("Sin cuenta de aportes cargada para operar.");
            return;
        }

        if (!Cuenta.EstaActiva)
        {
            _navigationStore.MostrarError($"La cuenta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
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
            _navigationStore.MostrarError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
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
                ("Turno de caja:", TurnoActivo != null ? "Abierto" : "No aplica"),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand]
    private void IrATurno() => _navigationStore.IrATurno();

    /// <summary>Atajo de digitación: pone una cantidad redonda sugerida.</summary>
    [RelayCommand]
    private void PonerCantidad(string? cantidad)
    {
        if (int.TryParse(cantidad, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var valor) && valor > 0)
        {
            Certificados = valor;
        }
    }

    [RelayCommand]
    private void NuevaOperacion()
    {
        MostrarRecibo = false;
        UltimoMovimiento = null;
        IdUltimoMovimiento = Guid.Empty;
        Certificados = 1;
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
                _navigationStore.MostrarError("El socio no posee cuentas de aportación registradas.");
                return;
            }

            await CargarMediosPagoAsync(_mediador, ct);

            await CargarTurnoAsync(_mediador, ct);
            OnPropertyChanged(nameof(NecesitaTurno));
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

            // Comprobante: recarga de solo lectura para mostrar lo aplicado.
            var det = await _mediador.Send(new ListarCuentasAporte(socioId), ct);
            if (det.EsExitoso)
            {
                Cuenta = det.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(numero, StringComparison.OrdinalIgnoreCase))
                    ?? det.Valor.FirstOrDefault(c => c.EstaActiva);
                UltimoMovimiento = Cuenta?.Movimientos is { Count: > 0 } movimientos ? movimientos[^1] : null;
            }

            IdUltimoMovimiento = r.Valor;
            MostrarRecibo = true;
        }, _navigationStore.MostrarErrorInesperado);
    }
}
