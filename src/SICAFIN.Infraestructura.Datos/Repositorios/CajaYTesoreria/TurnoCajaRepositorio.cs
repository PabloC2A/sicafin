using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>Repositorio Dapper de la apertura de turno de caja (SCRUM-45).</summary>
public sealed class TurnoCajaRepositorio : ITurnoCajaRepositorio
{
    private const string SqlConsultarOcupacion = """
        SELECT
            EXISTS (SELECT 1 FROM tes_turno_caja WHERE caja_id = @cajaId AND estado = 'ABIERTO'),
            EXISTS (SELECT 1 FROM tes_turno_caja WHERE cajero_id = @cajeroId AND estado = 'ABIERTO');
        """;

    private const string SqlInsertar = """
        INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema)
        VALUES (@turnoId, @cajaId, @cajeroId, @fecha, @saldoInicial, @saldoSistema);
        """;

    /// <summary>Inicializa los manejadores de los tipos SQLite del turno.</summary>
    public TurnoCajaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public Task<(bool CajaOcupada, bool CajeroOcupado)> ConsultarOcupacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cajaId,
        Guid cajeroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.QuerySingleAsync<(bool CajaOcupada, bool CajeroOcupado)>(new CommandDefinition(
            SqlConsultarOcupacion, new { cajaId, cajeroId }, transaccion.Transaccion, cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, TurnoCaja turno, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(turno);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                turnoId = turno.TurnoId,
                cajaId = turno.CajaId,
                cajeroId = turno.CajeroId,
                fecha = turno.Fecha,
                saldoInicial = turno.SaldoInicial,
                saldoSistema = turno.SaldoSistema,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }
}
