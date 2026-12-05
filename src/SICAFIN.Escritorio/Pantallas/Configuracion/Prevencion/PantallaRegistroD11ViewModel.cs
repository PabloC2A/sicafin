using System.Text.Json;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura común de registros D11 con confirmación asociada a la tabla de cada pantalla.</summary>
public abstract class PantallaRegistroD11ViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal)
{
    private const string Operacion = "D11.MantenerElementoDeLavado";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public IReadOnlyList<string> Permisos { get; } = ["d11.mantener_listas_factores_y_senales_de_alerta"];
    internal override string RolRequerido => "OFICIAL_CUMPLIMIENTO";
    protected abstract string Tabla { get; }
    protected abstract string Entidad { get; }
    protected virtual string DetalleComprobanteInvalido => "El servicio no devolvió un comprobante válido.";
    protected abstract string MensajeConfirmado(Guid id);

    protected Task RegistrarElementoAsync(MantenerElementoDeLavadoSolicitud solicitud, CancellationToken ct) =>
        EjecutarEscrituraPersonalizadaAsync(Operacion, PrepararEnvio(solicitud.Clone()),
            (id, _, token) => RecuperarAsync(id, token), MostrarResultadoAsync, ct);

    private Func<Guid, CancellationToken, Task<Respuesta>> PrepararEnvio(MantenerElementoDeLavadoSolicitud datos)
    {
        var cliente = Canal.ClienteConSesionFijada<ServicioPrevencionDeLavado.ServicioPrevencionDeLavadoClient>();
        return async (id, ct) =>
        {
            var solicitud = datos.Clone();
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = cliente.MantenerElementoDeLavadoAsync(solicitud, deadline: Plazo(), cancellationToken: ct);
            var resultado = await llamada.ResponseAsync.ConfigureAwait(false);
            if (resultado.Error is { } error)
            {
                return new Respuesta(null, error);
            }

            if (resultado.Exito && Guid.TryParseExact(resultado.ElementoId, "D", out var lista) && lista.Version == 7)
            {
                return new Respuesta(lista, null);
            }

            throw new RpcException(new Status(StatusCode.Unknown, DetalleComprobanteInvalido));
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
            PublicarAviso(TipoNotificacion.Exito, MensajeConfirmado(lista));
        }
        else
        {
            var codigo = resultado.Valor?.Error?.Codigo ?? resultado.CodigoError;
            var mensaje = resultado.Valor?.Error?.Mensaje ?? resultado.Mensaje;
            PublicarAviso(TipoNotificacion.Error, string.IsNullOrWhiteSpace(mensaje)
                ? $"No se pudo confirmar {Entidad}." : mensaje, codigo);
            NotificarErrorSesion(codigo);
        }
        return Task.CompletedTask;
    }

    private DateTime Plazo() => Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15));

    private sealed record Respuesta(Guid? Registro, Error? Error);
    private sealed record Comprobante(Guid ElementoId, string? Huella);
}
