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
    // --- Colección de Crédito ---
    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];

    [RelayCommand]
    public async Task CargarProductosCreditoAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaAdministracion.CargarAsync(ProductosCredito, token => EnviarAsync(new ListarProductosCredito(SoloActivos: false), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct, paginador: PaginadorCredito))
            {
                return;
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar líneas de crédito"), mensaje: "Cargando catálogo de líneas de crédito...");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void NuevoProductoCredito()
    {
        EditorCredito.PrepararNuevo();
        _dialogos.MostrarDialogoProducto(
            this, "Nueva línea de crédito", "Parámetros del producto crediticio.",
            ModoDialogoProducto.Credito, EditorCredito.GuardarProductoCreditoCommand, EditorCredito.CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void EditarProductoCredito(ProductoCreditoDto item)
    {
        if (item is null) return;
        EditorCredito.PrepararEdicion(item);
        _dialogos.MostrarDialogoProducto(
            this, "Editar línea de crédito", "Solo tasas, montos y plazo son editables.",
            ModoDialogoProducto.Credito, EditorCredito.GuardarProductoCreditoCommand, EditorCredito.CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand]
    public void ConfigurarContabilidadCredito(ProductoCreditoDto item) => AbrirRolesCredito(item);

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void DesactivarProductoCredito(Guid id) => ConfirmarDesactivacionProducto(
        usuario => new DesactivarProductoCredito(id, usuario), CargarCreditoYPendientesAsync,
        "La línea de crédito quedará inactiva y no podrá usarse en nuevas solicitudes.", "Producto de crédito desactivado.");
}
