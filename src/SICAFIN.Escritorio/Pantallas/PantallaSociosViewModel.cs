using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.D3;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Consulta personas registradas y sus contactos (SCRUM-39, CA-2).</summary>
public sealed partial class PantallaSociosViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private int _generacion;

    /// <inheritdoc />
    public string Titulo => "Personas y contactos";

    /// <inheritdoc />
    public string Modulo => "Socios";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d3.registrar_persona"];

    internal override string RolRequerido => "SECRETARIO";

    public IReadOnlyList<Opcion> TiposIdentificacion { get; } =
        [new("C", "Cédula"), new("R", "RUC"), new("P", "Pasaporte"), new("F", "Refugiado")];

    [ObservableProperty]
    public partial Opcion? TipoIdentificacion { get; set; }

    [ObservableProperty]
    public partial string Identificacion { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayPersona), nameof(NombrePersona))]
    public partial PersonaResumen? Persona { get; private set; }

    public bool HayPersona => Persona is not null;

    public string NombrePersona => Persona is { } p
        ? (string.IsNullOrWhiteSpace(p.RazonSocial) ? $"{p.Nombres} {p.Apellidos}".Trim() : p.RazonSocial)
        : string.Empty;

    partial void OnTipoIdentificacionChanged(Opcion? value) => LimpiarResultado();

    partial void OnIdentificacionChanged(string value) => LimpiarResultado();

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        LimpiarResultado();
        Mensaje = null;
        if (TipoIdentificacion is not { } tipo || string.IsNullOrWhiteSpace(Identificacion))
        {
            Mensaje = "Seleccione el tipo e ingrese el número de identificación.";
            return;
        }

        Ocupado = true;
        try
        {
            await ConsultarAsync(new Busca(tipo.Codigo, Identificacion.Trim()), _generacion, ct);
        }
        finally
        {
            Ocupado = false;
        }
    }

    protected override void AlCambiarUsuario() => _generacion++;

    protected override void AlLiberar() => _generacion++;

    protected override void LimpiarFormulario()
    {
        TipoIdentificacion = null;
        Identificacion = string.Empty;
        LimpiarResultado();
    }

    private void LimpiarResultado() => Persona = null;

    private async Task ConsultarAsync(Busca busqueda, int generacion, CancellationToken ct)
    {
        try
        {
            using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>().BuscarPersonaAsync(
                new BuscarPersonaSolicitud { Identificacion = busqueda.Numero, TipoIdentificacion = busqueda.Tipo },
                deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (generacion != _generacion)
            {
                return;
            }

            if (!respuesta.Exito)
            {
                Mensaje = respuesta.Error?.Mensaje ?? "No se pudo consultar a la persona.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
            }
            else if (!respuesta.Encontrada || respuesta.Persona is null)
            {
                Mensaje = "No encontramos una persona con esa identificación.";
            }
            else
            {
                Persona = respuesta.Persona;
            }
        }
        catch (RpcException error)
        {
            if (generacion == _generacion)
            {
                Mensaje = "No se pudo consultar a la persona. Compruebe la conexión e intente nuevamente.";
                NotificarErrorSesion(error.Trailers.GetValue("codigo-error"));
            }
        }
    }

    public sealed record Opcion(string Codigo, string Etiqueta);

    private sealed record Busca(string Tipo, string Numero);
}
