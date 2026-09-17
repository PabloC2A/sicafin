using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Edición de datos del socio (equivale a edit-client de Mifos).
/// </summary>
public sealed partial class SocioEditarViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Guardando cambios...";

    [ObservableProperty]
    private Guid? _clienteId;

    [ObservableProperty]
    private string _numeroSocio = string.Empty;

    [ObservableProperty]
    private string _documento = string.Empty;

    [ObservableProperty]
    private string _nombres = string.Empty;

    [ObservableProperty]
    private string _apellidos = string.Empty;

    [ObservableProperty]
    private string? _genero;

    [ObservableProperty]
    private DateOnly? _fechaNacimiento;

    public DateTime? FechaNacimientoFecha
    {
        get => FechaNacimiento?.ToDateTime(TimeOnly.MinValue);
        set => FechaNacimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    [ObservableProperty]
    private string? _celular;

    [ObservableProperty]
    private string? _telefono;

    [ObservableProperty]
    private string? _email;

    [ObservableProperty]
    private string? _ciudad;

    [ObservableProperty]
    private string? _provincia;

    [ObservableProperty]
    private string? _calle;

    [ObservableProperty]
    private string? _observaciones;

    public string[] GenerosDisponibles { get; } = ["Masculino", "Femenino", "Otro"];

    public SocioEditarViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public SocioEditarViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnFechaNacimientoChanged(DateOnly? value)
    {
        OnPropertyChanged(nameof(FechaNacimientoFecha));
    }

    public void CargarAsync(Guid clienteId, CancellationToken ct)
    {
        _ = CargarParaEdicionAsync(clienteId, ct);
    }

    [RelayCommand]
    private async Task GuardarAsync(CancellationToken ct)
    {
        if (ClienteId is null || ClienteId == Guid.Empty)
        {
            _navigationStore?.ShowError("No hay socio cargado para actualizar.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Nombres) || string.IsNullOrWhiteSpace(Apellidos))
        {
            _navigationStore?.ShowError("Nombres y apellidos son obligatorios.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new ActualizarCliente(
                ClienteId: ClienteId.Value,
                UsuarioId: usuarioId,
                Nombres: Nombres.Trim(),
                Apellidos: Apellidos.Trim(),
                Calle: string.IsNullOrWhiteSpace(Calle) ? null : Calle.Trim(),
                Ciudad: string.IsNullOrWhiteSpace(Ciudad) ? null : Ciudad.Trim(),
                Provincia: string.IsNullOrWhiteSpace(Provincia) ? null : Provincia.Trim(),
                FechaNacimiento: FechaNacimiento,
                Genero: Genero,
                Telefono: string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
                Email: string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                Celular: string.IsNullOrWhiteSpace(Celular) ? null : Celular.Trim(),
                Observaciones: string.IsNullOrWhiteSpace(Observaciones) ? null : Observaciones.Trim()), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Socio {NumeroSocio} actualizado correctamente.");
            _navigationStore?.SolicitarNavegacion("FichaSocio", ClienteId.Value);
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
    private void Cancelar()
    {
        if (ClienteId.HasValue)
        {
            _navigationStore?.SolicitarNavegacion("FichaSocio", ClienteId.Value);
        }
        else
        {
            _navigationStore?.SolicitarNavegacion("Socios");
        }
    }

    private async Task CargarParaEdicionAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ConsultarCliente(clienteId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            var c = r.Valor;
            ClienteId = c.Id;
            NumeroSocio = c.NumeroCliente;
            Documento = $"{c.TipoDocumento}: {c.NumeroDocumento}";
            Nombres = c.Nombres;
            Apellidos = c.Apellidos;
            Genero = c.Genero;
            FechaNacimiento = c.FechaNacimiento;
            Celular = c.Celular;
            Telefono = c.Telefono;
            Email = c.Email;
            Ciudad = c.Ciudad;
            Provincia = c.Provincia;
            Calle = c.Calle;
            Observaciones = c.Observaciones;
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
}
