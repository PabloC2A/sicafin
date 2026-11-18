using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Alta de socio por pasos (equivale a client-stepper de Mifos):
/// Datos personales → Contacto y sucursal → Confirmación.
/// </summary>
public sealed partial class SocioRegistroViewModel : ViewModelBase
{
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct) =>
        SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, () => true, TokenVida, ct);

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

    [ObservableProperty]
    private bool _fechaNacimientoInvalida;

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
        InvalidarVerificacionDocumento();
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
        OnPropertyChanged(nameof(EstadoPasoContacto));
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    public string ResumenIdentidad => $"{Resumir(Nombres)} {Resumir(Apellidos)} · {TipoDocumento}: {Resumir(NumeroDocumento)}";
    public string ResumenContacto => $"{SucursalResumen} · {CiudadResumen} · {CelularResumen}";
    public string EstadoPasoContacto
    {
        get
        {
            if (ObtenerError(nameof(SucursalId)) is not null || !string.IsNullOrWhiteSpace(ErrorProductosAhorro)) return "error";
            if (SucursalId == Guid.Empty) return string.Empty;
            if (PrepararCuentaAhorro && ProductoAhorro is not { Activo: true }) return string.Empty;
            return "valid";
        }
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
        if(e.PropertyName is nameof(Nombres) or nameof(Apellidos) or nameof(NumeroDocumento) or nameof(TipoDocumento)) OnPropertyChanged(nameof(EstadoPasoIdentidad));
        if (e.PropertyName is nameof(Nombres) or nameof(Apellidos) or nameof(TipoDocumento) or nameof(NumeroDocumento)) OnPropertyChanged(nameof(ResumenIdentidad));
        if (e.PropertyName is nameof(SucursalId) or nameof(Ciudad) or nameof(Celular)) OnPropertyChanged(nameof(ResumenContacto));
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

    partial void OnFechaNacimientoInvalidaChanged(bool value) => RegistrarCommand.NotifyCanExecuteChanged();

    private bool PuedeRegistrar() => !HasErrors && !VerificandoDocumento && !FechaNacimientoInvalida;

    /// <summary>
    /// Validador por paso para el StepperWizard (no se avanza con el paso inválido):
    /// paso 0 = identidad, paso 1 = sucursal, paso 2 = confirmación (la valida el Registrar).
    /// </summary>
    public Func<int, bool> ValidadorPaso => ValidarPaso;

    private bool ValidarPaso(int paso)
    {
        switch (paso)
        {
            case 0:
                var documentoValido = ValidarNumeroDocumento();
                var nombresValidos = ValidarNombres();
                var apellidosValidos = ValidarApellidos();
                return documentoValido && nombresValidos && apellidosValidos && !FechaNacimientoInvalida;
            case 1:
                var sucursalValida = ValidarSucursal();
                var ahorroValido = ValidarAhorro();
                return sucursalValida && ahorroValido;
            default:
                return true;
        }
    }

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        var documentoValido = ValidarNumeroDocumento();
        var nombresValidos = ValidarNombres();
        var apellidosValidos = ValidarApellidos();
        var sucursalValida = ValidarSucursal();
        var ahorroValido = ValidarAhorro();

        return documentoValido && !FechaNacimientoInvalida && nombresValidos && apellidosValidos && sucursalValida && ahorroValido;
    }

    private bool ValidarNumeroDocumento()
    {
        if (!ValidarRequerido(NumeroDocumento, nameof(NumeroDocumento), "número de documento")) return false;
        var numero = NumeroDocumento?.Trim() ?? string.Empty;
        var valido = TipoDocumento switch
        {
            "Cedula" => SICAFIN.Domain.Clientes.ValidadorCedula.EsValida(numero),
            "RUC" => SICAFIN.Domain.Clientes.ValidadorCedula.EsRucValido(numero),
            "Pasaporte" => numero.Length is >= 6 and <= 20,
            _ => false
        };
        AsignarError(nameof(NumeroDocumento), valido ? null : TipoDocumento switch
        {
            "Cedula" => "La cédula ecuatoriana no es válida.",
            "RUC" => "El RUC ecuatoriano no es válido.",
            _ => "El pasaporte debe tener entre 6 y 20 caracteres."
        });
        return valido;
    }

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

        if (!await VerificarDocumentoAsync()) return;

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var ahorroPreparado = PrepararCuentaAhorro ? ProductoAhorro?.Id : null;
            var r = await EnviarAsync(new RegistrarCliente(
                NumeroDocumento.Trim(), TipoDocumento, Nombres.Trim(), Apellidos.Trim(),
                SucursalId, usuarioId,
                Calle: TextoSocioUi.Opcional(Calle),
                Ciudad: TextoSocioUi.Opcional(Ciudad),
                Provincia: TextoSocioUi.Opcional(Provincia),
                FechaNacimiento: FechaNacimiento,
                Genero: Genero,
                Telefono: TextoSocioUi.Opcional(Telefono),
                Email: TextoSocioUi.Opcional(Email),
                Celular: TextoSocioUi.Opcional(Celular),
                Observaciones: TextoSocioUi.Opcional(Observaciones)), ct);

            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            if (ahorroPreparado.HasValue)
                _navigationStore.PrepararAhorroRegistro(usuarioId, r.Valor, ahorroPreparado.Value);

            _navigationStore.MostrarExito("Socio registrado exitosamente con estado Pendiente.");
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
            var sucs = await EnviarAsync(new ListarSucursales(), ct);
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
