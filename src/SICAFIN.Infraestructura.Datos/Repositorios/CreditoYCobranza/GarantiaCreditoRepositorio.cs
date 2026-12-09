using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CobranzaYGarantias;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Garantias;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CreditoYCobranza;

/// <summary>
/// Repositorio SQL directo con Dapper para garantías reales, coberturas de crédito y garantes
/// (<c>cre_garantia_real</c>, <c>cre_credito_garantia</c>, <c>cre_garante_credito</c>,
/// <c>aho_bloqueo_ahorro</c>; <c>SCRUM-71 / CU-D6.5</c>, <c>ADR-035</c>).
/// </summary>
public sealed class GarantiaCreditoRepositorio : IGarantiaCreditoRepositorio
{
    private const string SqlExistePersona = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM per_persona
            WHERE persona_id = @personaId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlExisteGaranteEnCredito = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cre_garante_credito
            WHERE credito_id = @creditoId
              AND socio_garante_id = @socioGaranteId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlObtenerGarantiaRealPorId = """
        SELECT garantia_id AS GarantiaId,
               tipo AS TipoTexto,
               numero_registro AS NumeroRegistro,
               persona_propietaria_id AS PersonaPropietariaId,
               descripcion AS Descripcion,
               valor_avaluo AS ValorAvaluoCentavos,
               valor_realizacion AS ValorRealizacionCentavos,
               fecha_avaluo AS FechaAvaluo,
               perito AS Perito
        FROM cre_garantia_real
        WHERE garantia_id = @garantiaId
        LIMIT 1;
        """;

    private const string SqlListarVinculosPorCredito = """
        SELECT credito_id AS CreditoId,
               garantia_id AS GarantiaId,
               valor_cubierto AS ValorCubiertoCentavos,
               desde AS Desde,
               hasta AS HastaTexto
        FROM cre_credito_garantia
        WHERE credito_id = @creditoId
        ORDER BY desde ASC, garantia_id ASC;
        """;

    private const string SqlListarVinculosVigentesPorGarantia = """
        SELECT credito_id AS CreditoId,
               garantia_id AS GarantiaId,
               valor_cubierto AS ValorCubiertoCentavos,
               desde AS Desde,
               hasta AS HastaTexto
        FROM cre_credito_garantia
        WHERE garantia_id = @garantiaId
          AND hasta IS NULL
        ORDER BY desde ASC, credito_id ASC;
        """;

    private const string SqlListarBloqueosGaranteVigentesPorCredito = """
        SELECT b.bloqueo_id AS BloqueoId,
               b.cuenta_ahorro_id AS CuentaAhorroIdTexto,
               b.tipo AS TipoTexto,
               b.credito_id AS CreditoIdTexto,
               b.valor AS ValorCentavos,
               b.desde AS Desde,
               b.hasta AS HastaTexto,
               b.estado AS EstadoTexto,
               b.orden_numero AS OrdenNumero,
               b.orden_autoridad AS OrdenAutoridad,
               b.orden_recibida_en AS OrdenRecibidaEnTexto,
               b.ratificacion_numero AS RatificacionNumero,
               b.levantamiento_numero AS LevantamientoNumero
        FROM aho_bloqueo_ahorro b
        WHERE b.credito_id = @creditoId
          AND b.tipo = 'GARANTE'
          AND b.estado = 'VIGENTE'
          AND b.hasta IS NULL
        ORDER BY b.desde ASC, b.rowid ASC;
        """;

    private const string SqlInsertarGarantiaReal = """
        INSERT INTO cre_garantia_real (
            garantia_id, tipo, numero_registro, persona_propietaria_id, descripcion,
            valor_avaluo, valor_realizacion, fecha_avaluo, perito
        ) VALUES (
            @garantiaId, @tipo, @numeroRegistro, @personaPropietariaId, @descripcion,
            @valorAvaluo, @valorRealizacion, @fechaAvaluo, @perito
        );
        """;

