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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarProductosCredito(SoloActivos: false), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            ProductosCredito.Clear();
            foreach (var p in r.Valor)
            {
                ProductosCredito.Add(p);
            }
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al listar líneas de crédito"), mensaje: "Cargando catálogo de líneas de crédito...");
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
        _dialogos.MostrarDialogoProducto(
            this, "Nueva línea de crédito", "Parámetros del producto crediticio.",
            ModoDialogoProducto.Credito, GuardarProductoCreditoCommand, CancelarDialogoCommand, "Crear");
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
        _dialogos.MostrarDialogoProducto(
            this, "Editar línea de crédito", "Solo tasas, montos y plazo son editables.",
            ModoDialogoProducto.Credito, GuardarProductoCreditoCommand, CancelarDialogoCommand, "Guardar");
    }

    [RelayCommand]
    public void CancelarDialogo()
    {
        _navigationStore.CloseModal();
    }

    partial void OnNuevoCreditoNombreChanged(string value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoNombre), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoTasaInteresChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoTasaInteres), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoMontoMinimoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMinimo), ValidarProductoCredito);
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoMontoMaximoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMinimo), ValidarProductoCredito);
        RevalidarSiTieneError(nameof(NuevoCreditoMontoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoCreditoPlazoMaximoChanged(int? value)
    {
        RevalidarSiTieneError(nameof(NuevoCreditoPlazoMaximo), ValidarProductoCredito);
        GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoCredito() =>
        ObtenerError(nameof(NuevoCreditoNombre)) is null
        && ObtenerError(nameof(NuevoCreditoTasaInteres)) is null
        && ObtenerError(nameof(NuevoCreditoMontoMinimo)) is null
        && ObtenerError(nameof(NuevoCreditoMontoMaximo)) is null
        && ObtenerError(nameof(NuevoCreditoPlazoMaximo)) is null;

    private bool ValidarProductoCredito()
    {
        bool valido = ValidarRequerido(NuevoCreditoNombre, nameof(NuevoCreditoNombre), "nombre");
        if (NuevoCreditoTasaInteres is null or <= 0)
        {
            AsignarError(nameof(NuevoCreditoTasaInteres), "La tasa de interés nominal debe ser mayor al 0%.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoCreditoTasaInteres), null);
        }

        if (NuevoCreditoMontoMinimo is null || NuevoCreditoMontoMaximo is null
            || NuevoCreditoMontoMaximo < NuevoCreditoMontoMinimo)
        {
            AsignarError(nameof(NuevoCreditoMontoMinimo), "Revise los montos mínimo y máximo.");
            AsignarError(nameof(NuevoCreditoMontoMaximo), "Revise los montos mínimo y máximo.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoCreditoMontoMinimo), null);
            AsignarError(nameof(NuevoCreditoMontoMaximo), null);
        }

        if (NuevoCreditoPlazoMaximo is null or <= 0)
        {
            AsignarError(nameof(NuevoCreditoPlazoMaximo), "El plazo máximo debe ser mayor a 0 meses.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoCreditoPlazoMaximo), null);
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarProductoCredito))]
    public async Task GuardarProductoCreditoAsync(CancellationToken ct)
    {
        if (!ValidarProductoCredito())
        {
            GuardarProductoCreditoCommand.NotifyCanExecuteChanged();
            return;
        }

        var tasa = NuevoCreditoTasaInteres;
        var minimo = NuevoCreditoMontoMinimo;
        var maximo = NuevoCreditoMontoMaximo;
        var plazo = NuevoCreditoPlazoMaximo;
        if (tasa is null || minimo is null || maximo is null || plazo is null)
        {
            return;
        }

        decimal tasaValor = tasa.Value;
        decimal minimoValor = minimo.Value;
        decimal maximoValor = maximo.Value;
        int plazoValor = plazo.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = EsEdicionCredito ? "Actualizando línea de crédito..." : "Creando nueva línea de crédito...";

            if (EsEdicionCredito)
            {
                var comando = new ActualizarProductoCredito(
                    _creditoIdEdicion,
                    tasaValor,
                    minimoValor,
                    maximoValor,
                    plazoValor,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0);

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Línea de crédito actualizada exitosamente.");
            }
            else
            {
                var comando = new CrearProductoCredito(
                    NuevoCreditoNombre.Trim(),
                    tasaValor,
                    minimoValor,
                    maximoValor,
                    plazoValor,
                    _sesion.UsuarioId,
                    NuevoCreditoTasaMora ?? 0,
                    NuevoCreditoRequiereGarante,
                    NuevoCreditoDescripcion?.Trim());

                var r = await _mediador.Send(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.ShowSuccess("Línea de crédito creada exitosamente.");
            }

            _navigationStore.CloseModal();
            await CargarProductosCreditoAsync(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar línea de crédito"));
    }

    [RelayCommand]
    public void DesactivarProductoCredito(Guid id)
    {
        _navigationStore.ShowConfirmation(
            "Desactivar producto",
            "La línea de crédito quedará inactiva y no podrá usarse en nuevas solicitudes.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarCreditoAsync(id, ct)),
            isDanger: true);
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
            _navigationStore.ShowSuccess("Producto de crédito desactivado.");
            await CargarProductosCreditoAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Desactivando producto de crédito...");
    }
}
