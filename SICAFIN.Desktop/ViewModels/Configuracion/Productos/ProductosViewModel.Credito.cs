using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    // --- Colección de Crédito ---
    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];

    // --- Formulario de Crédito (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionCredito;

    private Guid _creditoIdEdicion;

    [ObservableProperty]
    private string _nuevoCreditoNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoCreditoDescripcion;

    [ObservableProperty]
    private decimal? _nuevoCreditoTasaInteres = 15.00m;

    [ObservableProperty]
    private decimal? _nuevoCreditoTasaMora = 3.00m;

    [ObservableProperty]
    private decimal? _nuevoCreditoMontoMinimo = 500m;

    [ObservableProperty]
    private decimal? _nuevoCreditoMontoMaximo = 20000m;

    [ObservableProperty]
    private int? _nuevoCreditoPlazoMaximo = 36;

    [ObservableProperty]
    private bool _nuevoCreditoRequiereGarante = true;

    [RelayCommand]
    public async Task CargarProductosCreditoAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando catálogo de líneas de crédito...";
            var r = await _mediador.Send(new ListarProductosCredito(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            ProductosCredito.Clear();
            foreach (var p in r.Valor)
            {
                ProductosCredito.Add(p);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al listar líneas de crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void NuevoProductoCredito()
    {
        EsEdicionCredito = false;
        _creditoIdEdicion = Guid.Empty;
        NuevoCreditoNombre = string.Empty;
        NuevoCreditoDescripcion = string.Empty;
        NuevoCreditoTasaInteres = 15.00m;
        NuevoCreditoTasaMora = 3.00m;
        NuevoCreditoMontoMinimo = 500m;
        NuevoCreditoMontoMaximo = 20000m;
        NuevoCreditoPlazoMaximo = 36;
        NuevoCreditoRequiereGarante = true;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Nueva línea de crédito", "Parámetros del producto crediticio.",
            "Credito", GuardarProductoCreditoCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    public void EditarProductoCredito(ProductoCreditoDto item)
    {
        if (item is null) return;
        EsEdicionCredito = true;
        _creditoIdEdicion = item.Id;
        NuevoCreditoNombre = item.Nombre;
        NuevoCreditoDescripcion = item.Descripcion;
        NuevoCreditoTasaInteres = item.TasaInteresAnual;
        NuevoCreditoTasaMora = item.TasaMoraAnual;
        NuevoCreditoMontoMinimo = item.MontoMinimo;
        NuevoCreditoMontoMaximo = item.MontoMaximo;
        NuevoCreditoPlazoMaximo = item.PlazoMaximoMeses;
        NuevoCreditoRequiereGarante = item.RequiereGarante;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Editar línea de crédito", "Solo tasas, montos y plazo son editables.",
            "Credito", GuardarProductoCreditoCommand, CancelarDialogoCommand, "Guardar"));
    }

    [RelayCommand]
    public void CancelarDialogo()
    {
        _navigationStore?.CloseModal();
    }

    [RelayCommand]
    public async Task GuardarProductoCreditoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevoCreditoNombre))
        {
            _navigationStore?.ShowError("Ingrese un nombre para la línea de crédito.");
            return;
        }

        if (NuevoCreditoTasaInteres is null or <= 0)
        {
            _navigationStore?.ShowError("La tasa de interés nominal debe ser mayor al 0%.");
            return;
        }

        if (NuevoCreditoMontoMinimo is null || NuevoCreditoMontoMaximo is null
            || NuevoCreditoMontoMaximo < NuevoCreditoMontoMinimo)
        {
            _navigationStore?.ShowError("Revise los montos mínimo y máximo.");
            return;
        }

        if (NuevoCreditoPlazoMaximo is null or <= 0)
        {
            _navigationStore?.ShowError("El plazo máximo debe ser mayor a 0 meses.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = EsEdicionCredito ? "Actualizando línea de crédito..." : "Creando nueva línea de crédito...";

            if (EsEdicionCredito)
            {
                var comando = new ActualizarProductoCredito(
                    _creditoIdEdicion,
                    NuevoCreditoTasaInteres.Value,
                    NuevoCreditoMontoMinimo.Value,
                    NuevoCreditoMontoMaximo.Value,
                    NuevoCreditoPlazoMaximo.Value,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0);

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Línea de crédito actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoCredito(
                    NuevoCreditoNombre.Trim(),
                    NuevoCreditoTasaInteres.Value,
                    NuevoCreditoMontoMinimo.Value,
                    NuevoCreditoMontoMaximo.Value,
                    NuevoCreditoPlazoMaximo.Value,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0,
                    NuevoCreditoRequiereGarante,
                    NuevoCreditoDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Línea de crédito creada exitosamente.");
            }

            _navigationStore?.CloseModal();
            await CargarProductosCreditoAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al guardar línea de crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void DesactivarProductoCredito(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar producto",
            "La línea de crédito quedará inactiva y no podrá usarse en nuevas solicitudes.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarCreditoAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarCreditoAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Desactivando producto de crédito...";
            var r = await _mediador.Send(new DesactivarProductoCredito(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Producto de crédito desactivado.");
            await CargarProductosCreditoAsync(ct);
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
