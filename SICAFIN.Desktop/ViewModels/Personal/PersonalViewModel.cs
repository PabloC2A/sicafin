using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Personal;

/// <summary>
/// Fila presentacional de personal (une personal + nombre de sucursal).
/// </summary>
public sealed record PersonalFila(
    Guid Id,
    string NombreCompleto,
    string Cedula,
    string Celular,
    string Sucursal,
    bool EsOficial,
    string? Puesto,
    bool Activo);

/// <summary>
/// Administración de personal: altas y bajas (equivale a la gestión de
/// staff de Mifos). Sin paginado: la nómina cabe en una sola tabla.
/// </summary>
public sealed partial class PersonalViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private CancellationTokenSource? _cargaPersonal;
    private int _revisionCarga;

    [ObservableProperty]
    private bool _mostrarInactivos;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ObservableCollection<PersonalFila> Filas { get; } = [];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];

    public PaginadorLista<PersonalFila> PaginadorFilas { get; } = new(8);

    public IEnumerable<PersonalFila> FilasVisibles => string.IsNullOrWhiteSpace(SearchText)
        ? Filas
        : Filas.Where(f =>
            f.NombreCompleto.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            f.Cedula.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            f.Celular.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            f.Sucursal.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    public bool MostrarVacio => !FilasVisibles.Any();

    // ---- Formulario (vive en diálogo modal) ----
    [ObservableProperty] private string _nombres = string.Empty;
    [ObservableProperty] private string _apellidos = string.Empty;
    [ObservableProperty] private string _cedula = string.Empty;
    [ObservableProperty] private string _celular = string.Empty;
    [ObservableProperty] private Guid _sucursalId;
    [ObservableProperty] private bool _esOficialCredito;
    [ObservableProperty] private string? _email;
    [ObservableProperty] private string? _puesto;
    [ObservableProperty] private DateOnly? _fechaIngreso;

    public DateTime? FechaIngresoFecha
    {
        get => FechaIngreso?.ToDateTime(TimeOnly.MinValue);
        set => FechaIngreso = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public PersonalViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Cargando personal...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Filas.CollectionChanged += (_, _) => NotificarLista();
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnSearchTextChanged(string value) => NotificarLista();

    partial void OnMostrarInactivosChanged(bool value) => IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);

    private void NotificarLista()
    {
        OnPropertyChanged(nameof(FilasVisibles));
        OnPropertyChanged(nameof(MostrarVacio));
        PaginadorFilas.RefrescarFuente(FilasVisibles);
    }

    [RelayCommand]
    private void AplicarFiltro() => NotificarLista();

    partial void OnFechaIngresoChanged(DateOnly? value) => OnPropertyChanged(nameof(FechaIngresoFecha));

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        var revision = ++_revisionCarga;
        _cargaPersonal?.Cancel();
        using var carga = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        _cargaPersonal = carga;
        var token = carga.Token;
        var soloActivos = !MostrarInactivos;
        ErrorConsulta = null;
        try
        {
            await EjecutarOperacionAsync(async () =>
            {
                var sucs = await _mediador.Send(new ListarSucursales(), token);
                if (token.IsCancellationRequested || revision != _revisionCarga) return;
                var porSucursal = sucs.EsExitoso
                    ? sucs.Valor.ToDictionary(s => s.Id, s => s.Nombre)
                    : new Dictionary<Guid, string>();

                if (!sucs.EsExitoso)
                {
                    ErrorConsulta = "No se pudieron actualizar las sucursales del personal.";
                    _navigationStore.MostrarErrores(sucs.Errores);
                }
                if (sucs.EsExitoso)
                {
                    Sucursales.Clear();
                    foreach (var s in sucs.Valor)
                    {
                        Sucursales.Add(s);
                    }
                }

                var r = await _mediador.Send(new ListarPersonal(SoloActivos: soloActivos), token);
                if (token.IsCancellationRequested || revision != _revisionCarga) return;
                if (!r.EsExitoso)
                {
                    ErrorConsulta = "No se pudo actualizar el personal. Intente de nuevo.";
                    _navigationStore.MostrarErrores(r.Errores);
                    return;
                }

                Filas.Clear();
                foreach (var p in r.Valor)
                {
                    Filas.Add(new PersonalFila(
                        p.Id, p.NombreCompleto, p.Cedula, p.Celular,
                        porSucursal.TryGetValue(p.SucursalId, out var nombre) ? nombre : "-",
                        p.EsOficialCredito, p.Puesto, p.Activo));
                }

                NotificarLista();
            }, ex => { if (revision != _revisionCarga || token.IsCancellationRequested) return; ErrorConsulta = "No se pudo actualizar el personal. Intente de nuevo."; _navigationStore.MostrarErrorInesperado(ex); }, sigueVigente: () => revision == _revisionCarga && !token.IsCancellationRequested);
        }
        finally
        {
            if (ReferenceEquals(_cargaPersonal, carga)) _cargaPersonal = null;
        }
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        MostrarInactivos = false;
        SearchText = string.Empty;
    }

    [RelayCommand]
    private void AbrirNuevo()
    {
        if (!_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios) || Ocupado || TokenVida.IsCancellationRequested) return;
        Nombres = string.Empty;
        Apellidos = string.Empty;
        Cedula = string.Empty;
        Celular = string.Empty;
        SucursalId = Sucursales.FirstOrDefault()?.Id ?? Guid.Empty;
        EsOficialCredito = false;
        Email = null;
        Puesto = null;
        FechaIngreso = null;
        _dialogos.MostrarDialogoPersonal(
            this, "Nuevo integrante", "Alta de personal de la caja.",
            ConfirmarCommand, CancelarDialogoCommand, "Crear");
    }

    partial void OnNombresChanged(string value)
    {
        RevalidarSiTieneError(nameof(Nombres), ValidarNombresApellidos);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnApellidosChanged(string value)
    {
        RevalidarSiTieneError(nameof(Apellidos), ValidarNombresApellidos);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnCedulaChanged(string value)
    {
        RevalidarSiTieneError(nameof(Cedula), ValidarCedulaCelular);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnCelularChanged(string value)
    {
        RevalidarSiTieneError(nameof(Celular), ValidarCedulaCelular);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    partial void OnSucursalIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(SucursalId), ValidarSucursal);
        ConfirmarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeConfirmar() =>
        ObtenerError(nameof(Nombres)) is null
        && ObtenerError(nameof(Apellidos)) is null
        && ObtenerError(nameof(Cedula)) is null
        && ObtenerError(nameof(Celular)) is null
        && ObtenerError(nameof(SucursalId)) is null;

    private bool ValidarNombresApellidos()
    {
        bool valido = ValidarRequerido(Nombres, nameof(Nombres), "nombres");
        valido &= ValidarRequerido(Apellidos, nameof(Apellidos), "apellidos");
        return valido;
    }

    private bool ValidarCedulaCelular()
    {
        bool valido = ValidarRequerido(Cedula, nameof(Cedula), "cédula");
        valido &= ValidarRequerido(Celular, nameof(Celular), "celular");
        return valido;
    }

    private bool ValidarSucursal()
    {
        return ValidarSeleccion(SucursalId, nameof(SucursalId), TextosComunes.ElijaSucursal);
    }

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (!_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios) || Ocupado || TokenVida.IsCancellationRequested) return;
        bool valido = ValidarNombresApellidos();
        valido &= ValidarCedulaCelular();
        valido &= ValidarSucursal();
        if (!valido)
        {
            ConfirmarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearPersonal(
                Nombres.Trim(), Apellidos.Trim(), Cedula.Trim(), Celular.Trim(),
                SucursalId, EsOficialCredito, _sesion.UsuarioId,
                Email: string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                Puesto: string.IsNullOrWhiteSpace(Puesto) ? null : Puesto.Trim(),
                FechaIngreso: FechaIngreso), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Personal registrado correctamente.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Desactivar(Guid id)
    {
        if (!_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios) || Ocupado || TokenVida.IsCancellationRequested) return;
        var persona = Filas.FirstOrDefault(p => p.Id == id && p.Activo);
        if (persona is null) return;
        var operador = _sesion.Id;
        var usada = false;
        _navigationStore.ConfirmarDesactivar("Desactivar personal", $"{persona.NombreCompleto} quedará inactivo y no podrá asignarse a turnos.", new AsyncRelayCommand(async ct =>
        {
            if (usada || operador != _sesion.Id || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios) || Ocupado || TokenVida.IsCancellationRequested) return;
            usada = true;
            await EjecutarDesactivarAsync(id, ct);
        }));
    }

    private async Task EjecutarDesactivarAsync(Guid id, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarPersonal(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Personal desactivado.");
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void CancelarDialogo()
    {
        _navigationStore.CloseModal();
    }
}
