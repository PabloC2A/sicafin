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

public sealed record CajeroAperturaOpcion(Guid Id, string NombreCompleto)
{
    // Avalonia usa ToString() para nombrar en UI Automation la selección cuando la lista está cerrada.
    public override string ToString() => NombreCompleto;
}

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
    private IReadOnlyList<TurnoCajaDto> _turnosAbiertos = [];
    private bool _turnosConsultados;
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
    public IReadOnlyList<EquipoCajaOpcion> OpcionesCajas { get; private set; } = [];
    public ObservableCollection<PersonalDto> Cajeros { get; } = [];
    public IReadOnlyList<CajeroAperturaOpcion> OpcionesCajeros { get; private set; } = [];
    public string CajaResumen => Cajas.FirstOrDefault(c => c.Id == CajaId)?.Nombre ?? "Sin seleccionar";
    public string CajeroResumen => Cajeros.FirstOrDefault(c => c.Id == CajeroId)?.NombreCompleto ?? "Sin seleccionar";
    public string FondoResumen => FondoInicial is null ? "Sin ingresar" : $"$ {FondoInicial.Value:N2}";
    public bool CajaOcupada => _turnosAbiertos.Any(t => t.CajaId == CajaId);
    public bool TieneTurnoPropio => _turnosAbiertos.Any(t => string.Equals(t.OperadorUsuario, _sesion.Codigo, StringComparison.OrdinalIgnoreCase));
    private bool OperadorSeleccionadoOcupado => Cajeros.FirstOrDefault(p => p.Id == CajeroId) is { } personal
        && _turnosAbiertos.Any(t => t.PersonalId == personal.Id || ((personal.UsuarioId is null || personal.UsuarioId == _sesion.Id) &&
            string.Equals(t.OperadorUsuario, _sesion.Codigo, StringComparison.OrdinalIgnoreCase)));
    public string EstadoCajaSeleccionada => !_turnosConsultados
        ? "La disponibilidad de caja aún no está confirmada. Use Recargar antes de abrir."
        : _turnosAbiertos.FirstOrDefault(t => t.CajaId == CajaId) is { } turno
        ? $"Esta caja está ocupada por {turno.OperadorUsuario} desde {turno.AperturaEn:dd/MM/yyyy HH:mm}. Ese operador debe realizar el arqueo y cierre. Abrir el turno como administrador no transfiere su efectivo."
        : TieneTurnoPropio && OperadorSeleccionadoOcupado ? "Su usuario ya tiene un turno abierto. Vuelva a Ventanilla para usarlo o cerrarlo."
        : OperadorSeleccionadoOcupado ? "El cajero seleccionado ya tiene un turno abierto. Debe usarlo o cerrarlo antes de abrir otro."
        : "La caja está disponible. Revise a qué usuario se asignará el turno antes de confirmar.";
    public string AsignacionTurno => Cajeros.FirstOrDefault(p => p.Id == CajeroId) is { } personal
        ? personal.UsuarioId is null || personal.UsuarioId == _sesion.Id
            ? $"Operará el usuario {_sesion.Codigo}."
            : $"Operará el usuario vinculado a {personal.NombreCompleto}. Usted ({_sesion.Codigo}) solo registra la apertura; para depósitos y retiros debe ingresar el operador asignado."
        : "Seleccione el cajero responsable para identificar quién operará el turno.";
    private void ActualizarEstadoTurnos()
    {
        OnPropertyChanged(nameof(CajaOcupada)); OnPropertyChanged(nameof(TieneTurnoPropio));
        OnPropertyChanged(nameof(EstadoCajaSeleccionada)); OnPropertyChanged(nameof(AsignacionTurno));
        AbrirCommand.NotifyCanExecuteChanged();
    }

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
        ActualizarEstadoTurnos();
        OnPropertyChanged(nameof(CajaResumen));
        RevalidarSiTieneError(nameof(CajaId), ValidarCaja);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    partial void OnCajeroIdChanged(Guid value)
    {
        ActualizarEstadoTurnos();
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

    private bool PuedeAbrir() => TienePermisoOperacion && !_aperturaRegistrada && PuedeEditar && _catalogosCargados
        && _turnosConsultados && !CajaOcupada && !OperadorSeleccionadoOcupado && !HasErrors;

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
        if (FondoInicial is null)
        {
            AsignarError(nameof(FondoInicial), "Ingrese el fondo inicial de la caja.");
            return false;
        }

        return ValidarMontoNoNegativo(FondoInicial, nameof(FondoInicial), "fondo inicial");
    }

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private async Task AbrirAsync(CancellationToken ct)
    {
        if (!TienePermisoOperacion || _aperturaRegistrada || !PuedeEditar || !_catalogosCargados
            || !_turnosConsultados || CajaOcupada || OperadorSeleccionadoOcupado) return;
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
                ("Asignación:", AsignacionTurno),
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
                await CargarAsync(ct);
                return;
            }

            _aperturaRegistrada = true; AbrirCommand.NotifyCanExecuteChanged();
            _navigationStore.MostrarExito($"Turno abierto correctamente con fondo de $ {fondoValor:N2}. {AsignacionTurno}");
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
            _turnosConsultados = false;
            var rCajas = await EnviarAsync(new ListarCajas(true), ct);
            if (rCajas.EsExitoso)
            {
                var cajaAnterior = CajaId;
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }

                OpcionesCajas = Cajas.Select(c => new EquipoCajaOpcion(c.Id, c.Nombre)).ToArray();
                OnPropertyChanged(nameof(OpcionesCajas));
                var cajaVigente = Cajas.Any(c => c.Id == cajaAnterior)
                    ? cajaAnterior : Cajas.FirstOrDefault()?.Id ?? Guid.Empty;
                if (CajaId == cajaVigente)
                    OnPropertyChanged(nameof(CajaId));
                else
                    CajaId = cajaVigente;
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
                var cajeroAnterior = CajeroId;
                Cajeros.Clear();
                foreach (var p in rPersonal.Valor)
                {
                    Cajeros.Add(p);
                }

                OpcionesCajeros = Cajeros.Select(p => new CajeroAperturaOpcion(p.Id, p.NombreCompleto)).ToArray();
                OnPropertyChanged(nameof(OpcionesCajeros));
                var cajeroVigente = Cajeros.Any(p => p.Id == cajeroAnterior)
                    ? cajeroAnterior
                    : (Cajeros.FirstOrDefault(p => p.UsuarioId == _sesion.Id) ?? Cajeros.FirstOrDefault())?.Id ?? Guid.Empty;
                if (CajeroId == cajeroVigente)
                    OnPropertyChanged(nameof(CajeroId));
                else
                    CajeroId = cajeroVigente;
                OnPropertyChanged(nameof(CajeroResumen));
            }
            else
            {
                ErrorCarga = "No se pudieron cargar los cajeros. Usa Recargar para reintentar.";
                _navigationStore.MostrarErrores(rPersonal.Errores);
            }
            _catalogosCargados = true;
            if (string.IsNullOrWhiteSpace(ErrorCarga))
            {
                var turnos = await EnviarAsync(new ListarTurnos(SoloAbiertos: true), ct);
                if (turnos.EsExitoso)
                {
                    _turnosAbiertos = turnos.Valor.Where(t => t.EstaAbierto).ToArray();
                    _turnosConsultados = true;
                    if (CajaOcupada && Cajas.FirstOrDefault(c => _turnosAbiertos.All(t => t.CajaId != c.Id)) is { } libre)
                        CajaId = libre.Id;
                }
                else ErrorCarga = "No se pudo comprobar qué cajas están ocupadas. Recargue antes de abrir un turno.";
            }
            ActualizarEstadoTurnos();
        }, ex =>
        {
            ErrorCarga = "No se pudieron cargar los datos de apertura. Usa Recargar para reintentar.";
            _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Cargando equipos de caja y cajeros...");
    }
}
