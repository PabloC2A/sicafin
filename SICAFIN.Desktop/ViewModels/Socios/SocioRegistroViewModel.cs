using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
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
public sealed partial class SocioRegistroViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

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

    public SocioRegistroViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Registrando socio...";
        Sucursales.CollectionChanged += (_, _) => OnPropertyChanged(nameof(SucursalResumen));
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarSucursalesAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnFechaNacimientoChanged(DateOnly? value)
    {
        OnPropertyChanged(nameof(FechaNacimientoFecha));
    }

    partial void OnNumeroDocumentoChanged(string value)
    {
        RevalidarSiTieneError(nameof(NumeroDocumento), ValidarNumeroDocumento);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnNombresChanged(string value)
    {
        RevalidarSiTieneError(nameof(Nombres), ValidarNombres);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnApellidosChanged(string value)
    {
        RevalidarSiTieneError(nameof(Apellidos), ValidarApellidos);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnSucursalIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(SucursalId), ValidarSucursal);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private static string Resumir(string? valor) => string.IsNullOrWhiteSpace(valor) ? "No indicado" : valor.Trim();
    public string SucursalResumen => Sucursales.FirstOrDefault(s => s.Id == SucursalId)?.Nombre ?? "Sin seleccionar";
    public string FechaNacimientoResumen => FechaNacimiento?.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "No indicada";
    public string GeneroResumen => Resumir(Genero);
    public string CelularResumen => Resumir(Celular);
    public string TelefonoResumen => Resumir(Telefono);
    public string EmailResumen => Resumir(Email);
    public string CiudadResumen => Resumir(Ciudad);
    public string ProvinciaResumen => Resumir(Provincia);
    public string CalleResumen => Resumir(Calle);
    public string ObservacionesResumen => Resumir(Observaciones);

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        switch (e.PropertyName)
        {
            case nameof(SucursalId): OnPropertyChanged(nameof(SucursalResumen)); break;
            case nameof(FechaNacimiento): OnPropertyChanged(nameof(FechaNacimientoResumen)); break;
            case nameof(Genero): OnPropertyChanged(nameof(GeneroResumen)); break;
            case nameof(Celular): OnPropertyChanged(nameof(CelularResumen)); break;
            case nameof(Telefono): OnPropertyChanged(nameof(TelefonoResumen)); break;
            case nameof(Email): OnPropertyChanged(nameof(EmailResumen)); break;
            case nameof(Ciudad): OnPropertyChanged(nameof(CiudadResumen)); break;
            case nameof(Provincia): OnPropertyChanged(nameof(ProvinciaResumen)); break;
            case nameof(Calle): OnPropertyChanged(nameof(CalleResumen)); break;
            case nameof(Observaciones): OnPropertyChanged(nameof(ObservacionesResumen)); break;
        }
    }

    private bool PuedeRegistrar() => !HasErrors;

    /// <summary>
    /// Validador por paso para el StepperWizard (no se avanza con el paso inválido):
    /// paso 0 = identidad, paso 1 = sucursal, paso 2 = confirmación (la valida el Registrar).
    /// </summary>
    public Func<int, bool> ValidadorPaso => ValidarPaso;

    private bool ValidarPaso(int paso)
    {
        return paso switch
        {
            0 => ValidarNumeroDocumento() & ValidarNombres() & ValidarApellidos(),
            1 => ValidarSucursal(),
            _ => true,
        };
    }

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        bool valido = ValidarNumeroDocumento();
        valido &= ValidarNombres();
        valido &= ValidarApellidos();
        valido &= ValidarSucursal();

        return valido;
    }

    private bool ValidarNumeroDocumento() =>
        ValidarRequerido(NumeroDocumento, nameof(NumeroDocumento), "número de documento");

    private bool ValidarNombres() =>
        ValidarRequerido(Nombres, nameof(Nombres), "nombres");

    private bool ValidarApellidos() =>
        ValidarRequerido(Apellidos, nameof(Apellidos), "apellidos");

    private bool ValidarSucursal()
    {
        return ValidarSeleccion(SucursalId, nameof(SucursalId), TextosComunes.ElijaSucursal);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (!ValidarFormulario())
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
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
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("Socio registrado exitosamente con estado Pendiente.");
            _navigationStore.IrAFichaSocio(r.Valor);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        _navigationStore.IrASocios();
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        if (Sucursales.Count > 0)
        {
            return;
        }

        ErrorConsulta = null;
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
            else
            {
                ErrorConsulta = "No se pudieron cargar las sucursales. Vuelva a abrir el registro para intentar de nuevo.";
                _navigationStore.MostrarErrores(sucs.Errores);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ErrorConsulta = "No se pudieron cargar las sucursales. Vuelva a abrir el registro para intentar de nuevo.";
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar las sucursales");
        }
    }
}
