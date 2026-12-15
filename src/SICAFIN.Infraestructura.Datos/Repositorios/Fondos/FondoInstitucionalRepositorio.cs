using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Fondos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Fondos;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Fondos;

/// <summary>Repositorio Dapper para fondos institucionales, políticas versionadas y libro auxiliar de movimientos.</summary>
public sealed class FondoInstitucionalRepositorio : IFondoInstitucionalRepositorio
{
    public async Task InsertarFondoYPolitica(
        ITransaccionUnidadDeTrabajo transaccion,
        FondoInstitucional fondo,
        PoliticaFondo politicaInicial,
        Guid? resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(fondo);
        ArgumentNullException.ThrowIfNull(politicaInicial);

        const string sqlFondo = """
            INSERT INTO fon_fondo_institucional (
                fondo_id, codigo, nombre, saldo_disponible, activo, resolucion_id
            ) VALUES (
                @fondoId, @codigo, @nombre, @saldoDisponible, @activo, @resolucionId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlFondo,
            new
            {
                fondoId = fondo.FondoId.ToString("D"),
                codigo = fondo.Codigo,
                nombre = fondo.Nombre,
                saldoDisponible = fondo.SaldoDisponible.Centavos,
                activo = fondo.Activo ? 1 : 0,
                resolucionId = resolucionId?.ToString("D"),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        const string sqlPolitica = """
            INSERT INTO fon_politica_fondo (
                politica_fondo_id, fondo_id, numero_version, modalidad,
                contribucion_periodica, periodicidad, devolutivo, activa, resolucion_id
            ) VALUES (
                @politicaId, @fondoId, @numeroVersion, @modalidad,
                @contribucion, @periodicidad, @devolutivo, @activa, @resolucionId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlPolitica,
            new
            {
                politicaId = politicaInicial.PoliticaFondoId.ToString("D"),
                fondoId = politicaInicial.FondoId.ToString("D"),
                numeroVersion = politicaInicial.NumeroVersion,
                modalidad = politicaInicial.ModalidadComoTexto(),
                contribucion = politicaInicial.ContribucionPeriodica?.Centavos,
                periodicidad = politicaInicial.Periodicidad,
                devolutivo = politicaInicial.Devolutivo ? 1 : 0,
                activa = politicaInicial.Activa ? 1 : 0,
                resolucionId = politicaInicial.ResolucionId?.ToString("D"),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<FondoInstitucional?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid fondoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT fondo_id AS FondoId, codigo AS Codigo, nombre AS Nombre,
                   saldo_disponible AS SaldoDisponible, activo AS Activo
            FROM fon_fondo_institucional
            WHERE fondo_id = @fondoId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaFondo>(
            new CommandDefinition(sql, new { fondoId = fondoId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null ? null : await MaterializarFondoAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    public async Task<FondoInstitucional?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT fondo_id AS FondoId, codigo AS Codigo, nombre AS Nombre,
                   saldo_disponible AS SaldoDisponible, activo AS Activo
            FROM fon_fondo_institucional
            WHERE codigo = @codigo
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaFondo>(
            new CommandDefinition(sql, new { codigo = codigo.Trim() }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        return fila is null ? null : await MaterializarFondoAsync(transaccion, fila, ct).ConfigureAwait(false);
    }

    public async Task<PoliticaFondo?> ObtenerPoliticaActiva(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid fondoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT politica_fondo_id AS PoliticaFondoId, fondo_id AS FondoId,
                   numero_version AS NumeroVersion, modalidad AS Modalidad,
                   contribucion_periodica AS ContribucionPeriodica, periodicidad AS Periodicidad,
                   devolutivo AS Devolutivo, activa AS Activa, resolucion_id AS ResolucionId
            FROM fon_politica_fondo
            WHERE fondo_id = @fondoId AND activa = 1
            ORDER BY numero_version DESC
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPolitica>(
            new CommandDefinition(sql, new { fondoId = fondoId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        if (fila is null)
        {
            return null;
        }

        var modalidad = fila.Modalidad switch
        {
            "CONTRIBUCION_SOCIO" => ModalidadFinanciamientoFondo.ContribucionSocio,
            "PROVISION_INSTITUCIONAL" => ModalidadFinanciamientoFondo.ProvisionInstitucional,
            "MIXTO" => ModalidadFinanciamientoFondo.Mixto,
            _ => throw new InvalidOperationException($"Modalidad de fondo no soportada: {fila.Modalidad}"),
        };

        var res = PoliticaFondo.Crear(
            Guid.Parse(fila.PoliticaFondoId),
            Guid.Parse(fila.FondoId),
            (int)fila.NumeroVersion,
            modalidad,
            fila.ContribucionPeriodica.HasValue ? Dinero.DeCentavos(fila.ContribucionPeriodica.Value) : null,
            fila.Periodicidad,
            fila.Devolutivo != 0,
            fila.Activa != 0,
            string.IsNullOrWhiteSpace(fila.ResolucionId) ? null : Guid.Parse(fila.ResolucionId));
        return res.EsExito ? res.Valor : throw new InvalidOperationException(res.Error.Mensaje);
    }

    public async Task<IReadOnlyList<FondoInstitucionalResumen>> ListarFondosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT f.fondo_id AS FondoId,
                   f.codigo AS Codigo,
                   f.nombre AS Nombre,
                   f.saldo_disponible AS SaldoDisponible,
                   f.activo AS Activo,
                   p.politica_fondo_id AS PoliticaFondoId,
                   p.numero_version AS NumeroVersion,
                   p.modalidad AS Modalidad,
                   p.contribucion_periodica AS ContribucionPeriodica,
                   p.periodicidad AS Periodicidad,
                   p.devolutivo AS Devolutivo
            FROM fon_fondo_institucional f
            JOIN fon_politica_fondo p ON p.fondo_id = f.fondo_id AND p.activa = 1
            WHERE f.activo = 1
            ORDER BY f.codigo ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaResumen>(
            new CommandDefinition(sql, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas.Select(static f => new FondoInstitucionalResumen(
            Guid.Parse(f.FondoId),
            f.Codigo,
            f.Nombre,
            f.SaldoDisponible,
            f.Activo != 0,
            Guid.Parse(f.PoliticaFondoId),
            (int)f.NumeroVersion,
            f.Modalidad,
            f.ContribucionPeriodica,
            f.Periodicidad,
            f.Devolutivo != 0)).ToArray();
    }

    public async Task RegistrarMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        FondoInstitucional fondo,
        MovimientoFondo movimiento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(fondo);
        ArgumentNullException.ThrowIfNull(movimiento);

        const string sqlMov = """
            INSERT INTO fon_movimiento_fondo (
                movimiento_fondo_id, fondo_id, transaccion_id, socio_id,
                tipo_movimiento, naturaleza, valor, saldo_resultante, evento_clave, fecha_valor
            ) VALUES (
                @movId, @fondoId, @txId, @socioId,
                @tipoMovimiento, @naturaleza, @valor, @saldoResultante, @eventoClave, @fechaValor
            );
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlMov,
            new
            {
                movId = movimiento.MovimientoFondoId.ToString("D"),
                fondoId = movimiento.FondoId.ToString("D"),
                txId = movimiento.TransaccionId.ToString("D"),
                socioId = movimiento.SocioId?.ToString("D"),
                tipoMovimiento = movimiento.TipoMovimiento,
                naturaleza = movimiento.Naturaleza,
                valor = movimiento.Valor.Centavos,
                saldoResultante = movimiento.SaldoResultante.Centavos,
                eventoClave = movimiento.EventoClave,
                fechaValor = movimiento.FechaValor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        const string sqlUpd = """
            UPDATE fon_fondo_institucional
            SET saldo_disponible = @saldoDisponible
            WHERE fondo_id = @fondoId;
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlUpd,
            new
            {
                fondoId = fondo.FondoId.ToString("D"),
                saldoDisponible = fondo.SaldoDisponible.Centavos,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private static async Task<FondoInstitucional> MaterializarFondoAsync(
        ITransaccionUnidadDeTrabajo transaccion,
        FilaFondo fila,
        CancellationToken ct)
    {
        const string sqlEventos = """
            SELECT evento_clave
            FROM fon_movimiento_fondo
            WHERE fondo_id = @fondoId AND evento_clave IS NOT NULL;
            """;

        var eventos = await transaccion.Conexion.QueryAsync<string>(
            new CommandDefinition(sqlEventos, new { fondoId = fila.FondoId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var res = FondoInstitucional.Crear(
            Guid.Parse(fila.FondoId),
            fila.Codigo,
            fila.Nombre,
            Dinero.DeCentavos(fila.SaldoDisponible),
            fila.Activo != 0,
            eventos);
        return res.EsExito ? res.Valor : throw new InvalidOperationException(res.Error.Mensaje);
    }

    private sealed class FilaFondo
    {
        public string FondoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public long SaldoDisponible { get; init; }
        public long Activo { get; init; }
    }

    private sealed class FilaPolitica
    {
        public string PoliticaFondoId { get; init; } = string.Empty;
        public string FondoId { get; init; } = string.Empty;
        public long NumeroVersion { get; init; }
        public string Modalidad { get; init; } = string.Empty;
        public long? ContribucionPeriodica { get; init; }
        public string? Periodicidad { get; init; }
        public long Devolutivo { get; init; }
        public long Activa { get; init; }
        public string? ResolucionId { get; init; }
    }

    private sealed class FilaResumen
    {
        public string FondoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public long SaldoDisponible { get; init; }
        public long Activo { get; init; }
        public string PoliticaFondoId { get; init; } = string.Empty;
        public long NumeroVersion { get; init; }
        public string Modalidad { get; init; } = string.Empty;
        public long? ContribucionPeriodica { get; init; }
        public string? Periodicidad { get; init; }
        public long Devolutivo { get; init; }
    }
}
