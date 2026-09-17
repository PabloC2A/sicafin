using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Alta de socio por pasos (equivale a client-stepper de Mifos):
/// Datos personales → Contacto y sucursal → Confirmación.
/// </summary>
public sealed partial class SocioRegistroViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Registrando socio...";

    [ObservableProperty]
    private string _tipoDocumento = "Cedula";

    [ObservableProperty]
    private string _numeroDocumento = string.Empty;

    [ObservableProperty]
    private string _nombres = string.Empty;

    [ObservableProperty]
    private string _apellidos = string.Empty;

    [ObservableProperty]
    private DateOnly? _fechaNacimiento;

    public DateTime? FechaNacimientoFecha
    {
        get => FechaNacimiento?.ToDateTime(TimeOnly.MinValue);
        set => FechaNacimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    [ObservableProperty]
    private string? _genero;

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

    [ObservableProperty]
    private Guid _sucursalId;

    public ObservableCollection<SucursalDto> Sucursales { get; } = [];
    public string[] TiposDocumento { get; } = ["Cedula", "RUC", "Pasaporte"];
    public string[] GenerosDisponibles { get; } = ["Masculino", "Femenino", "Otro"];

    public SocioRegistroViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = CargarSucursalesAsync(CancellationToken.None);
        }
    }

    public SocioRegistroViewModel() : this(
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

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NumeroDocumento)
            || string.IsNullOrWhiteSpace(Nombres)
            || string.IsNullOrWhiteSpace(Apellidos))
        {
            _navigationStore?.ShowError("Documento de identificación, nombres y apellidos son obligatorios.");
            return;
        }

        if (SucursalId == Guid.Empty)
        {
            _navigationStore?.ShowError("Debe seleccionar una agencia o sucursal.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarCliente(
                NumeroDocumento.Trim(), TipoDocumento, Nombres.Trim(), Apellidos.Trim(),
                SucursalId, usuarioId,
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

            _navigationStore?.ShowSuccess("Socio registrado exitosamente con estado Pendiente.");
            _navigationStore?.SolicitarNavegacion("FichaSocio", r.Valor);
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
        _navigationStore?.SolicitarNavegacion("Socios");
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        if (Sucursales.Count > 0)
        {
            return;
        }

        try
        {
            var sucs = await _mediador.Send(new ListarSucursales(), ct);
            if (sucs.EsExitoso)
            {
                Sucursales.Clear();
                foreach (var s in sucs.Valor)
                {
                    Sucursales.Add(s);
                }

                if (SucursalId == Guid.Empty)
                {
                    var matriz = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                        ?? Sucursales.FirstOrDefault(x => x.Codigo == "01")?.Id
                        ?? Sucursales.FirstOrDefault()?.Id;
                    if (matriz.HasValue)
                    {
                        SucursalId = matriz.Value;
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
        }
    }
}
