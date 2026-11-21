using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Apertura de libreta (equivale al create de savings-account de Mifos):
/// socio + producto + depósito inicial opcional.
/// </summary>
public sealed partial class AhorroAperturaViewModel : TurnoCajaBase
{
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var socio = Socio?.Id;
        var producto = ProductoId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && socio == Socio?.Id && producto == ProductoId;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = solicitud is ListarProductosAhorro ? (Func<bool>)(() => true) : CapturarContexto();
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private readonly IFechaOperativa _fecha;
    private bool _registroCompletado;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorCatalogos))]
    private string? _errorCatalogos;
    public bool HayErrorCatalogos => !string.IsNullOrWhiteSpace(ErrorCatalogos);

    [ObservableProperty]
    private SocioOperativoDto? _socio;

    [ObservableProperty]
    private Guid _productoId;

    [ObservableProperty]
    private decimal? _depositoInicial;

    [ObservableProperty]
    private int? _plazoDias;

    [ObservableProperty]
    private bool _enviarAAprobacion;

    public ObservableCollection<ProductoAhorroDto> Productos { get; } = [];

    public ProductoAhorroDto? ProductoSeleccionado =>
        Productos.FirstOrDefault(p => p.Id == ProductoId);

    public string ProductoResumen => ProductoSeleccionado?.Nombre ?? "Sin seleccionar";
    public string TipoProductoResumen => ProductoSeleccionado is null
        ? "Tipo sin definir"
        : ProductoSeleccionado.Tipo == "PlazoFijo" ? "Depósito a plazo fijo" : "Ahorro a la vista";
    public string DepositoResumen => EnviarAAprobacion ? "Se recibe al activar la cuenta" : DepositoInicial is > 0 ? $"$ {DepositoInicial.Value:N2}" : "Sin depósito inicial";

    public bool EsPlazoFijo => ProductoSeleccionado?.Tipo == "PlazoFijo";
    public bool PuedeEnviarAAprobacion => !EsPlazoFijo;
    public string TextoAccion => EnviarAAprobacion ? "Enviar solicitud" : "Abrir cuenta de ahorro";

    public int PlazoSugerido => (ProductoSeleccionado?.PlazoMeses ?? 0) * 30;

    /// <summary>Mínimo de apertura del producto elegido (0 = sin mínimo).</summary>
    public decimal MinimoApertura => ProductoSeleccionado?.SaldoMinimoApertura ?? 0m;

    public string EtiquetaDeposito => MinimoApertura > 0
        ? $"Depósito inicial * (mínimo $ {MinimoApertura:N2})"
        : "Depósito inicial (opcional)";

    public string VencimientoTexto => !EsPlazoFijo || PlazoDias is null or <= 0
        ? string.Empty
        : $"Vence el {_fecha.Hoy.AddDays(PlazoDias.Value):dd/MM/yyyy} ({PlazoDias} días)";

    protected override string TextoSinTurno => "Sin turno abierto (para recibir efectivo, abra un turno)";

    /// <summary>Texto inline bajo el selector de socio (sin control bindeado).</summary>
    public string? ErrorSocio => ObtenerError(nameof(Socio));

    public AhorroAperturaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha, IDialogService dialogos)
    {
        BusyMessage = "Abriendo libreta...";
        _fecha = fecha;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        IniciarCarga(CargarCatalogosAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnProductoIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(ProductoSeleccionado));
        OnPropertyChanged(nameof(ProductoResumen));
        OnPropertyChanged(nameof(TipoProductoResumen));
        OnPropertyChanged(nameof(MinimoApertura));
        OnPropertyChanged(nameof(EtiquetaDeposito));
        OnPropertyChanged(nameof(EsPlazoFijo));
        OnPropertyChanged(nameof(PuedeEnviarAAprobacion));
        OnPropertyChanged(nameof(PlazoSugerido));
        OnPropertyChanged(nameof(VencimientoTexto));
        if (EsPlazoFijo && PlazoDias is null && PlazoSugerido > 0)
            PlazoDias = PlazoSugerido;
        if (EsPlazoFijo) EnviarAAprobacion = false;
        RevalidarSiTieneError(nameof(ProductoId), ValidarProducto);
        RevalidarSiTieneError(nameof(DepositoInicial), ValidarDeposito);
        if (EsPlazoFijo)
        {
            RevalidarSiTieneError(nameof(PlazoDias), ValidarPlazoDpf);
        }

        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnEnviarAAprobacionChanged(bool value)
    {
        OnPropertyChanged(nameof(TextoAccion));
        OnPropertyChanged(nameof(DepositoResumen));
        RevalidarSiTieneError(nameof(DepositoInicial), ValidarDeposito);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnSocioChanged(SocioOperativoDto? value)
    {
        RevalidarSiTieneError(nameof(Socio), ValidarSocio);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Atajo de digitación: pone un depósito redondo sugerido.</summary>
    [RelayCommand]
    private void PonerDeposito(string? monto)
    {
        if (decimal.TryParse(monto, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var valor) && valor >= 0)
        {
            DepositoInicial = valor;
        }
    }

    partial void OnDepositoInicialChanged(decimal? value)
    {
        OnPropertyChanged(nameof(DepositoResumen));
        RevalidarSiTieneError(nameof(DepositoInicial), ValidarDeposito);
        if (EsPlazoFijo)
        {
            RevalidarSiTieneError(nameof(DepositoInicial), ValidarMontoDpf);
        }

        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnPlazoDiasChanged(int? value)
    {
        OnPropertyChanged(nameof(VencimientoTexto));
        RevalidarSiTieneError(nameof(PlazoDias), ValidarPlazoDpf);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorSocio));
    }

    private bool PuedeRegistrar() => !IsBusy && !HasErrors && !HayErrorCatalogos && !_registroCompletado;

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy)) RegistrarCommand.NotifyCanExecuteChanged();
    }

    private void MarcarRegistroCompletado()
    {
        _registroCompletado = true;
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        bool valido = ValidarSocio();
        valido &= ValidarProducto();
        if (!EnviarAAprobacion) valido &= ValidarDeposito();
        if (EsPlazoFijo)
        {
            valido &= ValidarMontoDpf();
            valido &= ValidarPlazoDpf();
        }

        return valido;
    }

    private bool ValidarSocio()
    {
        bool valido = Socio?.EstaActivo == true;
        AsignarError(nameof(Socio), valido ? null : TextosComunes.ElijaSocio);
        return valido;
    }

    private bool ValidarProducto()
    {
        return ValidarSeleccion(Productos.Select(p => p.Id), ProductoId, nameof(ProductoId), "Elija el tipo de ahorro.");
    }

    private bool ValidarDeposito()
    {
        if (EnviarAAprobacion)
        {
            AsignarError(nameof(DepositoInicial), null);
            return true;
        }

        if (MinimoApertura > 0)
        {
            bool cumple = DepositoInicial is not null && DepositoInicial.Value >= MinimoApertura;
            AsignarError(nameof(DepositoInicial), cumple ? null : $"El depósito inicial mínimo es $ {MinimoApertura:N2}.");
            return cumple;
        }

        bool valido = ValidarMontoNoNegativo(DepositoInicial, nameof(DepositoInicial), "depósito inicial");

        return valido;
    }

    private bool ValidarMontoDpf()
    {
        bool valido = ValidarMontoPositivo(DepositoInicial, nameof(DepositoInicial), "depósito inicial del plazo fijo");

        return valido;
    }

    private bool ValidarPlazoDpf()
    {
        bool valido = ValidarEnteroPositivo(PlazoDias, nameof(PlazoDias), "plazo en días");

        return valido;
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(
            socio =>
            {
                if (!vigente()) return;
                if (!socio.EstaActivo)
                {
                    _navigationStore.MostrarError($"El socio está en estado '{socio.Estado}'. Solo se admiten socios activos.");
                    return;
                }

                Socio = socio;
            },
            string.Empty);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (IsBusy || HayErrorCatalogos || _registroCompletado) return;
        if (!ValidarFormulario())
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var socio = Socio;
        if (socio is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            if (EnviarAAprobacion)
            {
                var solicitud = await EnviarAsync(new SolicitarCuentaAhorro(
                    socio.Id, ProductoId, usuarioId), ct);
                if (!solicitud.EsExitoso)
                {
                    _navigationStore.MostrarErrores(solicitud.Errores);
                    return;
                }

                MarcarRegistroCompletado();
                if (_navigationStore.ObtenerAhorroRegistro(usuarioId, socio.Id) == ProductoId)
                    _navigationStore.CompletarAhorroRegistro(usuarioId, socio.Id);
                _navigationStore.MostrarExito("Solicitud enviada para revisión.", "Solicitud registrada");
                _navigationStore.SolicitarNavegacion(Rutas.SolicitudesAhorro);
                return;
            }

            if (EsPlazoFijo)
            {
                await RegistrarDpfAsync(usuarioId, ct);
                return;
            }

            // Apertura y depósito inicial van en UN solo comando (una transacción):
            // si el depósito no procede, la libreta no se abre.
            Guid? medioEfectivo = null;
            if (DepositoInicial is > 0)
            {
                await CargarTurnoAsync(ct);
                medioEfectivo = await ResolverMedioEfectivoAsync(ct);
                if (medioEfectivo is null)
                {
                    return;
                }
            }

            var r = await EnviarAsync(new AbrirCuentaAhorro(
                socio.Id, ProductoId, usuarioId,
                DepositoInicial is > 0 ? DepositoInicial : null,
                medioEfectivo,
                DepositoInicial is > 0 ? TurnoActivo?.Id : null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            var nuevaCuentaId = r.Valor;
            MarcarRegistroCompletado();
            if (_navigationStore.ObtenerAhorroRegistro(_sesion.UsuarioId, Socio!.Id) == ProductoId)
                _navigationStore.CompletarAhorroRegistro(_sesion.UsuarioId, Socio.Id);
            _navigationStore.MostrarExito(
                DepositoInicial is > 0
                    ? $"Libreta de ahorro creada con depósito inicial de $ {DepositoInicial.Value:N2}."
                    : "Libreta de ahorro creada exitosamente.",
                "Apertura exitosa");

            await NavegarCuentaCreadaAsync(socio.Id, nuevaCuentaId, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.IrAAhorros();
    }

    private async Task RegistrarDpfAsync(string usuarioId, CancellationToken ct)
    {
        if (DepositoInicial is not > 0)
        {
            ValidarMontoPositivo(DepositoInicial, nameof(DepositoInicial), "depósito inicial del plazo fijo");
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        if (PlazoDias is not > 0)
        {
            ValidarEnteroPositivo(PlazoDias, nameof(PlazoDias), "plazo en días");
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        await CargarTurnoAsync(ct);
        if (await ResolverMedioEfectivoAsync(ct) is not { } medioEfectivo)
        {
            return;
        }

        var r = await EnviarAsync(new ConstituirDpf(
            Socio!.Id, ProductoId, DepositoInicial.Value, PlazoDias.Value,
            medioEfectivo, TurnoActivo?.Id, usuarioId), ct);
        if (!r.EsExitoso)
        {
            _navigationStore.MostrarErrores(r.Errores);
            return;
        }

        MarcarRegistroCompletado();
        if (_navigationStore.ObtenerAhorroRegistro(_sesion.UsuarioId, Socio!.Id) == ProductoId)
                _navigationStore.CompletarAhorroRegistro(_sesion.UsuarioId, Socio.Id);
            _navigationStore.MostrarExito(
            $"Plazo fijo listo: {PlazoDias} días. {VencimientoTexto}", "Plazo fijo listo");

        await NavegarCuentaCreadaAsync(Socio.Id, r.Valor, ct);
    }

    private async Task NavegarCuentaCreadaAsync(Guid socioId, Guid cuentaId, CancellationToken ct)
    {
        try
        {
            var cuentas = await EnviarAsync(new ListarCuentasAhorro(socioId), ct);
            var nueva = cuentas.EsExitoso ? cuentas.Valor.FirstOrDefault(c => c.Id == cuentaId) : null;
            if (nueva is not null)
            {
                _navigationStore.IrAAhorros(nueva.NumeroCuenta);
                return;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) { _navigationStore.RegistrarErrorInesperado(ex, "Consulta de cuenta recién creada"); }
        _navigationStore.MostrarAdvertencia("La cuenta se creó, pero no se pudo consultar su ficha. Busque las cuentas del socio antes de volver a abrir otra.");
        _navigationStore.IrAAhorros();
    }

    /// <summary>
    /// Medio de pago en efectivo activo (ventanilla). Sin él se informa y se aborta:
    /// nunca se sustituye en silencio por otro medio (transferencia, cheque...).
    /// </summary>
    private async Task<Guid?> ResolverMedioEfectivoAsync(CancellationToken ct)
    {
        if (TurnoActivo is null)
        {
            _navigationStore.MostrarError("Consulte un turno de caja abierto antes de recibir el depósito inicial.");
            return null;
        }
        var medios = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct);
        if (!medios.EsExitoso)
        {
            _navigationStore.MostrarErrores(medios.Errores);
            return null;
        }

        var efectivo = medios.Valor.FirstOrDefault(m => m.EsEfectivo);
        if (efectivo is null)
        {
            _navigationStore.MostrarError("No hay forma de recibir efectivo activa.");
            return null;
        }

        return efectivo.Id;
    }

    private async Task CargarCatalogosAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            ErrorCatalogos = null;
            var r = await EnviarAsync(new ListarProductosAhorro(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                Productos.Clear();
                foreach (var p in r.Valor)
                {
                    Productos.Add(p);
                }

                if (ProductoId == Guid.Empty) ProductoId = Productos.FirstOrDefault()?.Id ?? Guid.Empty;
                else OnProductoIdChanged(ProductoId);
            }
            else
            {
                ErrorCatalogos = "No se pudieron cargar los productos. Actualice el catálogo antes de abrir una cuenta.";
                _navigationStore.MostrarErrores(r.Errores);
            }

            await CargarTurnoAsync(ct);
        }, ex =>
        {
            ErrorCatalogos = "No se pudieron cargar los productos de ahorro. Vuelva a actualizar.";
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar los productos de ahorro");
        }, mensaje: "Cargando productos de ahorro...");
    }

    [RelayCommand]
    private Task RecargarCatalogosAsync(CancellationToken ct) => IsBusy ? Task.CompletedTask : CargarCatalogosAsync(ct);

    private async Task CargarTurnoAsync(CancellationToken ct)
    {
        try
        {
            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo consultar el turno de caja");
        }
    }
}
