using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Edición de datos del socio (equivale a edit-client de Mifos).
/// </summary>
public sealed partial class SocioEditarViewModel : ViewModelBase
{
    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct) =>
        SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, () => true, TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private Guid? _socioId;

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

    [ObservableProperty]
    private bool _fechaNacimientoInvalida;

    partial void OnFechaNacimientoInvalidaChanged(bool value) => GuardarCommand.NotifyCanExecuteChanged();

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

    public SocioEditarViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Guardando cambios...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnFechaNacimientoChanged(DateOnly? value)
    {
        OnPropertyChanged(nameof(FechaNacimientoFecha));
    }

    partial void OnNombresChanged(string value)
    {
        RevalidarSiTieneError(nameof(Nombres), ValidarNombres);
        GuardarCommand.NotifyCanExecuteChanged();
    }

    partial void OnApellidosChanged(string value)
    {
        RevalidarSiTieneError(nameof(Apellidos), ValidarApellidos);
        GuardarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeGuardar() => !HasErrors && !FechaNacimientoInvalida;

    private bool ValidarFormulario()
    {
        LimpiarErrores();

        var nombresValidos = ValidarNombres();
        var apellidosValidos = ValidarApellidos();

        return nombresValidos && apellidosValidos && !FechaNacimientoInvalida;
    }

    private bool ValidarNombres() =>
        ValidarRequerido(Nombres, nameof(Nombres), "nombres");

    private bool ValidarApellidos() =>
        ValidarRequerido(Apellidos, nameof(Apellidos), "apellidos");

    public void Cargar(Guid socioId)
    {
        Desactivar();
        Activar();
        SocioId = null;
        LimpiarErrores();
        IniciarCarga(ct => CargarParaEdicionAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync(CancellationToken ct)
    {
        if (SocioId is null || SocioId == Guid.Empty)
        {
            _navigationStore.MostrarError("Elija un socio primero.");
            return;
        }

        if (!ValidarFormulario())
        {
            GuardarCommand.NotifyCanExecuteChanged();
            return;
        }

        var id = SocioId.Value;
        var numero = NumeroSocio;
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await EnviarAsync(new ActualizarCliente(
                ClienteId: id,
                UsuarioId: usuarioId,
                Nombres: Nombres.Trim(),
                Apellidos: Apellidos.Trim(),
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

            _navigationStore.MostrarExito($"Socio {numero} actualizado correctamente.");
            _navigationStore.IrAFichaSocio(id);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cancelar()
    {
        if (SocioId.HasValue)
        {
            _navigationStore.IrAFichaSocio(SocioId.Value);
        }
        else
        {
            _navigationStore.IrASocios();
        }
    }

    private async Task CargarParaEdicionAsync(Guid socioId, CancellationToken ct)
    {
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ConsultarCliente(socioId), ct);
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudieron cargar los datos para editar. Vuelva a la ficha e intente de nuevo.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            var c = r.Valor;
            SocioId = c.Id;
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
        }, ex => { ErrorConsulta = "No se pudieron cargar los datos para editar. Intente de nuevo desde la ficha."; _navigationStore.MostrarErrorInesperado(ex); });
    }
}
