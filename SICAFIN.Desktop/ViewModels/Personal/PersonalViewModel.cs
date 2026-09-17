using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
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
public sealed partial class PersonalViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando personal...";

    [ObservableProperty]
    private bool _mostrarInactivos;

    public ObservableCollection<PersonalFila> Filas { get; } = [];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];

    public bool MostrarVacio => Filas.Count == 0;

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

    public PersonalViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = CargarAsync(CancellationToken.None);
        }
    }

    public PersonalViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnFechaIngresoChanged(DateOnly? value) => OnPropertyChanged(nameof(FechaIngresoFecha));

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var sucs = await _mediador.Send(new ListarSucursales(), ct);
            var porSucursal = sucs.EsExitoso
                ? sucs.Valor.ToDictionary(s => s.Id, s => s.Nombre)
                : new Dictionary<Guid, string>();

            Sucursales.Clear();
            if (sucs.EsExitoso)
            {
                foreach (var s in sucs.Valor)
                {
                    Sucursales.Add(s);
                }
            }

            var r = await _mediador.Send(new ListarPersonal(SoloActivos: !MostrarInactivos), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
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

            OnPropertyChanged(nameof(MostrarVacio));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void AbrirNuevo()
    {
        Nombres = string.Empty;
        Apellidos = string.Empty;
        Cedula = string.Empty;
        Celular = string.Empty;
        SucursalId = Sucursales.FirstOrDefault()?.Id ?? Guid.Empty;
        EsOficialCredito = false;
        Email = null;
        Puesto = null;
        FechaIngreso = null;
        _navigationStore?.ShowModal(new PersonalDialogViewModel(
            this, "Nuevo integrante", "Alta de personal de la caja.",
            ConfirmarCommand, CancelarDialogoCommand, "Crear"));
    }

    [RelayCommand]
    private async Task ConfirmarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Nombres) || string.IsNullOrWhiteSpace(Apellidos))
        {
            _navigationStore?.ShowError("Nombres y apellidos son obligatorios.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Cedula) || string.IsNullOrWhiteSpace(Celular))
        {
            _navigationStore?.ShowError("Cédula y celular son obligatorios.");
            return;
        }

        if (SucursalId == Guid.Empty)
        {
            _navigationStore?.ShowError("Debe seleccionar una sucursal.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new CrearPersonal(
                Nombres.Trim(), Apellidos.Trim(), Cedula.Trim(), Celular.Trim(),
                SucursalId, EsOficialCredito, _sesion?.UsuarioId ?? "admin",
                Email: string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                Puesto: string.IsNullOrWhiteSpace(Puesto) ? null : Puesto.Trim(),
                FechaIngreso: FechaIngreso), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Personal registrado correctamente.");
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Desactivar(Guid id)
    {
        _navigationStore?.ShowConfirmation(
            "Desactivar personal",
            "La persona quedará inactiva y no podrá asignarse a turnos.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarDesactivarAsync(id, ct)),
            isDanger: true);
    }

    private async Task EjecutarDesactivarAsync(Guid id, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new DesactivarPersonal(id, _sesion?.UsuarioId ?? "admin"), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Personal desactivado.");
            await CargarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void CancelarDialogo()
    {
        _navigationStore?.CloseModal();
    }
}