    private const string SqlActualizarAvaluoGarantiaReal = """
        UPDATE cre_garantia_real
        SET valor_avaluo = @valorAvaluo,
            valor_realizacion = @valorRealizacion,
            fecha_avaluo = @fechaAvaluo,
            perito = @perito
        WHERE garantia_id = @garantiaId;
        """;

    private const string SqlInsertarVinculoCreditoGarantia = """
        INSERT INTO cre_credito_garantia (
            credito_id, garantia_id, valor_cubierto, desde, hasta
        ) VALUES (
            @creditoId, @garantiaId, @valorCubierto, @desde, @hasta
        );
        """;

    private const string SqlActualizarVinculoCreditoGarantia = """
        UPDATE cre_credito_garantia
        SET hasta = @hasta
        WHERE credito_id = @creditoId
          AND garantia_id = @garantiaId;
        """;

    private const string SqlInsertarGaranteCredito = """
        INSERT INTO cre_garante_credito (
            garante_id, credito_id, socio_garante_id, pct_bloqueo
        ) VALUES (
            @garanteId, @creditoId, @socioGaranteId, @pctBloqueo
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public GarantiaCreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExistePersona,
            new { personaId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteGaranteEnCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        Guid socioGaranteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteGaranteEnCredito,
            new { creditoId, socioGaranteId },
            ct).ConfigureAwait(false) == 1L;
    }

    /// <inheritdoc />
    public async Task<GarantiaReal?> ObtenerGarantiaRealPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid garantiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaGarantiaReal>(
            transaccion,
            SqlObtenerGarantiaRealPorId,
            new { garantiaId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipoRes = GarantiaReal.ParsearTipo(fila.TipoTexto);
        if (tipoRes.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de garantía real inválido en base: '{fila.TipoTexto}'.");
        }

        return GarantiaReal.Reconstruir(
            fila.GarantiaId,
            tipoRes.Valor,
            fila.NumeroRegistro,
            fila.PersonaPropietariaId,
            fila.Descripcion,
            Dinero.DeCentavos(fila.ValorAvaluoCentavos),
            Dinero.DeCentavos(fila.ValorRealizacionCentavos),
            fila.FechaAvaluo,
            fila.Perito);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VinculoGarantiaCredito>> ListarVinculosPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaVinculo>(
            transaccion,
            SqlListarVinculosPorCredito,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearVinculo).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VinculoGarantiaCredito>> ListarVinculosVigentesPorGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid garantiaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaVinculo>(
            transaccion,
            SqlListarVinculosVigentesPorGarantia,
            new { garantiaId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearVinculo).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosGaranteVigentesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaBloqueo>(
            transaccion,
            SqlListarBloqueosGaranteVigentesPorCredito,
            new { creditoId },
            ct).ConfigureAwait(false);

        return filas.Select(MapearBloqueo).ToArray();
    }

    /// <inheritdoc />
    public Task InsertarGarantiaReal(
        ITransaccionUnidadDeTrabajo transaccion,
        GarantiaReal garantia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(garantia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarGarantiaReal,
            new
            {
                garantiaId = garantia.GarantiaId,
                tipo = garantia.TipoComoTexto(),
                numeroRegistro = garantia.NumeroRegistro,
                personaPropietariaId = garantia.PersonaPropietariaId,
                descripcion = garantia.Descripcion,
                valorAvaluo = garantia.ValorAvaluo,
                valorRealizacion = garantia.ValorRealizacion,
                fechaAvaluo = garantia.FechaAvaluo,
                perito = garantia.Perito,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarAvaluoGarantiaReal(
        ITransaccionUnidadDeTrabajo transaccion,
        GarantiaReal garantia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(garantia);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarAvaluoGarantiaReal,
            new
            {
                garantiaId = garantia.GarantiaId,
                valorAvaluo = garantia.ValorAvaluo,
                valorRealizacion = garantia.ValorRealizacion,
                fechaAvaluo = garantia.FechaAvaluo,
                perito = garantia.Perito,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarVinculoCreditoGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoGarantiaCredito vinculo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(vinculo);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarVinculoCreditoGarantia,
            new
            {
                creditoId = vinculo.CreditoId,
                garantiaId = vinculo.GarantiaId,
                valorCubierto = vinculo.ValorCubierto,
                desde = vinculo.Desde,
                hasta = vinculo.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarVinculoCreditoGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoGarantiaCredito vinculo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(vinculo);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlActualizarVinculoCreditoGarantia,
            new
            {
                creditoId = vinculo.CreditoId,
                garantiaId = vinculo.GarantiaId,
                hasta = vinculo.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarGaranteCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        GaranteCredito garante,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(garante);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarGaranteCredito,
            new
            {
                garanteId = garante.GaranteId,
                creditoId = garante.CreditoId,
                socioGaranteId = garante.SocioGaranteId,
                pctBloqueo = garante.PctBloqueo,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    private static VinculoGarantiaCredito MapearVinculo(FilaVinculo fila) =>
        VinculoGarantiaCredito.Reconstruir(
            fila.CreditoId,
            fila.GarantiaId,
            Dinero.DeCentavos(fila.ValorCubiertoCentavos),
            fila.Desde,
            ParsearFechaOpcional(fila.HastaTexto));

    private static BloqueoAhorro MapearBloqueo(FilaBloqueo fila)
    {
        var tipoRes = BloqueoAhorro.ParsearTipo(fila.TipoTexto);
        if (tipoRes.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de bloqueo inválido en base: '{fila.TipoTexto}'.");
        }

        var estadoRes = BloqueoAhorro.ParsearEstado(fila.EstadoTexto);
        if (estadoRes.EsFallo)
        {
            throw new InvalidOperationException($"Estado de bloqueo inválido en base: '{fila.EstadoTexto}'.");
        }

        return BloqueoAhorro.Reconstruir(
            fila.BloqueoId,
            ParsearGuidOpcional(fila.CuentaAhorroIdTexto),
            tipoRes.Valor,
            ParsearGuidOpcional(fila.CreditoIdTexto),
            Dinero.DeCentavos(fila.ValorCentavos),
            fila.Desde,
            ParsearFechaOpcional(fila.HastaTexto),
            estadoRes.Valor,
            fila.OrdenNumero,
            fila.OrdenAutoridad,
            ParsearFechaHoraOpcional(fila.OrdenRecibidaEnTexto),
            fila.RatificacionNumero,
            fila.LevantamientoNumero);
    }

    private static Guid? ParsearGuidOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Guid.ParseExact(texto, "D");

    private static DateOnly? ParsearFechaOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset? ParsearFechaHoraOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateTimeOffset.Parse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private sealed class FilaGarantiaReal
    {
        public Guid GarantiaId { get; init; }
        public string TipoTexto { get; init; } = string.Empty;
        public string NumeroRegistro { get; init; } = string.Empty;
        public Guid PersonaPropietariaId { get; init; }
        public string Descripcion { get; init; } = string.Empty;
        public long ValorAvaluoCentavos { get; init; }
        public long ValorRealizacionCentavos { get; init; }
        public DateOnly FechaAvaluo { get; init; }
        public string? Perito { get; init; }
    }

    private sealed class FilaVinculo
    {
        public Guid CreditoId { get; init; }
        public Guid GarantiaId { get; init; }
        public long ValorCubiertoCentavos { get; init; }
        public DateOnly Desde { get; init; }
        public string? HastaTexto { get; init; }
    }

    private sealed class FilaBloqueo
    {
        public Guid BloqueoId { get; init; }
        public string? CuentaAhorroIdTexto { get; init; }
        public string TipoTexto { get; init; } = string.Empty;
        public string? CreditoIdTexto { get; init; }
        public long ValorCentavos { get; init; }
        public DateOnly Desde { get; init; }
        public string? HastaTexto { get; init; }
        public string EstadoTexto { get; init; } = string.Empty;
        public string? OrdenNumero { get; init; }
        public string? OrdenAutoridad { get; init; }
        public string? OrdenRecibidaEnTexto { get; init; }
        public string? RatificacionNumero { get; init; }
        public string? LevantamientoNumero { get; init; }
    }
}
