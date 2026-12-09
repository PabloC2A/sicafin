using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="VersionRequisitoCargo"/>
/// (<c>reg_requisito_cargo</c>; <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public sealed class RequisitoCargoRepositorio : IRequisitoCargoRepositorio
{
    private const string SqlExisteGrupo = """
        SELECT EXISTS (
            SELECT 1
            FROM reg_grupo_caja
            WHERE grupo_id = @grupoId
        );
        """;

    private const string SqlListarPorClave = """
        SELECT requisito_id AS RequisitoId,
               grupo_id AS GrupoId,
               cargo AS Cargo,
               requisito AS Requisito,
               articulo_id AS ArticuloId,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               registrado_en AS RegistradoEn
        FROM reg_requisito_cargo
        WHERE grupo_id = @grupoId
          AND cargo = @cargo
          AND requisito = @requisito
        ORDER BY vigente_desde ASC, registrado_en ASC;
        """;

    private const string SqlCerrarVigencia = """
        UPDATE reg_requisito_cargo
        SET vigente_hasta = @vigenteHasta
        WHERE requisito_id = @requisitoId;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_requisito_cargo (
            requisito_id, grupo_id, cargo, requisito, articulo_id, vigente_desde, vigente_hasta, registrado_en
        ) VALUES (
            @requisitoId, @grupoId, @cargo, @requisito, @articuloId, @vigenteDesde, @vigenteHasta, @registradoEn
        );
        """;

    private const string SqlListarRequisitos = """
        SELECT requisito_id AS RequisitoId,
               grupo_id AS GrupoId,
               cargo AS Cargo,
               requisito AS Requisito,
               articulo_id AS ArticuloId,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               registrado_en AS RegistradoEn
        FROM reg_requisito_cargo
        WHERE (@grupoId IS NULL OR grupo_id = @grupoId)
        ORDER BY grupo_id ASC, cargo ASC, requisito ASC, vigente_desde DESC;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public RequisitoCargoRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteGrupo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid grupoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            SqlExisteGrupo,
            new { grupoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VersionRequisitoCargo>> ListarPorGrupoCargoYRequisito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaRequisito>(new CommandDefinition(
            SqlListarPorClave,
            new
            {
                grupoId,
                cargo = VersionRequisitoCargo.CargoATexto(cargo),
                requisito = VersionRequisitoCargo.RequisitoATexto(requisito),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    /// <inheritdoc />
    public Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlCerrarVigencia,
            new { requisitoId, vigenteHasta },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        VersionRequisitoCargo requisito,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(requisito);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                requisitoId = requisito.RequisitoId,
                grupoId = requisito.GrupoId,
                cargo = VersionRequisitoCargo.CargoATexto(requisito.Cargo),
                requisito = VersionRequisitoCargo.RequisitoATexto(requisito.Requisito),
                articuloId = requisito.ArticuloId,
                vigenteDesde = requisito.VigenteDesde,
                vigenteHasta = requisito.VigenteHasta,
                registradoEn = requisito.RegistradoEn,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VersionRequisitoCargo>> ListarRequisitos(
        Guid? grupoId = null,
        CancellationToken ct = default)
    {
        var filas = await _consultas.Consultar<FilaRequisito>(
            SqlListarRequisitos,
            new { grupoId },
            ct).ConfigureAwait(false);

        return [.. filas.Select(Materializar)];
    }

    private static VersionRequisitoCargo Materializar(FilaRequisito fila)
    {
        var cargo = VersionRequisitoCargo.ParsearCargo(fila.Cargo);
        var requisito = VersionRequisitoCargo.ParsearRequisito(fila.Requisito);
        if (cargo.EsFallo || requisito.EsFallo)
        {
            throw new InvalidOperationException(
                $"Registro de reg_requisito_cargo '{fila.RequisitoId:D}' contiene enumeraciones no válidas.");
        }

        return VersionRequisitoCargo.Rehidratar(
            fila.RequisitoId,
            fila.GrupoId,
            cargo.Valor,
            requisito.Valor,
            fila.ArticuloId,
            fila.VigenteDesde,
            fila.VigenteHasta,
            fila.RegistradoEn);
    }

    private sealed class FilaRequisito
    {
        public Guid RequisitoId { get; init; }
        public Guid GrupoId { get; init; }
        public string Cargo { get; init; } = string.Empty;
        public string Requisito { get; init; } = string.Empty;
        public Guid ArticuloId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public DateTimeOffset RegistradoEn { get; init; }
    }
}
