using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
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
public sealed partial class AporteCompraViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Procesando compra de certificados...";

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private int _certificados = 1;

    [ObservableProperty]
    private Guid _medioPagoId;

    [ObservableProperty]
    private string? _referencia;

    [ObservableProperty]
    private string? _banco;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public decimal TotalCalculado => Cuenta != null ? Certificados * Cuenta.ValorNominal : 0m;

    public bool RequiereBancoYReferencia =>
        MediosPago.FirstOrDefault(m => m.Id == MedioPagoId) is { EsEfectivo: false };

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public AporteCompraViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AporteCompraViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCertificadosChanged(int value) => OnPropertyChanged(nameof(TotalCalculado));

    partial void OnCuentaChanged(CuentaAporteDto? value) => OnPropertyChanged(nameof(TotalCalculado));

    partial void OnMedioPagoIdChanged(Guid value) => OnPropertyChanged(nameof(RequiereBancoYReferencia));

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    public void Inicializar(AporteCuentaParams parametros)
    {
        _ = CargarAsync(parametros, CancellationToken.None);
    }

    [RelayCommand]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Sin cuenta de aportes cargada para operar.");
            return;
        }

        if (Cuenta.Estado != "Activa")
        {
            _navigationStore?.ShowError($"La cuenta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }

        if (Certificados <= 0)
        {
            _navigationStore?.ShowError("La cantidad de certificados a comprar debe ser mayor a 0.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("Regla de Ventanilla: todo movimiento de efectivo exige turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(Referencia))
        {
            _navigationStore?.ShowError("Para pagos no en efectivo ingrese el número de referencia o comprobante.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var clienteId = Cuenta.ClienteId;
        var cantidad = Certificados;
        var total = TotalCalculado;
        _navigationStore?.ShowConfirmation(
            title: "Compra de certificados",
            message: $"¿Confirma la compra de {cantidad} certificado(s) por $ {total:N2}?",
            confirmText: "Confirmar compra",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAsync(numero, clienteId, cantidad, medio, token)),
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
            _navigationStore?.SolicitarNavegacion("Aportes");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Aportes", Cuenta.ClienteId);
    }

    private async Task CargarAsync(AporteCuentaParams parametros, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarCuentasAporte(parametros.ClienteId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.FirstOrDefault(c => c.Estado == "Activa")
                ?? (r.Valor.Count > 0 ? r.Valor[0] : null);
            if (Cuenta is null)
            {
                _navigationStore?.ShowError("El socio no posee cuentas de aportación registradas.");
                return;
            }

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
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

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task EjecutarAsync(string numero, Guid clienteId, int cantidad, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new ComprarCertificados(
                Cuenta!.Id, cantidad, medio.Id, usuarioId, turnoId,
                string.IsNullOrWhiteSpace(Referencia) ? null : Referencia.Trim(),
                string.IsNullOrWhiteSpace(Banco) ? null : Banco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Compra de {cantidad} certificado(s) registrada con éxito!");
            _navigationStore?.SolicitarNavegacion("Aportes", clienteId);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
