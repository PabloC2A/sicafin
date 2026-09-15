using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

public sealed partial class AportesViewModel
{
    // --- Modo 0: Consulta / Ficha de Aportes ---
    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    public ObservableCollection<CuentaAporteDto> CuentasDelCliente { get; } = [];
    public ObservableCollection<MovimientoAporteDto> Movimientos { get; } = [];

    partial void OnCuentaChanged(CuentaAporteDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(m);
            }
        }
    }

    [RelayCommand]
    private async Task BuscarCuentaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCuenta))
        {
            _navigationStore?.ShowError("Ingrese un número de cuenta de aportes o seleccione un socio con la lupa.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Buscando cuenta de aportes...";
            var numero = BusquedaNumeroCuenta.Trim();

            // Si ya está en las cuentas del cliente
            var existente = CuentasDelCliente.FirstOrDefault(c => c.NumeroCuenta.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                Cuenta = existente;
                ActivarModo(0);
                return;
            }

            // Si no está cargada, sugerir búsqueda por socio
            _navigationStore?.ShowError($"No se encontró la cuenta '{numero}'. Utilice el botón 'Buscar por Socio' para consultar el padrón.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al buscar cuenta: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    public async Task CargarCuentasClienteAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando cuentas de aportes del socio...";

            var rCliente = await _mediador.Send(new ConsultarCliente(clienteId), ct);
            if (rCliente.EsExitoso)
            {
                ClienteTitular = rCliente.Valor;
            }

            var rCuentas = await _mediador.Send(new ListarCuentasAporte(clienteId), ct);
            if (!rCuentas.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", rCuentas.Errores.Select(e => e.Mensaje)));
                return;
            }

            CuentasDelCliente.Clear();
            foreach (var c in rCuentas.Valor)
            {
                CuentasDelCliente.Add(c);
            }

            if (CuentasDelCliente.Count > 0)
            {
                Cuenta = CuentasDelCliente[0];
                BusquedaNumeroCuenta = Cuenta.NumeroCuenta;
            }
            else
            {
                Cuenta = null;
                _navigationStore?.ShowError("El socio no posee cuentas de aportación registradas.");
            }

            ActivarModo(0);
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

    [RelayCommand]
    private void AbrirSelectorClienteConsultaModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                _ = CargarCuentasClienteAsync(cliente.Id, CancellationToken.None);
            }));
    }
}
