using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed record GaranteSolicitudItem(Guid SocioId, string Nombres, string Cedula, decimal Monto);
public sealed record GarantiaSolicitudItem(string Descripcion, decimal Valor);

/// <summary>
/// Solicitud de crédito con garante solidario y garantías prendarias.
/// </summary>
public sealed partial class CreditoSolicitudViewModel : ViewModelBase
{
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var socio = SocioSolicitante?.Id;
        var producto = ProductoId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && (!incluirSeleccion || (socio == SocioSolicitante?.Id && producto == ProductoId));
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto(solicitud is not SICAFIN.Application.Productos.Consultas.ListarProductosCredito);
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, contexto, TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private SocioOperativoDto? _socioSolicitante;

    [ObservableProperty]
    private Guid _productoId;

    [ObservableProperty]
    private decimal _montoSolicitado = 1000m;

    [ObservableProperty]
    private int _plazoMeses = 12;

    [ObservableProperty]
    private string _descripcionGarantia = string.Empty;

    [ObservableProperty]
    private decimal? _valorDeclaradoGarantia;

    [ObservableProperty]
    private int _pasoSolicitud;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta))]
    private string? _errorConsulta;

    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);

    public ObservableCollection<ProductoCreditoDto> Productos { get; } = [];
    public ObservableCollection<GaranteSolicitudItem> Garantes { get; } = [];
    public ObservableCollection<GarantiaSolicitudItem> Garantias { get; } = [];

    public ProductoCreditoDto? ProductoSeleccionado => Productos.FirstOrDefault(p => p.Id == ProductoId);

    public bool CondicionesFueraDeRango => ProductoSeleccionado is { } producto
        && (MontoSolicitado < producto.MontoMinimo
            || MontoSolicitado > producto.MontoMaximo
            || PlazoMeses < 1
            || PlazoMeses > producto.PlazoMaximoMeses);

    public string LimitesProductoTexto => ProductoSeleccionado is { } producto
        ? $"Use un monto entre $ {producto.MontoMinimo:N2} y $ {producto.MontoMaximo:N2}, con un plazo de 1 a {producto.PlazoMaximoMeses} meses."
        : string.Empty;

    public bool FaltaGaranteRequerido => ProductoSeleccionado?.RequiereGarante == true && Garantes.Count == 0;

    /// <summary>
    /// Cuota mensual estimada (plan francés, misma fórmula del dominio,
    /// solo referencial para el resumen previo al registro).
    /// </summary>
    public decimal? CuotaEstimada
    {
        get
        {
            var producto = ProductoSeleccionado;
            if (producto is null || MontoSolicitado <= 0 || PlazoMeses <= 0 || producto.TasaInteresAnual < 0)
            {
                return null;
            }

            return SICAFIN.Domain.Creditos.CalculadoraCredito.CuotaMensual(MontoSolicitado, producto.TasaInteresAnual, PlazoMeses);
        }
    }

    public decimal TotalGarantias => Garantias.Sum(g => g.Valor);

    /// <summary>
    /// Validador por paso del asistente: 0 socio, 1 línea/monto/plazo,
    /// 2 respaldos, 3 resumen (lo valida el Registrar).
    /// </summary>
    public Func<int, bool> ValidadorPaso => ValidarPaso;

    private bool ValidarPaso(int paso)
    {
        switch (paso)
        {
            case 0:
                return ValidarSocio();
            case 1:
                var productoValido = ValidarProducto();
                var montoValido = ValidarMonto();
                var plazoValido = ValidarPlazo();
                return productoValido && montoValido && plazoValido;
            case 2:
                var garantesValidos = ValidarGarantes();
                var garantiaPendienteValida = ValidarGarantiaPendiente();
                return garantesValidos && garantiaPendienteValida;
            default:
                return true;
        }
    }

    /// <summary>Texto inline bajo el selector de socio (sin control bindeado).</summary>
    public string? ErrorSocioSolicitante => ObtenerError(nameof(SocioSolicitante));

    /// <summary>Texto inline bajo la lista de garantes (validación de colección).</summary>
    public string? ErrorGarantes => ObtenerError("Garantes");

    public CreditoSolicitudViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Registrando solicitud de crédito...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Garantes.CollectionChanged += AlCambiarGarantes;
        Garantias.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(TotalGarantias));
            RegistrarCommand.NotifyCanExecuteChanged();
        };
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorSocioSolicitante));
        OnPropertyChanged(nameof(ErrorGarantes));
    }

    partial void OnProductoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(ProductoSeleccionado));
        OnPropertyChanged(nameof(CuotaEstimada));
        OnPropertyChanged(nameof(CondicionesFueraDeRango));
        OnPropertyChanged(nameof(LimitesProductoTexto));
        OnPropertyChanged(nameof(FaltaGaranteRequerido));
        RevalidarSiTieneError(nameof(ProductoId), ValidarProducto);
        RevalidarSiTieneError(nameof(MontoSolicitado), ValidarMonto);
        RevalidarSiTieneError(nameof(PlazoMeses), ValidarPlazo);
        RevalidarSiTieneError("Garantes", ValidarGarantes);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnSocioSolicitanteChanged(SocioOperativoDto? value)
    {
        RevalidarSiTieneError(nameof(SocioSolicitante), ValidarSocio);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoSolicitadoChanged(decimal value)
    {
        OnPropertyChanged(nameof(CuotaEstimada));
        OnPropertyChanged(nameof(CondicionesFueraDeRango));
        RevalidarSiTieneError(nameof(MontoSolicitado), ValidarMonto);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnPlazoMesesChanged(int value)
    {
        OnPropertyChanged(nameof(CuotaEstimada));
        OnPropertyChanged(nameof(CondicionesFueraDeRango));
        RevalidarSiTieneError(nameof(PlazoMeses), ValidarPlazo);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnDescripcionGarantiaChanged(string value)
    {
        RevalidarSiTieneError(nameof(DescripcionGarantia), ValidarGarantiaPendiente);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnValorDeclaradoGarantiaChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(ValorDeclaradoGarantia), ValidarGarantiaPendiente);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private void AlCambiarGarantes(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(FaltaGaranteRequerido));
        RevalidarSiTieneError("Garantes", ValidarGarantes);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void AbrirSelectorSolicitante()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio =>
            {
                if (!vigente()) return;
                if (!socio.EstaActivo)
                {
                    _navigationStore.MostrarError($"El socio '{socio.NombreCompleto}' se encuentra en estado '{socio.Estado}'. Solo se admiten socios activos o aprobados.");
                    return;
                }

                SocioSolicitante = socio;
            },
            string.Empty);
    }

    [RelayCommand]
    private void AbrirSelectorGarante()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            garante =>
            {
                if (!vigente()) return;
                if (garante.Id == SocioSolicitante?.Id)
                {
                    _navigationStore.MostrarError("El solicitante no puede ser su propio garante solidario.");
                    return;
                }

                if (Garantes.Any(g => g.SocioId == garante.Id))
                {
                    _navigationStore.MostrarError("Este socio ya está agregado como garante a la solicitud.");
                    return;
                }

                Garantes.Add(new GaranteSolicitudItem(
                    garante.Id,
                    garante.NombreCompleto,
                    garante.NumeroDocumento,
                    MontoSolicitado));
            },
            string.Empty);
    }

    [RelayCommand]
    private void QuitarGarante(GaranteSolicitudItem item)
    {
        if (item != null)
        {
            Garantes.Remove(item);
        }
    }

    [RelayCommand]
    private void AgregarGarantia()
    {
        bool descripcionOk = !string.IsNullOrWhiteSpace(DescripcionGarantia);
        AsignarError(
            nameof(DescripcionGarantia),
            descripcionOk ? null : "Ingrese la descripción de la garantía (ej: Pagaré, Hipoteca, Vehículo).");

        bool valorOk = ValidarMontoPositivo(ValorDeclaradoGarantia, nameof(ValorDeclaradoGarantia), "valor declarado de la garantía");

        if (!descripcionOk || !valorOk)
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        Garantias.Add(new GarantiaSolicitudItem(DescripcionGarantia.Trim(), ValorDeclaradoGarantia!.Value));
        DescripcionGarantia = string.Empty;
        ValorDeclaradoGarantia = null;
    }

    [RelayCommand]
    private void QuitarGarantia(GarantiaSolicitudItem item)
    {
        if (item != null)
        {
            Garantias.Remove(item);
        }
    }

    private bool _registroCompletado;
    private bool PuedeRegistrar() => !IsBusy && !_registroCompletado && !HayErrorConsulta && !HasErrors && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosSolicitar);

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        bool valido = ValidarSocio();
        valido &= ValidarProducto();
        valido &= ValidarMonto();
        valido &= ValidarPlazo();
        valido &= ValidarGarantes();
        valido &= ValidarGarantiaPendiente();

        return valido;
    }

    private bool ValidarSocio()
    {
        bool valido = SocioSolicitante?.EstaActivo == true;
        AsignarError(nameof(SocioSolicitante), valido ? null : TextosComunes.ElijaSocio);
        return valido;
    }

    private bool ValidarProducto()
    {
        bool valido = ProductoSeleccionado is not null;
        AsignarError(nameof(ProductoId), valido ? null : "Elija el tipo de crédito (lista oficial).");
        return valido;
    }

    private bool ValidarMonto()
    {
        var producto = ProductoSeleccionado;
        if (producto is null)
        {
            return false;
        }

        bool valido = MontoSolicitado >= producto.MontoMinimo && MontoSolicitado <= producto.MontoMaximo;
        AsignarError(
            nameof(MontoSolicitado),
            valido ? null : $"El monto debe estar entre $ {producto.MontoMinimo:N2} y $ {producto.MontoMaximo:N2} para el producto '{producto.Nombre}'.");
        return valido;
    }

    private bool ValidarPlazo()
    {
        var producto = ProductoSeleccionado;
        if (producto is null)
        {
            return false;
        }

        bool valido = PlazoMeses >= 1 && PlazoMeses <= producto.PlazoMaximoMeses;
        AsignarError(
            nameof(PlazoMeses),
            valido ? null : $"El plazo debe ser de 1 a {producto.PlazoMaximoMeses} meses.");
        return valido;
    }

    private bool ValidarGarantes()
    {
        var producto = ProductoSeleccionado;
        if (producto is null || !producto.RequiereGarante || Garantes.Count > 0)
        {
            AsignarError("Garantes", null);
            return true;
        }

        AsignarError("Garantes", $"El producto '{producto.Nombre}' exige al menos un garante solidario registrado.");
        return false;
    }

    private bool ValidarGarantiaPendiente()
    {
        if (string.IsNullOrWhiteSpace(DescripcionGarantia) && ValorDeclaradoGarantia is null)
        {
            AsignarError(nameof(DescripcionGarantia), null);
            AsignarError(nameof(ValorDeclaradoGarantia), null);
            return true;
        }

        bool valido = true;

        if (string.IsNullOrWhiteSpace(DescripcionGarantia))
        {
            AsignarError(nameof(DescripcionGarantia), "Ingrese la descripción de la garantía (ej: Pagaré, Hipoteca, Vehículo).");
            valido = false;
        }
        else
        {
            AsignarError(nameof(DescripcionGarantia), null);
        }

        if (!ValidarMontoPositivo(ValorDeclaradoGarantia, nameof(ValorDeclaradoGarantia), "valor declarado de la garantía"))
        {
            valido = false;
        }

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (IsBusy || _registroCompletado || HayErrorConsulta || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CreditosSolicitar)) return;
        if (!ValidarFormulario())
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var producto = ProductoSeleccionado;
        var socio = SocioSolicitante;
        if (producto is null || socio is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            // Solicitud + garantes + garantías en UN solo comando (una transacción):
            // un garante inválido rechaza la solicitud completa en vez de dejarla a medias.
            var r = await EnviarAsync(new SolicitarCredito(
                socio.Id, producto.Id, MontoSolicitado, PlazoMeses, _sesion.UsuarioId,
                [.. Garantes.Select(g => new GaranteSolicitado(g.SocioId, g.Monto))],
                [.. Garantias.Select(g => new GarantiaSolicitada(g.Descripcion, g.Valor))]), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _registroCompletado = true; RegistrarCommand.NotifyCanExecuteChanged();
            var nuevoCreditoId = r.Valor;

            _navigationStore.MostrarExito("¡Solicitud de crédito ingresada exitosamente! Lista para revisión gerencial.", "Solicitud Registrada");
            _navigationStore.IrACreditos(nuevoCreditoId);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.IrACreditos();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarProductosCredito(SoloActivos: true), ct);
            ct.ThrowIfCancellationRequested();
            if (r.EsExitoso)
            {
                Productos.Clear();
                foreach (var p in r.Valor)
                {
                    Productos.Add(p);
                }

                if (ProductoId == Guid.Empty && Productos.Count > 0)
                {
                    ProductoId = Productos[0].Id;
                }
            }
            else
            {
                ErrorConsulta = "No se pudieron cargar los productos de crédito. Vuelva a abrir la solicitud para intentar de nuevo.";
                _navigationStore.MostrarErrores(r.Errores);
            }
        }, ex =>
        {
            ErrorConsulta = "No se pudieron cargar los productos de crédito. Vuelva a abrir la solicitud para intentar de nuevo.";
            _navigationStore.MostrarErrorInesperado(ex);
        });
    }
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(HayErrorConsulta)) RegistrarCommand.NotifyCanExecuteChanged();
    }
}
