using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Socios;

/// <summary>Consulta de solo lectura: usa la clave única del número de socio para paginar.</summary>
public sealed class PadronSociosRepositorio : IPadronSociosRepositorio
{
    private const string SqlConsultar = """
        SELECT s.numero_socio AS NumeroSocio,
               COALESCE(NULLIF(TRIM(p.razon_social), ''),
                        TRIM(p.nombres || ' ' || COALESCE(p.apellidos, ''))) AS Nombre,
               s.estado AS Estado,
               s.fecha_ingreso AS FechaIngreso,
               COALESCE((
                   SELECT c.nombre
                   FROM per_persona_direccion d
                   INNER JOIN reg_parroquia q ON q.parroquia_id = d.parroquia_id
                   INNER JOIN reg_canton c ON c.canton_id = q.canton_id
                   WHERE d.persona_id = s.persona_id
                     AND d.tipo = 'DOMICILIO'
                     AND d.vigente_desde <= @fecha
                     AND (d.vigente_hasta IS NULL OR d.vigente_hasta >= @fecha)
                   ORDER BY d.vigente_desde DESC, d.direccion_id
                   LIMIT 1
               ), '') AS Canton,
               COALESCE((
                   SELECT pc.valor
                   FROM per_persona_contacto pc
                   WHERE pc.persona_id = s.persona_id AND pc.tipo = 'CELULAR'
                   ORDER BY pc.principal DESC, pc.contacto_id
                   LIMIT 1
               ), '') AS Celular
        FROM per_socio s
        INNER JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE s.numero_socio > @cursor
        ORDER BY s.numero_socio
        LIMIT @limite;
        """;

    /// <inheritdoc />
    public Task<IReadOnlyList<FilaPadronSocios>> Consultar(
        ITransaccionUnidadDeTrabajo transaccion,
        string cursor,
        int limite,
        DateOnly fecha,
        CancellationToken ct = default) =>
        ConsultaSql.ConsultarEnTransaccion<FilaPadronSocios>(
            transaccion, SqlConsultar, new { cursor, limite, fecha }, ct);
}
