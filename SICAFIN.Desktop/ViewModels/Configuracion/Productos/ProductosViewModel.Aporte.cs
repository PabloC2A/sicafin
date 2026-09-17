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
    // --- Colección de Aporte ---
    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    // --- Formulario de Aporte (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionAporte;

    private Guid _aporteIdEdicion;

    [ObservableProperty]
    private string _nuevoAporteNombre = string.Empty;

    [ObservableProperty]
    private string? _nuevoAporteDescripcion;

    [ObservableProperty]
    private decimal? _nuevoAporteValorNominal = 10.00m;

    [ObservableProperty]
    private int? _nuevoAporteMinimoCertificados = 1;

    [RelayCommand]
    public async Task CargarProductosAporteAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando catálogo de certificados de aportación...";
            var r = await _mediador.Send(new ListarProductosAporte(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            ProductosAporte.Clear();
            foreach (var p in r.Valor)
            {
                ProductosAporte.Add(p);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al listar certificados de aporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void NuevoProductoAporte()
    {
        EsEdicionAporte = false;
        _aporteIdEdicion = Guid.Empty;
        NuevoAporteNombre = string.Empty;
        NuevoAporteDescripcion = string.Empty;
        NuevoAporteValorNominal = 10.00m;
        NuevoAporteMinimoCertificados = 1;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Nuevo certificado de aporte", "Valor nominal y mínimo de certificados.",
            "Aporte", GuardarProductoAporteCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    public void EditarValorAporte(ProductoAporteDto item)
    {
        if (item is null) return;
        EsEdicionAporte = true;
        _aporteIdEdicion = item.Id;
        NuevoAporteNombre = item.Nombre;
        NuevoAporteDescripcion = item.Descripcion;
        NuevoAporteValorNominal = item.ValorNominal;
        NuevoAporteMinimoCertificados = item.MinimoCertificados;
        _navigationStore?.ShowModal(new ProductoDialogViewModel(
            this, "Editar certificado de aporte", "Solo el valor nominal es editable.",
            "Aporte", GuardarProductoAporteCommand, CancelarDialogoCommand, "Guardar"));
    }

    [RelayCommand]
    public async Task GuardarProductoAporteAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NuevoAporteNombre))
        {
            _navigationStore?.ShowError("Ingrese un nombre para el producto de aportaciones.");
            return;
        }

        if (NuevoAporteValorNominal is null or <= 0)
        {
            _navigationStore?.ShowError("El valor nominal unitario debe ser mayor a $ 0.00.");
            return;
        }

        if (NuevoAporteMinimoCertificados is null or <= 0)
        {
            _navigationStore?.ShowError("El mínimo de certificados debe ser mayor a 0.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = EsEdicionAporte ? "Actualizando valor nominal de certificado..." : "Creando producto de aportación...";

            if (EsEdicionAporte)
            {
                var comando = new ActualizarValorAporte(_aporteIdEdicion, NuevoAporteValorNominal.Value, _sesion.UsuarioId);
                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Valor nominal del certificado actualizado exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAporte(
                    NuevoAporteNombre.Trim(),
                    NuevoAporteValorNominal.Value,
                    _sesion.UsuarioId,
                    NuevoAporteMinimoCertificados.Value,
                    NuevoAporteDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                    return;
                }

                _navigationStore?.ShowSuccess("Producto de aportación creado exitosamente.");
            }

            _navigationStore?.CloseModal();
            await CargarProductosAporteAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al guardar producto de aporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    public void DesactivarProductoAporte(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar producto",
            "El certificado de aporte quedará inactivo.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarAporteAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarAporteAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Desactivando producto de aportaciones...";
            var r = await _mediador.Send(new DesactivarProductoAporte(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Producto de aportaciones desactivado.");
            await CargarProductosAporteAsync(ct);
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
