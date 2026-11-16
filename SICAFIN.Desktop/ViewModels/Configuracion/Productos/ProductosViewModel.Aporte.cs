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
    // --- Colección de Aporte ---
    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    [RelayCommand]
    public async Task CargarProductosAporteAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            if (!await CargaAdministracion.CargarAsync(ProductosAporte, token => EnviarAsync(new ListarProductosAporte(SoloActivos: false), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct, paginador: PaginadorAporte))
            {
                return;
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar certificados de aporte"), mensaje: "Cargando catálogo de certificados de aportación...");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void NuevoProductoAporte()
    {
        EditorAporte.PrepararNuevo();
        _dialogos.MostrarDialogoProducto(
            this, "Nuevo certificado de aporte", "Valor nominal y mínimo de certificados.",
            ModoDialogoProducto.Aporte, EditorAporte.GuardarProductoAporteCommand, EditorAporte.CancelarDialogoCommand, "Crear");
    }

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void EditarValorAporte(ProductoAporteDto? item)
    {
        if (item is null) return;
        EditorAporte.PrepararEdicion(item);
        _dialogos.MostrarDialogoProducto(
            this, "Editar certificado de aporte", "Solo el valor nominal es editable.",
            ModoDialogoProducto.Aporte, EditorAporte.GuardarProductoAporteCommand, EditorAporte.CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand]
    public void ConfigurarContabilidadAporte(ProductoAporteDto item) => AbrirRolesAporte(item);

    [RelayCommand(CanExecute = nameof(PuedeGestionarCargos))]
    public void DesactivarProductoAporte(Guid id) => ConfirmarDesactivacionProducto(
        usuario => new DesactivarProductoAporte(id, usuario), CargarAporteYPendientesAsync,
        "El certificado de aporte quedará inactivo.", "Producto de aportaciones desactivado.");
}
