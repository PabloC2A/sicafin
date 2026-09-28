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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarProductosAporte(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            ProductosAporte.Clear();
            foreach (var p in r.Valor)
            {
                ProductosAporte.Add(p);
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar certificados de aporte"), mensaje: "Cargando catálogo de certificados de aportación...");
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
        _dialogos.MostrarDialogoProducto(
            this, "Nuevo certificado de aporte", "Valor nominal y mínimo de certificados.",
            ModoDialogoProducto.Aporte, GuardarProductoAporteCommand, CancelarDialogoCommand, "Crear");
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
        _dialogos.MostrarDialogoProducto(
            this, "Editar certificado de aporte", "Solo el valor nominal es editable.",
            ModoDialogoProducto.Aporte, GuardarProductoAporteCommand, CancelarDialogoCommand, "Guardar");
    }

    partial void OnNuevoAporteNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteNombre), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAporteValorNominalChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteValorNominal), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAporteMinimoCertificadosChanged(int? value)
    {
        RevalidarSiTieneError(nameof(NuevoAporteMinimoCertificados), ValidarProductoAporte);
        GuardarProductoAporteCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoAporte() =>
        ObtenerError(nameof(NuevoAporteNombre)) is null
        && ObtenerError(nameof(NuevoAporteValorNominal)) is null
        && ObtenerError(nameof(NuevoAporteMinimoCertificados)) is null;

    private bool ValidarProductoAporte()
    {
        bool valido = ValidarRequerido(NuevoAporteNombre, nameof(NuevoAporteNombre), "nombre");
        if (NuevoAporteValorNominal is null or <= 0)
        {
            AsignarError(nameof(NuevoAporteValorNominal), "El valor nominal unitario debe ser mayor a $ 0.00.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoAporteValorNominal), null);
        }

        if (NuevoAporteMinimoCertificados is null or <= 0)
        {
            AsignarError(nameof(NuevoAporteMinimoCertificados), "El mínimo de certificados debe ser mayor a 0.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoAporteMinimoCertificados), null);
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoAporte))]
    public async Task GuardarProductoAporteAsync(CancellationToken ct)
    {
        if (!ValidarProductoAporte())
        {
            GuardarProductoAporteCommand.NotifyCanExecuteChanged();
            return;
        }

        var nominal = NuevoAporteValorNominal;
        var minimo = NuevoAporteMinimoCertificados;
        if (nominal is null || minimo is null)
        {
            return;
        }

        decimal nominalValor = nominal.Value;
        int minimoValor = minimo.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionAporte ? "Actualizando valor nominal de certificado..." : "Creando producto de aportación...";

            if (EsEdicionAporte)
            {
                var comando = new ActualizarValorAporte(_aporteIdEdicion, nominalValor, _sesion.UsuarioId);
                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Valor nominal del certificado actualizado exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAporte(
                    NuevoAporteNombre.Trim(),
                    nominalValor,
                    _sesion.UsuarioId,
                    minimoValor,
                    NuevoAporteDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Producto de aportación creado exitosamente.");
            }

            _navigationStore.CloseModal();
            await CargarProductosAporteAsync(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar producto de aporte"));
    }

    [RelayCommand]
    public void DesactivarProductoAporte(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar producto",
            "El certificado de aporte quedará inactivo.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarAporteAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarAporteAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarProductoAporte(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Producto de aportaciones desactivado.");
            await CargarProductosAporteAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto de aportaciones...");
    }
}
