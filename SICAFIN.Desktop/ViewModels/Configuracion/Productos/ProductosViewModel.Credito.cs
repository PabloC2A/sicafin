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
            if (!await CargaAdministracion.CargarAsync(ProductosCredito, token => _mediador.Send(new ListarProductosCredito(SoloActivos: false), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct))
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
    public void DesactivarProductoCredito(Guid id)
    {
        _navigationStore.ConfirmarDesactivar("Desactivar producto", "La línea de crédito quedará inactiva y no podrá usarse en nuevas solicitudes.", new AsyncRelayCommand(async ct => await EjecutarDesactivarCreditoAsync(id, ct)));
    }

    private async Task EjecutarDesactivarCreditoAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarProductoCredito(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Producto de crédito desactivado.");
            await CargarCreditoYPendientesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto de crédito...");
    }
}
