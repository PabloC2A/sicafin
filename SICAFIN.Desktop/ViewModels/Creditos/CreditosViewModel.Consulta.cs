using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditosViewModel
{
    // --- Modo 0: Búsqueda y Ficha de Crédito ---
    [ObservableProperty]
    private string _busquedaNumeroCredito = string.Empty;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    public ObservableCollection<CreditoDto> CreditosDelCliente { get; } = [];
    public ObservableCollection<CuotaDto> Cuotas { get; } = [];
    public ObservableCollection<GaranteDto> Garantes { get; } = [];
    public ObservableCollection<GarantiaDto> Garantias { get; } = [];
    public ObservableCollection<TransaccionDto> Transacciones { get; } = [];

    [RelayCommand]
    private async Task BuscarCreditoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCredito))
        {
            _navigationStore?.ShowError("Ingrese un número de operación de crédito (ej: CRE-01-000001).");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Buscando crédito en el sistema...";
            var numero = BusquedaNumeroCredito.Trim();

            // Buscar mediante el cliente o listado de cartera
            if (Credito != null && Credito.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase))
            {
                await CargarDatosCompletosCreditoAsync(Credito.Id, ct);
                return;
            }

            // Buscar si ya está cargado en la lista del socio
            var existente = CreditosDelCliente.FirstOrDefault(c => c.NumeroCredito.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                await CargarDatosCompletosCreditoAsync(existente.Id, ct);
                return;
            }

            _navigationStore?.ShowError($"No se encontró la operación '{numero}'. Utilice el botón 'Buscar por Socio' para consultar sus créditos.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al consultar crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarDatosCompletosCreditoAsync(Guid creditoId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando tabla francesa y datos del crédito...";
            var r = await _mediador.Send(new ObtenerCredito(creditoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Credito = r.Valor;
            BusquedaNumeroCredito = Credito.NumeroCredito;

            // Llenar colecciones observables
            Cuotas.Clear();
            foreach (var cuota in Credito.Cuotas.OrderBy(c => c.Numero)) Cuotas.Add(cuota);

            Garantes.Clear();
            foreach (var g in Credito.Garantes) Garantes.Add(g);

            Garantias.Clear();
            foreach (var gar in Credito.Garantias) Garantias.Add(gar);

            Transacciones.Clear();
            foreach (var t in Credito.Transacciones.OrderByDescending(x => x.Fecha)) Transacciones.Add(t);

            // Consultar datos del cliente
            var rCliente = await _mediador.Send(new ConsultarCliente(Credito.ClienteId), ct);
            if (rCliente.EsExitoso) ClienteTitular = rCliente.Valor;

            // Preparar monto a pagar sugerido (primera cuota pendiente)
            var primeraPendiente = Credito.Cuotas.FirstOrDefault(c => c.Estado == "Pendiente");
            if (primeraPendiente != null)
            {
                MontoCobro = primeraPendiente.Total;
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
            async cliente =>
            {
                ClienteTitular = cliente;
                await CargarCreditosDeClienteAsync(cliente.Id, CancellationToken.None);
            },
            ClienteTitular?.NumeroDocumento ?? string.Empty));
    }

    private async Task CargarCreditosDeClienteAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Consultando operaciones del socio...";
            var r = await _mediador.Send(new ListarCreditos(clienteId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore?.ShowError("El socio seleccionado no posee operaciones de crédito registradas.");
                return;
            }

            CreditosDelCliente.Clear();
            foreach (var c in r.Valor) CreditosDelCliente.Add(c);

            var principal = r.Valor.FirstOrDefault(c => c.Estado == "Activo") ?? r.Valor[0];
            await CargarDatosCompletosCreditoAsync(principal.Id, ct);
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
    public async Task SeleccionarCreditoDeListaAsync(CreditoDto creditoSeleccionado)
    {
        if (creditoSeleccionado != null)
        {
            await CargarDatosCompletosCreditoAsync(creditoSeleccionado.Id, CancellationToken.None);
        }
    }

    [RelayCommand]
    private async Task ExportarTablaPdfAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero para generar su tabla de amortización.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Generando tabla de amortización en PDF...";
            var pdf = _reportes.TablaAmortizacionPdf(Credito);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"tabla-{Credito.NumeroCredito}-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            _navigationStore?.ShowSuccess($"Tabla de amortización exportada en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al exportar PDF: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
