using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>Repositorio Dapper de los turnos de caja (<c>tes_turno_caja</c>; <c>SCRUM-45</c>, <c>SCRUM-48</c>).</summary>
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

    private const string SqlObtenerPorId = """
        SELECT turno_id AS TurnoId,
               caja_id AS CajaId,
               cajero_id AS CajeroId,
               fecha AS Fecha,
               saldo_inicial AS SaldoInicial,
               saldo_sistema AS SaldoSistema,
               estado AS Estado
        FROM tes_turno_caja
        WHERE turno_id = @turnoId
        LIMIT 1;
        """;

    private const string SqlObtenerAbiertoPorCajero = """
        SELECT turno_id AS TurnoId,
               caja_id AS CajaId,
               cajero_id AS CajeroId,
               fecha AS Fecha,
               saldo_inicial AS SaldoInicial,
               saldo_sistema AS SaldoSistema,
               estado AS Estado
        FROM tes_turno_caja
        WHERE cajero_id = @cajeroId
          AND estado = 'ABIERTO'
        LIMIT 1;
        """;

    private const string SqlObtenerAbiertoPorCaja = """
        SELECT turno_id AS TurnoId,
               caja_id AS CajaId,
               cajero_id AS CajeroId,
               fecha AS Fecha,
               saldo_inicial AS SaldoInicial,
               saldo_sistema AS SaldoSistema,
               estado AS Estado
        FROM tes_turno_caja
        WHERE caja_id = @cajaId
          AND estado = 'ABIERTO'
        LIMIT 1;
        """;

    private const string SqlCerrar = """
        UPDATE tes_turno_caja
        SET estado = @estado
        WHERE turno_id = @turnoId;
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

    /// <inheritdoc />
    public async Task<TurnoCaja?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid turnoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTurnoCaja>(
            transaccion,
            SqlObtenerPorId,
            new { turnoId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<TurnoCaja?> ObtenerTurnoAbiertoPorCajero(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cajeroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTurnoCaja>(
            transaccion,
            SqlObtenerAbiertoPorCajero,
            new { cajeroId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<TurnoCaja?> ObtenerTurnoAbiertoPorCaja(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cajaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTurnoCaja>(
            transaccion,
            SqlObtenerAbiertoPorCaja,
            new { cajaId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public Task Cerrar(ITransaccionUnidadDeTrabajo transaccion, TurnoCaja turno, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(turno);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlCerrar,
            new
            {
                turnoId = turno.TurnoId,
                estado = turno.EstadoComoTexto(),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private static TurnoCaja? Mapear(FilaTurnoCaja? fila)
    {
        if (fila is null)
        {
            return null;
        }

        var estado = TurnoCaja.ParsearEstado(fila.Estado);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en tes_turno_caja: {fila.Estado}");
        }

        return TurnoCaja.Reconstruir(
            fila.TurnoId,
            fila.CajaId,
            fila.CajeroId,
            fila.Fecha,
            fila.SaldoInicial,
            fila.SaldoSistema,
            estado.Valor);
    }

    private sealed record FilaTurnoCaja(
        Guid TurnoId,
        Guid CajaId,
        Guid CajeroId,
        DateOnly Fecha,
        Dinero SaldoInicial,
        Dinero SaldoSistema,
        string Estado);
}
