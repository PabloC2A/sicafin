using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

/// <summary>
/// Gestión integral de Captaciones / Cuentas de Ahorros:
/// - Ficha de Libreta y consulta histórica de movimientos
/// - Apertura formal de cuenta vinculada a socio y producto SEPS
/// - Operaciones de ventanilla (Depósitos y Retiros con validación de caja)
/// - Mantenimiento financiero (Capitalización de interés devengado y cargos)
/// </summary>
public sealed partial class AhorrosViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    // --- Control de Navegación y Modos de la Pantalla ---
    [ObservableProperty]
    private bool _mostrarFichaCuenta = true;

    [ObservableProperty]
    private bool _mostrarFormularioApertura;

    [ObservableProperty]
    private bool _mostrarOperacionVentanilla;

    [ObservableProperty]
    private bool _mostrarMantenimiento;

    // --- Estado de Carga y Alertas ---
    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string _mensajeCarga = "Procesando...";

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    public bool IsBusy => Ocupado;
    public string BusyMessage => MensajeCarga;

    // --- Modo 0: Consulta y Ficha de Libreta ---
    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    [ObservableProperty]
    private ProductoAhorroDto? _productoCuenta;

    public ObservableCollection<CuentaAhorroDto> CuentasDelCliente { get; } = [];
    public ObservableCollection<MovimientoAhorroDto> Movimientos { get; } = [];

    // --- Modo 1: Apertura de Cuenta ---
    [ObservableProperty]
    private ClienteDto? _clienteApertura;

    [ObservableProperty]
    private ProductoAhorroDto? _productoApertura;

    [ObservableProperty]
    private decimal _montoDepositoInicial;

    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    // --- Modo 2: Operación de Ventanilla (Depósito / Retiro) ---
    [ObservableProperty]
    private bool _esDeposito = true;

    [ObservableProperty]
    private decimal _montoOperacion;

    [ObservableProperty]
    private MedioPagoDto? _medioPagoSeleccionado;

    [ObservableProperty]
    private string? _referenciaOperacion;

    [ObservableProperty]
    private string? _bancoOperacion;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public bool RequiereBancoYReferencia => MedioPagoSeleccionado != null && !MedioPagoSeleccionado.EsEfectivo;
    public bool PuedeOperar => Cuenta != null && Cuenta.Estado == "Activa";

    partial void OnMedioPagoSeleccionadoChanged(MedioPagoDto? value)
    {
        OnPropertyChanged(nameof(RequiereBancoYReferencia));
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(PuedeOperar));
    }

    // --- Modo 3: Capitalización y Mantenimiento ---
    [ObservableProperty]
    private int _diasInteres = 30;

    [ObservableProperty]
    private decimal _montoCargo;

    [ObservableProperty]
    private string _conceptoCargo = "Gasto administrativo";

    // --- Constructores ---
    public AhorrosViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = InicializarCatalogosAsync(CancellationToken.None);
        }
    }

    public AhorrosViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    public void ActivarModo(int modo)
    {
        MostrarFichaCuenta = (modo == 0);
        MostrarFormularioApertura = (modo == 1);
        MostrarOperacionVentanilla = (modo == 2 || modo == 3);
        MostrarMantenimiento = (modo == 4);

        if (modo == 2) EsDeposito = true;
        if (modo == 3) EsDeposito = false;

        Error = null;
        Aviso = null;
    }

    // =========================================================================
    // COMANDOS DE NAVEGACIÓN Y APERTURA DE MODOS
    // =========================================================================

    [RelayCommand]
    public void IrAConsulta() => ActivarModo(0);

    [RelayCommand]
    public void IrAApertura()
    {
        ActivarModo(1);
        _ = CargarProductosAhorroAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrADeposito()
    {
        ActivarModo(2);
        _ = CargarTurnoYMediosAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrARetiro()
    {
        ActivarModo(3);
        _ = CargarTurnoYMediosAsync(CancellationToken.None);
    }

    [RelayCommand]
    public void IrAMantenimiento() => ActivarModo(4);

    // =========================================================================
    // INICIALIZACIÓN Y CATÁLOGOS
    // =========================================================================

    private async Task InicializarCatalogosAsync(CancellationToken ct)
    {
        await CargarProductosAhorroAsync(ct);
        await CargarTurnoYMediosAsync(ct);
    }

    public async Task CargarProductosAhorroAsync(CancellationToken ct)
    {
        if (ProductosAhorro.Count > 0) return;

        try
        {
            var r = await _mediador.Send(new ListarProductosAhorro(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                ProductosAhorro.Clear();
                foreach (var p in r.Valor) ProductosAhorro.Add(p);
                ProductoApertura = ProductosAhorro.FirstOrDefault();
            }
        }
        catch { }
    }

    public async Task CargarTurnoYMediosAsync(CancellationToken ct)
    {
        try
        {
            if (MediosPago.Count == 0)
            {
                var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
                if (m.EsExitoso)
                {
                    MediosPago.Clear();
                    foreach (var medio in m.Valor) MediosPago.Add(medio);
                    MedioPagoSeleccionado = MediosPago.FirstOrDefault(x => x.EsEfectivo) ?? MediosPago.FirstOrDefault();
                }
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch { }
    }

    // =========================================================================
    // 1. CONSULTA Y FICHA DE LIBRETA
    // =========================================================================

    [RelayCommand]
    private async Task BuscarCuentaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCuenta))
        {
            _navigationStore?.ShowError("Ingrese un número de cuenta (ej: AHO-01-000001) para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Consultando libreta de ahorros...";
            var numero = BusquedaNumeroCuenta.Trim();
            var r = await _mediador.Send(new ObtenerCuentaAhorro(numero), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            await CargarDatosCompletosCuentaAsync(r.Valor, ct);
            ActivarModo(0);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al consultar cuenta: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarDatosCompletosCuentaAsync(CuentaAhorroDto dto, CancellationToken ct)
    {
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;

        Movimientos.Clear();
        foreach (var mov in dto.Movimientos.OrderByDescending(m => m.Fecha))
        {
            Movimientos.Add(mov);
        }

        try
        {
            var rCliente = await _mediador.Send(new ConsultarCliente(dto.ClienteId), ct);
            if (rCliente.EsExitoso) ClienteTitular = rCliente.Valor;

            if (ProductosAhorro.Count == 0) await CargarProductosAhorroAsync(ct);
            ProductoCuenta = ProductosAhorro.FirstOrDefault(p => p.Id == dto.ProductoAhorroId);
        }
        catch { }
    }

    [RelayCommand]
    private void AbrirSelectorClienteConsultaModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            async cliente =>
            {
                ClienteTitular = cliente;
                await CargarCuentasDeClienteAsync(cliente.Id, CancellationToken.None);
            },
            ClienteTitular?.NumeroDocumento ?? string.Empty));
    }

    private async Task CargarCuentasDeClienteAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Listando cuentas del socio...";
            var r = await _mediador.Send(new ListarCuentasAhorro(clienteId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore?.ShowError("El socio seleccionado no posee libretas de ahorro registradas.");
                return;
            }

            CuentasDelCliente.Clear();
            foreach (var c in r.Valor) CuentasDelCliente.Add(c);

            var primera = r.Valor.FirstOrDefault(c => c.Estado == "Activa") ?? r.Valor[0];
            await CargarDatosCompletosCuentaAsync(primera, ct);
            ActivarModo(0);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public async Task SeleccionarCuentaDeListaAsync(CuentaAhorroDto cuentaSeleccionada)
    {
        await CargarDatosCompletosCuentaAsync(cuentaSeleccionada, CancellationToken.None);
    }

    // =========================================================================
    // 2. APERTURA DE CUENTA DE AHORROS
    // =========================================================================

    [RelayCommand]
    private void AbrirSelectorClienteAperturaModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                if (cliente.Estado != "Aprobado" && cliente.Estado != "Activo")
                {
                    _navigationStore.ShowError($"El socio {cliente.NombreCompleto} está en estado '{cliente.Estado}'. Solo se pueden abrir libretas a socios aprobados.");
                    return;
                }
                ClienteApertura = cliente;
            },
            string.Empty));
    }

    [RelayCommand]
    private async Task RegistrarAperturaAsync(CancellationToken ct)
    {
        if (ClienteApertura is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un socio activo para abrir la cuenta de ahorros.");
            return;
        }

        if (ProductoApertura is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un producto de ahorro SEPS.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Generando libreta de ahorros en el sistema...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AbrirCuentaAhorro(
                ClienteApertura.Id, ProductoApertura.Id, usuarioId), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            var nuevaCuentaId = r.Valor;

            // Si se ingresó depósito inicial, registrarlo de inmediato
            if (MontoDepositoInicial > 0)
            {
                await CargarTurnoYMediosAsync(ct);
                var medioEfectivo = MediosPago.FirstOrDefault(m => m.EsEfectivo)?.Id ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
                if (medioEfectivo != Guid.Empty)
                {
                    await _mediador.Send(new DepositarAhorro(
                        nuevaCuentaId, MontoDepositoInicial, medioEfectivo, usuarioId, TurnoActivo?.Id), ct);
                }
            }

            _navigationStore?.ShowSuccess("¡Libreta de ahorro creada exitosamente!", "Apertura Exitosa");

            // Cargar y mostrar la nueva libreta abierta
            var cuentasActualizadas = await _mediador.Send(new ListarCuentasAhorro(ClienteApertura.Id), ct);
            if (cuentasActualizadas.EsExitoso && cuentasActualizadas.Valor.Count > 0)
            {
                var nueva = cuentasActualizadas.Valor.FirstOrDefault(c => c.Id == nuevaCuentaId) ?? cuentasActualizadas.Valor.Last();
                await CargarDatosCompletosCuentaAsync(nueva, ct);
            }

            MontoDepositoInicial = 0;
            ClienteApertura = null;
            ActivarModo(0);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al aperturar cuenta: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    // =========================================================================
    // 3. OPERACIONES DE VENTANILLA: DEPÓSITO Y RETIRO
    // =========================================================================

    [RelayCommand]
    private void EjecutarOperacionVentanilla()
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Seleccione o busque una libreta de ahorros para operar.");
            return;
        }

        if (Cuenta.Estado != "Activa")
        {
            _navigationStore?.ShowError($"La libreta {Cuenta.NumeroCuenta} se encuentra '{Cuenta.Estado}'. No admite movimientos.");
            return;
        }

        if (MontoOperacion <= 0)
        {
            _navigationStore?.ShowError("El monto de la transacción debe ser estrictamente mayor a $ 0.00.");
            return;
        }

        if (MedioPagoSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (MedioPagoSeleccionado.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("Regla de Ventanilla: Todo movimiento de efectivo exige que su turno de caja esté abierto.");
            return;
        }

        if (!MedioPagoSeleccionado.EsEfectivo && string.IsNullOrWhiteSpace(ReferenciaOperacion))
        {
            _navigationStore?.ShowError("Para pagos no en efectivo debe ingresar el número de referencia o comprobante.");
            return;
        }

        if (!EsDeposito && Cuenta.Saldo < MontoOperacion)
        {
            _navigationStore?.ShowError($"Saldo insuficiente. Saldo disponible: $ {Cuenta.Saldo:N2}, monto requerido: $ {MontoOperacion:N2}.");
            return;
        }

        var operacionTexto = EsDeposito ? "Depósito de Ahorros" : "Retiro de Ahorros";
        var confirmText = EsDeposito ? "Confirmar Depósito" : "Confirmar Retiro";

        _navigationStore?.ShowConfirmation(
            title: operacionTexto,
            message: $"¿Está seguro de registrar este {operacionTexto.ToLower()} por un monto de $ {MontoOperacion:N2}?",
            confirmText: confirmText,
            confirmCommand: new AsyncRelayCommand(ConfirmarOperacionVentanillaAsync),
            isDanger: !EsDeposito,
            details:
            [
                ("Libreta:", Cuenta.NumeroCuenta),
                ("Socio Titular:", ClienteTitular?.NombreCompleto ?? "-"),
                ("Monto:", $"$ {MontoOperacion:N2}"),
                ("Medio de Pago:", MedioPagoSeleccionado.Nombre),
                ("Turno de Caja:", TurnoActivo != null ? "Abierto" : "N/A")
            ]);
    }

    private async Task ConfirmarOperacionVentanillaAsync()
    {
        _navigationStore?.CloseModal();

        if (Cuenta is null || MedioPagoSeleccionado is null) return;

        try
        {
            Ocupado = true;
            MensajeCarga = EsDeposito ? "Procesando depósito y asiento contable..." : "Procesando retiro y asiento contable...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = MedioPagoSeleccionado.EsEfectivo ? TurnoActivo?.Id : null;

            if (EsDeposito)
            {
                var r = await _mediador.Send(new DepositarAhorro(
                    Cuenta.Id, MontoOperacion, MedioPagoSeleccionado.Id, usuarioId,
                    turnoId, ReferenciaOperacion, BancoOperacion), CancellationToken.None);

                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess($"Depósito de $ {MontoOperacion:N2} acreditado y contabilizado correctamente.");
            }
            else
            {
                var r = await _mediador.Send(new RetirarAhorro(
                    Cuenta.Id, MontoOperacion, MedioPagoSeleccionado.Id, usuarioId,
                    turnoId, ReferenciaOperacion, BancoOperacion), CancellationToken.None);

                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess($"Retiro de $ {MontoOperacion:N2} debitado y contabilizado correctamente.");
            }

            // Recargar la cuenta con su nuevo saldo y movimientos
            var cuentaActualizada = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), CancellationToken.None);
            if (cuentaActualizada.EsExitoso)
            {
                await CargarDatosCompletosCuentaAsync(cuentaActualizada.Valor, CancellationToken.None);
            }

            MontoOperacion = 0;
            ReferenciaOperacion = null;
            BancoOperacion = null;
            ActivarModo(0);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error en transacción de ventanilla: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    // =========================================================================
    // 4. MANTENIMIENTO, CAPITALIZACIÓN Y CIERRE DE CUENTA
    // =========================================================================

    [RelayCommand]
    private async Task CapitalizarInteresesAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte una libreta primero.");
            return;
        }

        if (DiasInteres <= 0)
        {
            _navigationStore?.ShowError("El período de días a liquidar debe ser mayor a 0.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Devengando y capitalizando intereses con retención SRI...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new CapitalizarInteresConRetencion(
                Cuenta.Id, DiasInteres, usuarioId), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Interés neto capitalizado: $ {r.Valor:N2} (Período: {DiasInteres} días).");

            var cta = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), ct);
            if (cta.EsExitoso) await CargarDatosCompletosCuentaAsync(cta.Valor, ct);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AplicarCargoAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte una libreta primero.");
            return;
        }

        if (MontoCargo <= 0)
        {
            _navigationStore?.ShowError("El monto del cargo debe ser mayor a $ 0.00.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Aplicando cargo administrativo a la libreta...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AplicarCargoAhorro(
                Cuenta.Id, MontoCargo, usuarioId, ConceptoCargo.Trim()), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cargo de $ {MontoCargo:N2} aplicado satisfactoriamente.");
            MontoCargo = 0;

            var cta = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), ct);
            if (cta.EsExitoso) await CargarDatosCompletosCuentaAsync(cta.Valor, ct);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void CerrarCuenta()
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Consulte la libreta a liquidar.");
            return;
        }

        if (Cuenta.Saldo > 0)
        {
            _navigationStore?.ShowError($"Para cerrar la libreta, el saldo debe ser exactamente $ 0.00. Saldo actual: $ {Cuenta.Saldo:N2}. Realice un retiro previo.");
            return;
        }

        _navigationStore?.ShowConfirmation(
            title: "Cierre Definitivo de Libreta",
            message: $"¿Confirma el cierre formal de la cuenta de ahorros {Cuenta.NumeroCuenta}? Esta acción es irreversible.",
            confirmText: "Cerrar Libreta",
            confirmCommand: new AsyncRelayCommand(ConfirmarCierreCuentaAsync),
            isDanger: true,
            details:
            [
                ("Nº Libreta:", Cuenta.NumeroCuenta),
                ("Socio:", ClienteTitular?.NombreCompleto ?? "-"),
                ("Saldo Final:", "$ 0.00")
            ]);
    }

    private async Task ConfirmarCierreCuentaAsync()
    {
        _navigationStore?.CloseModal();

        if (Cuenta is null) return;

        try
        {
            Ocupado = true;
            MensajeCarga = "Ejecutando cierre de cuenta...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new CerrarCuentaAhorro(Cuenta.Id, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Libreta {Cuenta.NumeroCuenta} cerrada formalmente en el sistema.");

            var cta = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), CancellationToken.None);
            if (cta.EsExitoso) await CargarDatosCompletosCuentaAsync(cta.Valor, CancellationToken.None);
        }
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
