using System.Data;
using System.Text.Json;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Registro de idempotencia almacenado en <c>aud_comando_procesado</c> (U-01 CA-5).</summary>
public sealed record ComandoProcesado(
    Guid ComandoId,
    string Operacion,
    string EntidadTabla,
    string RegistroId,
    string ResultadoJson,
    Guid SesionUsuarioId,
    DateTimeOffset ProcesadoEnUtc)
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    /// <summary>Deserializa el resultado almacenado del comando original.</summary>
    public T Como<T>() => JsonSerializer.Deserialize<T>(ResultadoJson, OpcionesJson)
        ?? throw new InvalidOperationException("El resultado serializado del comando es nulo.");
}

/// <summary>Transacción activa <c>BEGIN IMMEDIATE</c> sobre la conexión física SQLite (ADR-035).</summary>
public interface ITransaccionUnidadDeTrabajo : IAsyncDisposable
{
    /// <summary>Conexión abierta entregada por <c>FabricaConexiones</c> (<c>Pooling=False</c>).</summary>
    IDbConnection Conexion { get; }

    /// <summary>Transacción inmediata activa.</summary>
    IDbTransaction Transaccion { get; }

    /// <summary>
    /// Registra el comando en <c>aud_comando_procesado</c> dentro de la misma unidad de trabajo y
    /// confirma con <c>COMMIT</c>.
    /// </summary>
    Task<Resultado<T>> Confirmar<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        string registroId,
        T resultado,
        CancellationToken ct = default);

    /// <summary>Confirma la transacción sin registrar idempotencia (uso exclusivo de registro secuencial interno).</summary>
    Task<Resultado> Confirmar(CancellationToken ct = default);

    /// <summary>Revierte la transacción activa y libera el bloqueo de escritura.</summary>
    Task Deshacer(CancellationToken ct = default);
}

/// <summary>
/// Puerto de transacciones <c>BEGIN IMMEDIATE</c>, idempotencia de comandos de escritura y registro
/// secuencial tras rechazos (U-01 CA-4, CA-5, ADR-035, ADR-039).
/// </summary>
public interface IUnidadDeTrabajo
{
    /// <summary>Busca si <paramref name="comandoId"/> ya fue confirmado previamente.</summary>
    Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default);

    /// <summary>
    /// Verifica idempotencia comprobando coincidencia de <paramref name="operacionEsperada"/>.
    /// Rechaza si se intenta reutilizar un <paramref name="comandoId"/> para otra operación.
    /// </summary>
    Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacionEsperada, CancellationToken ct = default);

    /// <summary>Abre una conexión nueva sin pool e inicia una transacción <c>BEGIN IMMEDIATE</c>.</summary>
    Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default);

    /// <summary>
    /// Aplica registro secuencial tras un rechazo que exige evidencia (alertas PLA o intentos
    /// fallidos): revierte y cierra la transacción rechazada antes de abrir la segunda transacción.
    /// </summary>
    Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
        ITransaccionUnidadDeTrabajo transaccionRechazada,
        Func<ITransaccionUnidadDeTrabajo, Task<Resultado<T>>> registroSecuencial,
        CancellationToken ct = default);
}
