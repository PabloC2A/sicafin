using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registra la fuente y versión de una lista de control (SCRUM-89).</summary>
public sealed partial class PantallaListasControlViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private const string Operacion = "D11.MantenerElementoDeLavado";
    private const string Tabla = "pla_lista_control";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public string Titulo => "Listas de control";
    public string Modulo => "Prevención de lavado";
    public IReadOnlyList<string> Permisos { get; } = ["d11.mantener_listas_factores_y_senales_de_alerta"];
    internal override string RolRequerido => "OFICIAL_CUMPLIMIENTO";

    [ObservableProperty] public partial string? Fuente { get; set; }
    [ObservableProperty] public partial DateTimeOffset? Version { get; set; }

    [RelayCommand]
    private Task RegistrarAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        if (Fuente?.Trim() is not { Length: > 0 and <= 200 } fuente || Version is not { } fecha
            || fecha.Date == DateTime.MinValue)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese la fuente y la fecha de versión de la lista.");
            return Task.CompletedTask;
        }

        return EjecutarEscrituraPersonalizadaAsync(Operacion, PrepararEnvio(fuente, fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            (id, _, token) => RecuperarAsync(id, token), MostrarResultadoAsync, ct);
    }

    private Func<Guid, CancellationToken, Task<Respuesta>> PrepararEnvio(string fuente, string fecha)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();
        return async (id, ct) =>
        {
            using var llamada = cliente.MantenerElementoDeLavadoAsync(new MantenerElementoDeLavadoSolicitud
            {
                ComandoId = new ComandoId { Valor = id.ToString("D") },
                ListaControl = new DatosListaControl { Fuente = fuente, FechaVersion = fecha },
            }, deadline: Plazo(), cancellationToken: ct);
            var resultado = await llamada.ResponseAsync.ConfigureAwait(false);
            if (resultado.Error is { } error)
            {
                return new Respuesta(null, error);
            }

            if (resultado.Exito && Guid.TryParseExact(resultado.ElementoId, "D", out var lista) && lista.Version == 7)
            {
                return new Respuesta(lista, null);
            }

            throw new RpcException(new Status(StatusCode.Unknown, "El servicio no devolvió un comprobante válido de la lista."));
        };
    }

    private async Task<Respuesta?> RecuperarAsync(Guid id, CancellationToken ct)
    {
        using var llamada = Canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: Plazo(), cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado || estado.Error is not null || estado.Operacion != Operacion || estado.EntidadTabla != Tabla
            || !Guid.TryParseExact(estado.RegistroId, "D", out var lista) || lista.Version != 7)
        {
            return null;
        }

        try
        {
            var recibo = JsonSerializer.Deserialize<Comprobante>(estado.ResultadoJson, OpcionesJson);
            return recibo is { Huella.Length: 64 } && recibo.ElementoId == lista && recibo.Huella.All(Uri.IsHexDigit)
                ? new Respuesta(lista, null) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Task MostrarResultadoAsync(ResultadoComandoEscritura<Respuesta> resultado, CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return Task.CompletedTask;
        }

        if (resultado.Valor?.Registro is { } lista)
        {
            LimpiarFormulario();
            PublicarAviso(TipoNotificacion.Exito, $"Versión registrada. Identificador de la lista: {lista:D}.");
        }
        else
        {
            var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
            var mensaje = resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje;
            PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje)
                ? "No se pudo confirmar el registro de la lista." : mensaje, codigo);
            NotificarErrorSesion(codigo);
        }
        return Task.CompletedTask;
    }

    protected override void LimpiarFormulario()
    {
        Fuente = null;
        Version = null;
    }

    protected override void AlCambiarUsuario() => CancelarRegistro();
    protected override void AlLiberar() => CancelarRegistro();

    private void CancelarRegistro()
    {
        RegistrarCommand.Cancel();
        VerificarCommand.Cancel();
    }

    private DateTime Plazo() => Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));

    private sealed record Respuesta(Guid? Registro, Error? Error);
    private sealed record Comprobante(Guid ElementoId, string? Huella);
}
