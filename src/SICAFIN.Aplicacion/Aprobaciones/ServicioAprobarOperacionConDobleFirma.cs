using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.Aprobaciones;

/// <summary>Decisión del supervisor; el actor y la fecha proceden del servidor, no del cliente.</summary>
public sealed record ResolverSolicitudComando(Guid ComandoId, Guid SolicitudId, bool Aprobar, string? Motivo = null);

/// <summary>Proyección de la solicitud y de los datos financieros inmutables que se someten a decisión.</summary>
public sealed record SolicitudAprobacionDto(
    Guid SolicitudId, string Operacion, Guid SolicitanteId, string Solicitante,
    Guid? AprobadorId, string Estado, DateTimeOffset FechaSolicitud, DateTimeOffset? FechaResolucion,
    Guid? IntencionFinancieraId, long MontoCentavos, string? MotivoRechazo);

/// <summary>Contrato persistido estable del comprobante de resolución e idempotencia (JSON Web).</summary>
public sealed record ResolucionSolicitudDto(
    Guid SolicitudId, string Estado, Guid ResueltaPor, DateTimeOffset FechaResolucionUtc,
    string? MotivoRechazo, string HuellaIntencion);

/// <summary>Respuesta del adaptador, sin exponer tipos de dominio al transporte.</summary>
public sealed record RespuestaSolicitud<T>(T? Datos, string? CodigoError, string? MensajeError, bool EsErrorTecnico);

