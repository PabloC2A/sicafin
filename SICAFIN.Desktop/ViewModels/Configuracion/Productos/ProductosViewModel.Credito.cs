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
    // --- Colección y Selección de Crédito ---
    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];

    [ObservableProperty]
    private ProductoCreditoDto? _productoCreditoSeleccionado;

    // --- Formulario de Crédito ---
    [ObservableProperty]
    private bool _mostrarFormularioCredito;

    [ObservableProperty]
    private bool _esEdicionCredito;

    private Guid _creditoIdEdicion;

    [ObservableProperty]
    private string _nuevoCreditoNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoCreditoDescripcion;

    [ObservableProperty]
    private decimal _nuevoCreditoTasaInteres = 15.00m;

    [ObservableProperty]
    private decimal _nuevoCreditoTasaMora = 3.00m;

    [ObservableProperty]
    private decimal _nuevoCreditoMontoMinimo = 500m;

    [ObservableProperty]
    private decimal _nuevoCreditoMontoMaximo = 20000m;

    [ObservableProperty]
    private int _nuevoCreditoPlazoMaximo = 36;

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
        MostrarFormularioCredito = true;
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
        MostrarFormularioCredito = true;
    }

    [RelayCommand]
    public void CancelarFormularioCredito()
    {
        MostrarFormularioCredito = false;
    }

    [RelayCommand]
    public async Task GuardarProductoCreditoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevoCreditoNombre))
        {
            _navigationStore?.ShowError("Ingrese un nombre para la línea de crédito.");
            return;
        }

        if (NuevoCreditoTasaInteres <= 0)
        {
            _navigationStore?.ShowError("La tasa de interés nominal debe ser mayor al 0%.");
            return;
        }

        if (NuevoCreditoMontoMaximo < NuevoCreditoMontoMinimo)
        {
            _navigationStore?.ShowError("El monto máximo no puede ser inferior al monto mínimo.");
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
                    NuevoCreditoTasaInteres,
                    NuevoCreditoMontoMinimo,
                    NuevoCreditoMontoMaximo,
                    NuevoCreditoPlazoMaximo,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora);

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
                    NuevoCreditoTasaInteres,
                    NuevoCreditoMontoMinimo,
                    NuevoCreditoMontoMaximo,
                    NuevoCreditoPlazoMaximo,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora,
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

            MostrarFormularioCredito = false;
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
    public async Task DesactivarProductoCreditoAsync(Guid id)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Desactivando producto de crédito...";
            var r = await _mediador.Send(new DesactivarProductoCredito(id, _sesion.UsuarioId));
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Producto de crédito desactivado.");
            await CargarProductosCreditoAsync(CancellationToken.None);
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
