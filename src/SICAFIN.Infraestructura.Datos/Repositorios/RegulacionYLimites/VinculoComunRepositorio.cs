using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para el historial de vínculo común institucional
/// (<c>reg_vinculo_comun</c>; SCRUM-34, ADR-035).
/// </summary>
public sealed class VinculoComunRepositorio : IVinculoComunRepositorio
{
    private const string SqlColumnas = """
        vinculo_id AS VinculoId,
        institucion_id AS InstitucionId,
        tipo AS Tipo,
        entidad_referencia AS EntidadReferencia,
        documento_legal AS DocumentoLegal,
        vigente_desde AS VigenteDesde,
        vigente_hasta AS VigenteHasta
        """;

    private const string SqlObtenerVigente = $"""
        SELECT {SqlColumnas}
        FROM reg_vinculo_comun
        WHERE institucion_id = @institucionId
          AND vigente_hasta IS NULL
        ORDER BY rowid DESC
        LIMIT 1;
        """;

    private const string SqlListarPorInstitucion = $"""
        SELECT {SqlColumnas}
        FROM reg_vinculo_comun
        WHERE institucion_id = @institucionId
        ORDER BY vigente_desde ASC, rowid ASC;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_vinculo_comun (
            vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde, vigente_hasta
        ) VALUES (
            @vinculoId, @institucionId, @tipo, @entidadReferencia, @documentoLegal, @vigenteDesde, @vigenteHasta
        );
        """;

    private const string SqlActualizarVigencia = """
        UPDATE reg_vinculo_comun
        SET vigente_hasta = @vigenteHasta
        WHERE vinculo_id = @vinculoId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public VinculoComunRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<VinculoComun?> ObtenerVigentePorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaVinculoComun>(
            transaccion,
            SqlObtenerVigente,
            new { institucionId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VinculoComun>> ListarPorInstitucion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid institucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaVinculoComun>(
            transaccion,
            SqlListarPorInstitucion,
            new { institucionId },
            ct).ConfigureAwait(false);

        return filas.Select(Mapear).ToArray();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoComun vinculo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(vinculo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    vinculoId = vinculo.VinculoId,
                    institucionId = vinculo.InstitucionId,
                    tipo = vinculo.TipoComoTexto(),
                    entidadReferencia = vinculo.EntidadReferencia,
                    documentoLegal = vinculo.DocumentoLegal,
                    vigenteDesde = vinculo.VigenteDesde,
                    vigenteHasta = vinculo.VigenteHasta,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoComun vinculo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(vinculo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarVigencia,
                new
                {
                    vinculoId = vinculo.VinculoId,
                    vigenteHasta = vinculo.VigenteHasta,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static VinculoComun Mapear(FilaVinculoComun fila)
    {
        var tipo = VinculoComun.ParsearTipo(fila.Tipo);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo de vínculo común no reconocido en reg_vinculo_comun: {fila.Tipo}");
        }

        return VinculoComun.Reconstruir(
            fila.VinculoId,
            fila.InstitucionId,
            tipo.Valor,
            fila.EntidadReferencia,
            fila.DocumentoLegal,
            fila.VigenteDesde,
            fila.VigenteHasta);
    }

    private sealed record FilaVinculoComun(
        Guid VinculoId,
        Guid InstitucionId,
        string Tipo,
        string? EntidadReferencia,
        string DocumentoLegal,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);
}