/// <summary>Consulta y resolución atómica de solicitudes; la operación propietaria consume la aprobación después.</summary>
public sealed class ServicioAprobarOperacionConDobleFirma(
    IUnidadDeTrabajo unidad, ISolicitudAprobacionRepositorio solicitudes,
    ISesionUsuarioRepositorio sesiones, ISesion sesion, ITraductorErrores traductor, TimeProvider reloj)
{
    /// <summary>Permiso funcional configurado en la matriz vigente.</summary>
    public const string Permiso = "d2.aprobar_operacion_con_doble_firma";

    /// <summary>Identidad estable de los comprobantes de resolución.</summary>
    public const string OperacionResolver = "RESOLVER_SOLICITUD_APROBACION";

    private const string Tabla = "aud_solicitud_aprobacion";

    /// <summary>Consulta autorizada; siempre libera la unidad de trabajo antes de la espera humana.</summary>
    public async Task<Resultado<SolicitudAprobacionDto>> ConsultarSolicitud(Guid solicitudId, CancellationToken ct = default)
    {
        if (ValidarSesion() is { } error)
        {
            return error;
        }

        if (solicitudId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-SOLICITUD-ID", "Indique una solicitud válida.");
        }

        try
        {
            await using var tx = await unidad.Iniciar(ct).ConfigureAwait(false);
            var solicitud = await solicitudes.Obtener(tx, solicitudId, ct).ConfigureAwait(false);
            var esSupervisor = await Autorizar(tx, ct).ConfigureAwait(false) is null;
            if (esSupervisor)
            {
                return solicitud is null ? NoEncontrada() : solicitud;
            }

            if (solicitud is not null && solicitud.SolicitanteId == sesion.UsuarioId!.Value)
            {
                return solicitud;
            }

            return Error.Funcional("E-SEG-PERMISO", "Solo el supervisor autorizado o el usuario solicitante pueden consultar esta solicitud.");
        }
        catch (DbException ex)
        {
            return traductor.Traducir(ex);
        }
    }

    /// <summary>Resuelve con aprobación; no contabiliza ni consume la solicitud.</summary>
    public Task<Resultado<ResolucionSolicitudDto>> Aprobar(Guid comandoId, Guid solicitudId, CancellationToken ct = default) =>
        Resolver(new ResolverSolicitudComando(comandoId, solicitudId, true), ct);

    /// <summary>Resuelve con rechazo y registra su motivo en el comprobante inmutable del comando.</summary>
    public Task<Resultado<ResolucionSolicitudDto>> Rechazar(Guid comandoId, Guid solicitudId, string motivo, CancellationToken ct = default) =>
        Resolver(new ResolverSolicitudComando(comandoId, solicitudId, false, motivo), ct);

    /// <summary>Ejecuta un comando idempotente con autorización vigente y bloqueo de escritura corto.</summary>
    public async Task<Resultado<ResolucionSolicitudDto>> Resolver(ResolverSolicitudComando comando, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (ValidarSesion() is { } error)
        {
            return error;
        }

        if (comando.ComandoId == Guid.Empty || comando.SolicitudId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "Indique identificadores válidos para el comando y la solicitud.");
        }

        var motivo = string.IsNullOrWhiteSpace(comando.Motivo) ? null : comando.Motivo.Trim();
        if (comando.Aprobar && !string.IsNullOrEmpty(motivo))
        {
            return Error.Funcional("E-AUD-MOTIVO", "El motivo de rechazo corresponde únicamente a una solicitud rechazada.");
        }

        var huella = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { comando.SolicitudId, comando.Aprobar, Motivo = motivo })));
        try
        {
            await using var tx = await unidad.Iniciar(ct).ConfigureAwait(false);
            if (await Autorizar(tx, ct).ConfigureAwait(false) is { } denegado)
            {
                return denegado;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionResolver, Tabla, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                return previo.Error;
            }

            if (previo.Valor is { } guardado)
            {
                var original = guardado.Como<ResolucionSolicitudDto>();
                return original.HuellaIntencion == huella ? original
                    : Error.Funcional("E-COM-IDEMPOTENCIA-CONFLICTO", "El comando ya se utiliza para otra decisión.");
            }

            var datos = await solicitudes.Obtener(tx, comando.SolicitudId, ct).ConfigureAwait(false);
            if (datos is null)
            {
                return NoEncontrada();
            }

            var solicitud = new SolicitudAprobacion(datos.SolicitudId, datos.SolicitanteId, datos.AprobadorId,
                datos.Estado, datos.FechaSolicitud, datos.FechaResolucion, datos.IntencionFinancieraId, datos.MotivoRechazo);
            var fecha = reloj.GetUtcNow();
            if (comando.Aprobar
                && string.Equals(solicitud.Estado?.Trim(), "PENDIENTE", StringComparison.OrdinalIgnoreCase)
                && fecha - solicitud.FechaSolicitud > TimeSpan.FromHours(24))
            {
                return Error.Funcional(
                    "E-AUD-EXPIRADA",
                    "La solicitud de doble firma expiró antes de ser aprobada; genere una nueva solicitud.");
            }

            var resolucion = comando.Aprobar
                ? solicitud.Aprobar(sesion.UsuarioId!.Value, fecha)
                : solicitud.Rechazar(sesion.UsuarioId!.Value, fecha, motivo);
            if (resolucion.EsFallo)
            {
                return resolucion.Error;
            }

            if (!await solicitudes.Resolver(tx, resolucion.Valor, ct).ConfigureAwait(false))
            {
                return Error.Funcional("E-AUD-011", "La solicitud ya no está pendiente.");
            }

            var resultado = new ResolucionSolicitudDto(datos.SolicitudId, resolucion.Valor.Estado,
                sesion.UsuarioId.Value, fecha, resolucion.Valor.MotivoRechazo, huella);
            return await tx.Confirmar(comando.ComandoId, OperacionResolver, Tabla,
                datos.SolicitudId.ToString("D"), resultado, ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductor.Traducir(ex);
        }
    }

    /// <summary>Consulta para el transporte sin dependencia de dominio.</summary>
    public async Task<RespuestaSolicitud<SolicitudAprobacionDto>> ConsultarParaServicio(Guid solicitudId, CancellationToken ct = default) =>
        Aplanar(await ConsultarSolicitud(solicitudId, ct).ConfigureAwait(false));

    /// <summary>Resolución para el transporte sin dependencia de dominio.</summary>
    public async Task<RespuestaSolicitud<ResolucionSolicitudDto>> ResolverParaServicio(ResolverSolicitudComando comando, CancellationToken ct = default) =>
        Aplanar(await Resolver(comando, ct).ConfigureAwait(false));

    private Error? ValidarSesion() =>
        !sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is null || sesion.SesionId is null
            ? Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa.") : null;

    private async Task<Error?> Autorizar(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        var permisos = await sesiones.ObtenerRolesYPermisos(tx, sesion.UsuarioId!.Value, ct).ConfigureAwait(false);
        var autorizacion = PoliticaAutorizacion
            .PermisoEfectivo(Permiso, "Se requiere el permiso vigente para aprobar operaciones con doble firma.")
            .Evaluar(permisos);
        return autorizacion.EsFallo ? Error.Funcional("E-SEG-PERMISO", autorizacion.Error.Mensaje) : null;
    }

    private static Error NoEncontrada() => Error.Funcional("E-AUD-SOLICITUD", "La solicitud no existe.");

    private static RespuestaSolicitud<T> Aplanar<T>(Resultado<T> resultado) => resultado.EsExito
        ? new(resultado.Valor, null, null, false)
        : new(default, resultado.Error.Codigo, resultado.Error.Mensaje, resultado.Error.Tipo == TipoError.Tecnico);
}
