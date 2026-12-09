using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="CargoSocio"/>
/// (<c>per_cargo_socio</c>; <c>SCRUM-43 / CA-5</c>, <c>ES-20</c>, <c>DEC-101</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CargoSocioRepositorio : ICargoSocioRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT cargo_socio_id AS CargoSocioId,
               socio_id AS SocioId,
               concepto_id AS ConceptoId,
               sesion_id AS SesionId,
               fecha AS FechaTexto,
               valor AS Valor,
               pagado AS Pagado,
               estado AS EstadoTexto,
               resolucion_condonacion_id AS ResolucionCondonacionId
        FROM per_cargo_socio
        WHERE cargo_socio_id = @cargoSocioId
        LIMIT 1;
        """;

    private const string SqlMarcarCondonado = """
        UPDATE per_cargo_socio
        SET estado = 'CONDONADO',
            resolucion_condonacion_id = @resolucionCondonacionId
        WHERE cargo_socio_id = @cargoSocioId
          AND estado = 'PENDIENTE';
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public CargoSocioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<CargoSocio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCargoSocio>(
            transaccion,
            SqlObtenerPorId,
            new { cargoSocioId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = CargoSocio.ParsearEstado(fila.EstadoTexto);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException("El estado almacenado del cargo al socio no es válido.");
        }

        var fecha = DateOnly.ParseExact(fila.FechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var reconstruido = CargoSocio.Reconstruir(
            Guid.ParseExact(fila.CargoSocioId, "D"),
            string.IsNullOrWhiteSpace(fila.SocioId) ? null : Guid.ParseExact(fila.SocioId, "D"),
            Guid.ParseExact(fila.ConceptoId, "D"),
            string.IsNullOrWhiteSpace(fila.SesionId) ? null : Guid.ParseExact(fila.SesionId, "D"),
            fecha,
            fila.Valor,
            fila.Pagado,
            estado.Valor,
            string.IsNullOrWhiteSpace(fila.ResolucionCondonacionId) ? null : Guid.ParseExact(fila.ResolucionCondonacionId, "D"));

        if (reconstruido.EsFallo)
        {
            throw new InvalidOperationException(reconstruido.Error.Mensaje);
        }

        return reconstruido.Valor;
    }

    /// <inheritdoc />
    public async Task<bool> MarcarCondonado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cargoSocioId,
        Guid resolucionCondonacionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filasAfectadas = await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlMarcarCondonado,
                new { cargoSocioId, resolucionCondonacionId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return filasAfectadas == 1;
    }

    private sealed class FilaCargoSocio
    {
        public string CargoSocioId { get; init; } = string.Empty;
        public string? SocioId { get; init; }
        public string ConceptoId { get; init; } = string.Empty;
        public string? SesionId { get; init; }
        public string FechaTexto { get; init; } = string.Empty;
        public long Valor { get; init; }
        public long Pagado { get; init; }
        public string EstadoTexto { get; init; } = string.Empty;
        public string? ResolucionCondonacionId { get; init; }
    }
}
