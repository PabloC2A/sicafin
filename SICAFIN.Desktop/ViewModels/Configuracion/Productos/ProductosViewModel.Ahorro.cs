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
    // --- Colección de Ahorro ---
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    // --- Formulario de Ahorro (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionAhorro;

    private Guid _ahorroIdEdicion;

    [ObservableProperty]
    private string _nuevoAhorroNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoAhorroDescripcion;

    [ObservableProperty]
    private string _nuevoAhorroTipo = "Vista";

    [ObservableProperty]
    private decimal? _nuevoAhorroTasaInteres = 3.50m;

    [ObservableProperty]
    private decimal? _nuevoAhorroSaldoMinimo = 5.00m;

    [ObservableProperty]
    private int? _nuevoAhorroPlazoMeses;

    public ObservableCollection<string> TiposAhorro { get; } = ["Vista", "Programado", "PlazoFijo", "Infantil"];

    [RelayCommand]
    public async Task CargarProductosAhorroAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando catálogo de productos de ahorro...";
            var r = await _mediador.Send(new ListarProductosAhorro(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            ProductosAhorro.Clear();
            foreach (var p in r.Valor)
            {
                ProductosAhorro.Add(p);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al listar productos de ahorro: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void NuevoProductoAhorro()
    {
        EsEdicionAhorro = false;
        _ahorroIdEdicion = Guid.Empty;
        NuevoAhorroNombre = string.Empty;
        NuevoAhorroDescripcion = string.Empty;
        NuevoAhorroTipo = "Vista";
        NuevoAhorroTasaInteres = 3.50m;
        NuevoAhorroSaldoMinimo = 5.00m;
        NuevoAhorroPlazoMeses = null;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Nuevo producto de ahorro", "Parámetros del producto de ahorro.",
            "Ahorro", GuardarProductoAhorroCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    public void EditarTasaAhorro(ProductoAhorroDto item)
    {
        if (item is null) return;
        EsEdicionAhorro = true;
        _ahorroIdEdicion = item.Id;
        NuevoAhorroNombre = item.Nombre;
        NuevoAhorroDescripcion = item.Descripcion;
        NuevoAhorroTipo = item.Tipo;
        NuevoAhorroTasaInteres = item.TasaInteresAnual;
        NuevoAhorroSaldoMinimo = item.SaldoMinimoApertura;
        NuevoAhorroPlazoMeses = item.PlazoMeses;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Editar producto de ahorro", "Solo la tasa de interés es editable.",
            "Ahorro", GuardarProductoAhorroCommand, CancelarDialogoCommand, "Guardar"));
    }

    [RelayCommand]
    public async Task GuardarProductoAhorroAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevoAhorroNombre))
        {
            _navigationStore?.ShowError("Ingrese un nombre para el producto de ahorro.");
            return;
        }

        if (NuevoAhorroTasaInteres is null or < 0)
        {
            _navigationStore?.ShowError("La tasa de interés no puede ser negativa.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = EsEdicionAhorro ? "Actualizando tasa del producto de ahorro..." : "Creando producto de ahorro...";

            if (EsEdicionAhorro)
            {
                var comando = new ActualizarTasaAhorro(_ahorroIdEdicion, NuevoAhorroTasaInteres.Value, _sesion.UsuarioId);
                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Tasa de interés de ahorro actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAhorro(
                    NuevoAhorroNombre.Trim(),
                    NuevoAhorroTipo,
                    NuevoAhorroTasaInteres.Value,
                    _sesion.UsuarioId,
                    NuevoAhorroSaldoMinimo ?? 0,
                    NuevoAhorroPlazoMeses,
                    NuevoAhorroDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Producto de ahorro creado exitosamente.");
            }

            _navigationStore?.CloseModal();
            await CargarProductosAhorroAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al guardar producto de ahorro: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void DesactivarProductoAhorro(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar producto",
            "El producto de ahorro quedará inactivo y no podrá usarse en nuevas aperturas.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarAhorroAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarAhorroAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Desactivando producto de ahorro...";
            var r = await _mediador.Send(new DesactivarProductoAhorro(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Producto de ahorro desactivado.");
            await CargarProductosAhorroAsync(ct);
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
