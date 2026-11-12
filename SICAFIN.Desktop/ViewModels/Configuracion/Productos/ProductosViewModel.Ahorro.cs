using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class ProductosViewModel
{
    // --- Colección de Ahorro ---
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    [RelayCommand]
    public async Task CargarProductosAhorroAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaAdministracion.CargarAsync(ProductosAhorro, token => _mediador.Send(new ListarProductosAhorro(SoloActivos: false), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct))
            {
                return;
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar productos de ahorro"), mensaje: "Cargando catálogo de productos de ahorro...");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void NuevoProductoAhorro()
    {
        EditorAhorro.PrepararNuevo();
        _dialogos.MostrarDialogoProducto(
            this, "Nuevo producto de ahorro", "Parámetros del producto de ahorro.",
            ModoDialogoProducto.Ahorro, EditorAhorro.GuardarProductoAhorroCommand, EditorAhorro.CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void EditarProductoAhorro(ProductoAhorroDto item)
    {
        if (item is null) return;
        EditorAhorro.PrepararEdicion(item);
        _dialogos.MostrarDialogoProducto(
            this, "Editar producto de ahorro", "Actualice los datos que se aplicarán a las cuentas nuevas.",
            ModoDialogoProducto.Ahorro, EditorAhorro.GuardarProductoAhorroCommand, EditorAhorro.CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand]
    public void ConfigurarContabilidadAhorro(ProductoAhorroDto item) => AbrirRolesAhorro(item);

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void ConfigurarCargosAhorro(ProductoAhorroDto item)
    {
        if (item is null) return;
        _navigationStore.ShowModal(new CargosProductoAhorroViewModel(
            _mediador, _sesion, _navigationStore, item, CargarAhorroYPendientesAsync));
    }

    // Compatibilidad con accesos existentes: toda la edición usa el formulario completo.
    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void EditarTasaAhorro(ProductoAhorroDto item) => EditarProductoAhorro(item);

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void DesactivarProductoAhorro(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar producto", "El producto de ahorro quedará inactivo y no podrá usarse en nuevas aperturas.", new AsyncRelayCommand(async ct => await EjecutarDesactivarAhorroAsync(id, ct)));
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
            _navigationStore.MostrarExito("Producto de ahorro desactivado.");
            await CargarAhorroYPendientesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto de ahorro...");
    }
}
