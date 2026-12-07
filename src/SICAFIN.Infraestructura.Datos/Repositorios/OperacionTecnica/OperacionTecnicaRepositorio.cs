using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.OperacionTecnica;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OperacionTecnica;

/// <summary>
/// Repositorio SQLite/Dapper del módulo D16 Operación técnica (<c>SCRUM-140 / CU-D16.2</c>).
/// </summary>
public sealed class OperacionTecnicaRepositorio : IOperacionTecnicaRepositorio
{
    /// <summary>Inicializa el repositorio asegurando los manejadores Dapper de SQLite.</summary>
    public OperacionTecnicaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<long> ContarTurnosCajaAbiertos(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = "SELECT COUNT(*) FROM tes_turno_caja WHERE estado = 'ABIERTO';";
        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<long> ContarOtrasSesionesActivas(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionActualId,
        Guid sesionTecnicaSistemaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT COUNT(*)
            FROM aud_sesion_usuario
            WHERE fin IS NULL
              AND resultado = 'EXITO'
              AND sesion_usuario_id <> @sesionActualId
              AND sesion_usuario_id <> @sesionTecnicaSistemaId;
            """;

        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(
                sql,
                new { sesionActualId, sesionTecnicaSistemaId },
                tx.Transaccion,
                cancellationToken: ct))
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<long> ContarRupturasCadenaBitacora(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = "SELECT COUNT(*) FROM v_aud_cadena_rota;";
        return await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, transaction: tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
    }
}
