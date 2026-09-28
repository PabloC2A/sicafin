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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarProductosAhorro(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            ProductosAhorro.Clear();
            foreach (var p in r.Valor)
            {
                ProductosAhorro.Add(p);
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar productos de ahorro"), mensaje: "Cargando catálogo de productos de ahorro...");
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
        _dialogos.MostrarDialogoProducto(
            this, "Nuevo producto de ahorro", "Parámetros del producto de ahorro.",
            ModoDialogoProducto.Ahorro, GuardarProductoAhorroCommand, CancelarDialogoCommand, "Crear");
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
        _dialogos.MostrarDialogoProducto(
            this, "Editar producto de ahorro", "Solo la tasa de interés es editable.",
            ModoDialogoProducto.Ahorro, GuardarProductoAhorroCommand, CancelarDialogoCommand, "Guardar");
    }

    partial void OnNuevoAhorroNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoAhorroNombre), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAhorroTasaInteresChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoAhorroTasaInteres), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoAhorro() =>
        ObtenerError(nameof(NuevoAhorroNombre)) is null
        && ObtenerError(nameof(NuevoAhorroTasaInteres)) is null;

    private bool ValidarProductoAhorro()
    {
        bool valido = ValidarRequerido(NuevoAhorroNombre, nameof(NuevoAhorroNombre), "nombre");
        if (NuevoAhorroTasaInteres is null or < 0)
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), "La tasa de interés no puede ser negativa.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), null);
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoAhorro))]
    public async Task GuardarProductoAhorroAsync(CancellationToken ct)
    {
        if (!ValidarProductoAhorro())
        {
            GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
            return;
        }

        var tasa = NuevoAhorroTasaInteres;
        if (tasa is null)
        {
            return;
        }

        decimal tasaValor = tasa.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionAhorro ? "Actualizando tasa del producto de ahorro..." : "Creando producto de ahorro...";

            if (EsEdicionAhorro)
            {
                var comando = new ActualizarTasaAhorro(_ahorroIdEdicion, tasaValor, _sesion.UsuarioId);
                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Tasa de interés de ahorro actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAhorro(
                    NuevoAhorroNombre.Trim(),
                    NuevoAhorroTipo,
                    tasaValor,
                    _sesion.UsuarioId,
                    NuevoAhorroSaldoMinimo ?? 0,
                    NuevoAhorroPlazoMeses,
                    NuevoAhorroDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Producto de ahorro creado exitosamente.");
            }

            _navigationStore.CloseModal();
            await CargarProductosAhorroAsync(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar producto de ahorro"));
    }

    [RelayCommand]
    public void DesactivarProductoAhorro(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar producto",
            "El producto de ahorro quedará inactivo y no podrá usarse en nuevas aperturas.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarAhorroAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarAhorroAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarProductoAhorro(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Producto de ahorro desactivado.");
            await CargarProductosAhorroAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto de ahorro...");
    }
}
