using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.D2;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D2;

namespace SICAFIN.Servicio.Modulos.D2;

/// <summary>Adaptador D2: valida identificadores y delega en la aplicación, sin lógica financiera.</summary>
public sealed class SupervisionDeCajaGrpc(ServicioAprobarOperacionConDobleFirma servicio)
    : ServicioSupervisionDeCaja.ServicioSupervisionDeCajaBase
{
    /// <inheritdoc />
    public override async Task<ConsultarSolicitudAprobacionRespuesta> ConsultarSolicitud(
        ConsultarSolicitudAprobacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (!Identificador(request.SolicitudId, out var id))
        {
            return new() { Error = ErrorEntrada() };
        }

        var respuesta = await servicio.ConsultarParaServicio(id, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.Datos is not { } s)
        {
            return new() { Error = MapearError(respuesta) };
        }

        return new()
        {
            Solicitud = new SolicitudAprobacionContrato
            {
                SolicitudId = s.SolicitudId.ToString("D"),
                Operacion = s.Operacion,
                SolicitanteId = s.SolicitanteId.ToString("D"),
                Solicitante = s.Solicitante,
                AprobadorId = s.AprobadorId?.ToString("D") ?? string.Empty,
                Estado = s.Estado,
                MontoCentavos = s.MontoCentavos,
                FechaSolicitudUtc = Fecha(s.FechaSolicitud),
                FechaResolucionUtc = s.FechaResolucion is { } fecha ? Fecha(fecha) : string.Empty,
                MotivoRechazo = s.MotivoRechazo ?? string.Empty,
            },
        };
    }

    /// <inheritdoc />
    public override async Task<ResolverSolicitudAprobacionRespuesta> ResolverSolicitud(
        ResolverSolicitudAprobacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (!Identificador(request.SolicitudId, out var id) || !Identificador(request.ComandoId?.Valor, out var comandoId))
        {
            return new() { Error = ErrorEntrada() };
        }

        if (!request.HasAprobar)
        {
            return new() { Error = new Error { Codigo = "E-AUD-DECISION", Mensaje = "Indique si aprueba o rechaza la solicitud.", Tipo = TipoError.Funcional } };
        }

        var respuesta = await servicio.ResolverParaServicio(
            new ResolverSolicitudComando(comandoId, id, request.Aprobar, request.MotivoRechazo), context.CancellationToken).ConfigureAwait(false);
        if (respuesta.Datos is not { } s)
        {
            return new() { Error = MapearError(respuesta) };
        }

        return new()
        {
            SolicitudId = s.SolicitudId.ToString("D"),
            Estado = s.Estado,
            ResueltaPor = s.ResueltaPor.ToString("D"),
            FechaResolucionUtc = Fecha(s.FechaResolucionUtc),
            MotivoRechazo = s.MotivoRechazo ?? string.Empty,
        };
    }

    private static bool Identificador(string? valor, out Guid id) =>
        Guid.TryParseExact(valor, "D", out id) && id != Guid.Empty && valor == id.ToString("D");

    private static string Fecha(DateTimeOffset fecha) => fecha.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    private static Error ErrorEntrada() => new()
    {
        Codigo = "E-COM-COMANDO-ID",
        Mensaje = "Indique identificadores UUID válidos en minúsculas.",
        Tipo = TipoError.Funcional,
    };

    private static Error MapearError<T>(RespuestaSolicitud<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-AUD-SOLICITUD",
        Mensaje = respuesta.MensajeError ?? "No se puede procesar la solicitud.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };
}
