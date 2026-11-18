using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed partial class EditorProductoAhorroViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is ProductoDialogViewModel d && ReferenceEquals(d.Padre.EditorAhorro, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alGuardar;
    private string _nombreOriginal = string.Empty;
    private string _nombreCortoOriginal = string.Empty;
    private string? _descripcionOriginal;
    private decimal _saldoMinimoOriginal;
    private bool _retieneImpuestoOriginal = true;
    private string _ultimaSugerenciaNombreCorto = string.Empty;
    private bool _actualizandoSugerenciaNombreCorto;

    public EditorProductoAhorroViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, Func<CancellationToken, Task> alGuardar)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _alGuardar = alGuardar;
    }

    [RelayCommand]
    private void CancelarDialogo() => _navigationStore.CloseModal();

    // --- Formulario de Ahorro (vive en diálogo modal) ---
    [ObservableProperty]
    private bool _esEdicionAhorro;

    private Guid _ahorroIdEdicion;

    [ObservableProperty]
    private string _nuevoAhorroNombre = string.Empty;

    [ObservableProperty]
    private string _nuevoAhorroNombreCorto = string.Empty;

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

    [ObservableProperty]
    private bool _nuevoAhorroRetieneImpuesto = true;

    public ObservableCollection<string> TiposAhorro { get; } = ["Vista", "Programado", "PlazoFijo"];

    public void PrepararNuevo()
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionAhorro = false;
        _ahorroIdEdicion = Guid.Empty;
        _nombreOriginal = string.Empty;
        _nombreCortoOriginal = string.Empty;
        _descripcionOriginal = null;
        _saldoMinimoOriginal = 0m;
        _retieneImpuestoOriginal = true;
        _ultimaSugerenciaNombreCorto = string.Empty;
        NuevoAhorroNombre = string.Empty;
        NuevoAhorroNombreCorto = string.Empty;
        NuevoAhorroDescripcion = string.Empty;
        NuevoAhorroTipo = "Vista";
        NuevoAhorroTasaInteres = 3.50m;
        NuevoAhorroSaldoMinimo = 5.00m;
        NuevoAhorroPlazoMeses = null;
        NuevoAhorroRetieneImpuesto = true;
        PrepararTerminosNuevo();
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    public void PrepararEdicion(ProductoAhorroDto item)
    {
        Desactivar();
        Activar();
        LimpiarErrores();
        EsEdicionAhorro = true;
        _ahorroIdEdicion = item.Id;
        string nombreCorto = string.IsNullOrWhiteSpace(item.NombreCorto)
            ? SugerirNombreCorto(item.Nombre)
            : item.NombreCorto.Trim().ToUpperInvariant();
        _nombreOriginal = item.Nombre;
        _nombreCortoOriginal = nombreCorto;
        _descripcionOriginal = item.Descripcion;
        _saldoMinimoOriginal = item.SaldoMinimoApertura;
        _retieneImpuestoOriginal = item.RetieneImpuesto;
        _ultimaSugerenciaNombreCorto = nombreCorto;
        NuevoAhorroNombre = item.Nombre;
        NuevoAhorroNombreCorto = nombreCorto;
        NuevoAhorroDescripcion = item.Descripcion;
        NuevoAhorroTipo = item.Tipo;
        NuevoAhorroTasaInteres = item.TasaInteresAnual;
        NuevoAhorroSaldoMinimo = item.SaldoMinimoApertura;
        NuevoAhorroPlazoMeses = item.PlazoMeses;
        NuevoAhorroRetieneImpuesto = item.RetieneImpuesto;
        PrepararTerminosEdicion(item);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAhorroNombreChanged(string value)
    {
        string sugerencia = SugerirNombreCorto(value);
        if (string.IsNullOrWhiteSpace(NuevoAhorroNombreCorto)
            || string.Equals(NuevoAhorroNombreCorto, _ultimaSugerenciaNombreCorto, StringComparison.Ordinal))
        {
            _actualizandoSugerenciaNombreCorto = true;
            NuevoAhorroNombreCorto = sugerencia;
            _actualizandoSugerenciaNombreCorto = false;
        }

        _ultimaSugerenciaNombreCorto = sugerencia;
        RevalidarSiTieneError(nameof(NuevoAhorroNombre), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnNuevoAhorroNombreCortoChanged(string value)
    {
        string normalizado = value.TrimStart().ToUpperInvariant();
        if (!string.Equals(value, normalizado, StringComparison.Ordinal))
        {
            NuevoAhorroNombreCorto = normalizado;
            return;
        }

        if (!_actualizandoSugerenciaNombreCorto)
        {
            _ultimaSugerenciaNombreCorto = normalizado;
        }

        RevalidarSiTieneError(nameof(NuevoAhorroNombreCorto), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    private static string SugerirNombreCorto(string nombre)
    {
        Span<char> caracteres = stackalloc char[4];
        int escritos = 0;
        foreach (char caracter in nombre.Trim())
        {
            if (char.IsWhiteSpace(caracter))
            {
                continue;
            }

            caracteres[escritos++] = char.ToUpperInvariant(caracter);
            if (escritos == caracteres.Length)
            {
                break;
            }
        }

        return new string(caracteres[..escritos]);
    }

    partial void OnNuevoAhorroTasaInteresChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(NuevoAhorroTasaInteres), ValidarProductoAhorro);
        GuardarProductoAhorroCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardarProductoAhorro() =>
        ObtenerError(nameof(NuevoAhorroNombre)) is null
        && ObtenerError(nameof(NuevoAhorroNombreCorto)) is null
        && ObtenerError(nameof(NuevoAhorroTasaInteres)) is null;

    private bool ValidarProductoAhorro()
    {
        bool valido = ValidarRequerido(NuevoAhorroNombre, nameof(NuevoAhorroNombre), "nombre");
        bool nombreCortoValido = ValidarRequerido(
            NuevoAhorroNombreCorto,
            nameof(NuevoAhorroNombreCorto),
            "nombre corto");
        if (nombreCortoValido && NuevoAhorroNombreCorto.Trim().Length > 4)
        {
            AsignarError(nameof(NuevoAhorroNombreCorto), "El nombre corto admite hasta 4 caracteres.");
            nombreCortoValido = false;
        }

        valido &= nombreCortoValido;
        if (NuevoAhorroTasaInteres is null or < 0
            || (!EsProductoVista && NuevoAhorroTasaInteres == 0))
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), EsProductoVista
                ? "La tasa de interés no puede ser negativa."
                : "Los productos programados y de plazo fijo requieren una tasa mayor a cero.");
            valido = false;
        }
        else
        {
            AsignarError(nameof(NuevoAhorroTasaInteres), null);
        }

        var terminosValidos = ValidarTerminosAhorro();
        return valido && terminosValidos;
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
                string nombre = NuevoAhorroNombre.Trim();
                string nombreCorto = NuevoAhorroNombreCorto.Trim();
                string? descripcion = string.IsNullOrWhiteSpace(NuevoAhorroDescripcion)
                    ? null
                    : NuevoAhorroDescripcion.Trim();
                decimal saldoMinimo = NuevoAhorroSaldoMinimo ?? 0m;
                bool soloCambioTasa = string.Equals(nombre, _nombreOriginal, StringComparison.Ordinal)
                    && string.Equals(nombreCorto, _nombreCortoOriginal, StringComparison.Ordinal)
                    && string.Equals(descripcion, _descripcionOriginal, StringComparison.Ordinal)
                    && saldoMinimo == _saldoMinimoOriginal
                    && TerminosSinCambios()
                    && NuevoAhorroRetieneImpuesto == _retieneImpuestoOriginal;
                var r = soloCambioTasa
                    ? await EnviarAsync(new ActualizarTasaAhorro(_ahorroIdEdicion, tasaValor, _sesion.UsuarioId), ct)
                    : await EnviarAsync(new ActualizarProductoAhorro(
                        ProductoId: _ahorroIdEdicion,
                        UsuarioId: _sesion.UsuarioId,
                        Nombre: nombre,
                        NombreCorto: nombreCorto,
                        Descripcion: descripcion,
                        TasaInteresAnual: tasaValor,
                        SaldoMinimoApertura: saldoMinimo,
                        Terminos: CrearTerminos(),
                        Inactividad: CrearInactividad(),
                        RetieneImpuesto: NuevoAhorroRetieneImpuesto != _retieneImpuestoOriginal
                            ? NuevoAhorroRetieneImpuesto : null,
                        EliminarDescripcion: descripcion is null && _descripcionOriginal is not null), ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Producto de ahorro actualizado exitosamente.");
            }
            else
            {
                var comando = new CrearProductoAhorro(
                    Nombre: NuevoAhorroNombre.Trim(),
                    Tipo: NuevoAhorroTipo,
                    TasaInteresAnual: tasaValor,
                    UsuarioId: _sesion.UsuarioId,
                    SaldoMinimoApertura: NuevoAhorroSaldoMinimo ?? 0m,
                    PlazoMeses: NuevoAhorroPlazoMeses,
                    Descripcion: NuevoAhorroDescripcion?.Trim(),
                    RetieneImpuesto: NuevoAhorroRetieneImpuesto,
                    NombreCorto: NuevoAhorroNombreCorto.Trim(),
                    Terminos: CrearTerminos(),
                    Inactividad: CrearInactividad());

                var r = await EnviarAsync(comando, ct);
                if (!r.EsExitoso)
                {
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                _navigationStore.MostrarExito("Producto de ahorro creado exitosamente.");
            }

            _navigationStore.CloseModal();
            await _alGuardar(ct);
        }, ex => _navigationStore.MostrarErrorInesperado(ex, "Error al guardar producto de ahorro"));
    }

}
