using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Apertura de turno de ventanilla con fondo inicial.
/// </summary>
public sealed partial class CajaAperturaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    private bool _catalogosCargados;
    private bool _aperturaRegistrada;
    private long _revisionCarga;
    private Func<bool> CapturarContexto(bool incluirSeleccion = true)
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revisionCarga; var caja = CajaId; var cajero = CajeroId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga
            && (!incluirSeleccion || (caja == CajaId && cajero == CajeroId));
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(solicitud is AbrirTurno), TokenVida, ct);

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && PuedeEditar && !_aperturaRegistrada, TokenVida);
    }

    private bool TienePermisoOperacion => _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar);

    [ObservableProperty] private string _errorCarga = string.Empty;
    public bool HayErrorCarga => !string.IsNullOrWhiteSpace(ErrorCarga);
    public bool FaltanCatalogos => _catalogosCargados && !IsBusy && !HayErrorCarga && (Cajas.Count == 0 || Cajeros.Count == 0);
    public bool PuedeEditar => !IsBusy && !HayErrorCarga && !FaltanCatalogos;
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga))
        {
            OnPropertyChanged(nameof(HayErrorCarga));
            OnPropertyChanged(nameof(FaltanCatalogos));
            OnPropertyChanged(nameof(PuedeEditar));
            AbrirCommand.NotifyCanExecuteChanged();
        }
    }

    [ObservableProperty]
    private Guid _cajaId;

    [ObservableProperty]
    private Guid _cajeroId;

    [ObservableProperty]
    private decimal? _fondoInicial;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<PersonalDto> Cajeros { get; } = [];
    public string CajaResumen => Cajas.FirstOrDefault(c => c.Id == CajaId)?.Nombre ?? "Sin seleccionar";
    public string CajeroResumen => Cajeros.FirstOrDefault(c => c.Id == CajeroId)?.NombreCompleto ?? "Sin seleccionar";
    public string FondoResumen => FondoInicial is null ? "Sin ingresar" : $"$ {FondoInicial.Value:N2}";

    public CajaAperturaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Abriendo turno de ventanilla...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnCajaIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(CajaResumen));
        RevalidarSiTieneError(nameof(CajaId), ValidarCaja);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    partial void OnCajeroIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(CajeroResumen));
        RevalidarSiTieneError(nameof(CajeroId), ValidarCajero);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    partial void OnFondoInicialChanged(decimal? value)
    {
        OnPropertyChanged(nameof(FondoResumen));
        RevalidarSiTieneError(nameof(FondoInicial), ValidarFondo);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeAbrir() => TienePermisoOperacion && !_aperturaRegistrada && PuedeEditar && _catalogosCargados && !HasErrors;

    private bool ValidarCaja()
    {
        return ValidarSeleccion(Cajas.Select(c => c.Id), CajaId, nameof(CajaId), "Elija un equipo de caja para abrir el turno.");
    }

    private bool ValidarCajero()
    {
        return ValidarSeleccion(Cajeros.Select(c => c.Id), CajeroId, nameof(CajeroId), "Elija el cajero responsable del turno.");
    }

    private bool ValidarFondo()
    {
        bool valido = ValidarMontoNoNegativo(FondoInicial, nameof(FondoInicial), "fondo inicial");

        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private async Task AbrirAsync(CancellationToken ct)
    {
        if (!TienePermisoOperacion || _aperturaRegistrada || !PuedeEditar || !_catalogosCargados) return;
        LimpiarErrores();

        bool valido = ValidarCaja();
        valido &= ValidarCajero();
        valido &= ValidarFondo();
        if (!valido)
        {
            AbrirCommand.NotifyCanExecuteChanged();
            return;
        }

        var fondo = FondoInicial;
        if (fondo is null)
        {
            return;
        }

        decimal fondoValor = fondo.Value;
        var cajaId = CajaId; var cajeroId = CajeroId;
        var caja = CajaResumen;
        var cajero = CajeroResumen;
        _navigationStore.ShowConfirmation(
            title: "Confirmar apertura de turno",
            message: $"¿Abrir el turno de {cajero} con un fondo inicial de $ {fondoValor:N2}?",
            confirmText: "Abrir turno",
            confirmCommand: CrearConfirmacionVigente(async token => await EjecutarAperturaAsync(cajaId, cajeroId, fondoValor, token)),
            isDanger: false,
            details:
            [
                ("Equipo de caja:", caja),
                ("Cajero responsable:", cajero),
                ("Fondo inicial:", $"$ {fondoValor:N2}"),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAperturaAsync(Guid cajaId, Guid cajeroId, decimal fondoValor, CancellationToken ct)
    {
        if (!TienePermisoOperacion || _aperturaRegistrada || !PuedeEditar || CajaId != cajaId || CajeroId != cajeroId) return;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new AbrirTurno(cajaId, cajeroId, fondoValor, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _aperturaRegistrada = true; AbrirCommand.NotifyCanExecuteChanged();
            _navigationStore.MostrarExito($"Turno abierto correctamente con fondo de $ {fondoValor:N2}.");
            _navigationStore.IrATurno();
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.IrATurno();
    }

    /// <summary>Atajo de digitación: pone un fondo redondo sugerido.</summary>
    [RelayCommand]
    private void PonerFondo(string? fondo)
    {
        if (decimal.TryParse(fondo, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var valor) && valor >= 0)
        {
            FondoInicial = valor;
        }
    }

    [RelayCommand]
    private void Recargar()
    {
        if (IsBusy) return;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        _revisionCarga++;
        await EjecutarOperacionAsync(async () =>
        {

            ErrorCarga = string.Empty;
            var rCajas = await EnviarAsync(new ListarCajas(true), ct);
            if (rCajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }

                if (CajaId == Guid.Empty && Cajas.Count > 0)
                {
                    CajaId = Cajas[0].Id;
                }
                OnPropertyChanged(nameof(CajaResumen));
            }

            else
            {
                ErrorCarga = "No se pudieron cargar los equipos de caja. Usa Recargar para reintentar.";
                _navigationStore.MostrarErrores(rCajas.Errores);
            }

            var rPersonal = await EnviarAsync(new ListarPersonal(true), ct);
            if (rPersonal.EsExitoso)
            {
                Cajeros.Clear();
                foreach (var p in rPersonal.Valor)
                {
                    Cajeros.Add(p);
                }

                if (CajeroId == Guid.Empty && Cajeros.Count > 0)
                {
                    CajeroId = Cajeros[0].Id;
                }
                OnPropertyChanged(nameof(CajeroResumen));
            }
            else
            {
                ErrorCarga = "No se pudieron cargar los cajeros. Usa Recargar para reintentar.";
                _navigationStore.MostrarErrores(rPersonal.Errores);
            }
            _catalogosCargados = true;
        }, ex =>
        {
            ErrorCarga = "No se pudieron cargar los datos de apertura. Usa Recargar para reintentar.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Cargando equipos de caja y cajeros...");
    }
}
