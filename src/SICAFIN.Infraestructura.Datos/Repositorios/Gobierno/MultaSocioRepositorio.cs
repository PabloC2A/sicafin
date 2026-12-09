using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;

/// <summary>
/// Repositorio SQL directo con Dapper para multas estatutarias a socios en <c>per_cargo_socio</c>
/// (<c>SCRUM-108 / CU-D4.4</c>, <c>ES-20</c>, <c>ADR-035</c>).
/// </summary>
public sealed class MultaSocioRepositorio : IMultaSocioRepositorio
{
    private const string SqlFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlObtenerConceptoPorId = """
        SELECT concepto_id AS ConceptoId,
               codigo AS Codigo,
               tipo_valor AS TipoValorTexto,
               valor AS Valor,
               vigente_desde AS VigenteDesdeTexto,
               vigente_hasta AS VigenteHastaTexto,
               resolucion_id AS ResolucionIdTexto
        FROM per_concepto_cargo
        WHERE concepto_id = @conceptoId
        LIMIT 1;
        """;

    private const string SqlExisteCargoEnSesion = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM per_cargo_socio
            WHERE sesion_id = @sesionId
              AND socio_id = @socioId
              AND concepto_id = @conceptoId
              AND estado <> 'CONDONADO'
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertarCargo = """
        INSERT INTO per_cargo_socio (
            cargo_socio_id, socio_id, concepto_id, sesion_id, fecha,
            valor, pagado, estado, resolucion_condonacion_id
        ) VALUES (
            @cargoSocioId, @socioId, @conceptoId, @sesionId, @fecha,
            @valor, @pagado, @estado, @resolucionCondonacionId
        );
        """;

    private const string SqlListarCargosPorSesion = """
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
        WHERE sesion_id = @sesionId
        ORDER BY fecha ASC, cargo_socio_id ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public MultaSocioRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task<ConceptoCargo?> ObtenerConceptoCargoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid conceptoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaConcepto>(
            transaccion,
            SqlObtenerConceptoPorId,
            new { conceptoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipoValor = ConceptoCargo.ParsearTipoValor(fila.TipoValorTexto);
        if (tipoValor.EsFallo)
        {
            throw new InvalidOperationException("El tipo de valor almacenado del concepto de cargo no es válido.");
        }

        var vigenteDesde = DateOnly.ParseExact(fila.VigenteDesdeTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateOnly? vigenteHasta = string.IsNullOrWhiteSpace(fila.VigenteHastaTexto)
            ? null
            : DateOnly.ParseExact(fila.VigenteHastaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var resolucionId = string.IsNullOrWhiteSpace(fila.ResolucionIdTexto)
            ? Guid.Empty
            : Guid.ParseExact(fila.ResolucionIdTexto, "D");

        return ConceptoCargo.Reconstruir(
            Guid.ParseExact(fila.ConceptoId, "D"),
            fila.Codigo,
            tipoValor.Valor,
            fila.Valor,
            vigenteDesde,
            vigenteHasta,
            resolucionId);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCargoEnSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        Guid socioId,
        Guid conceptoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteCargoEnSesion,
            new { sesionId, socioId, conceptoId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public async Task InsertarCargos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CargoSocio> cargos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(cargos);

        foreach (var cargo in cargos)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarCargo,
                    new
                    {
                        cargoSocioId = cargo.CargoSocioId,
                        socioId = cargo.SocioId,
                        conceptoId = cargo.ConceptoId,
                        sesionId = cargo.SesionId,
                        fecha = cargo.Fecha,
                        valor = cargo.Valor,
                        pagado = cargo.Pagado,
                        estado = cargo.EstadoComoTexto(),
                        resolucionCondonacionId = cargo.ResolucionCondonacionId,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CargoSocio>> ListarCargosPorSesion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid sesionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCargoSocio>(
            transaccion,
            SqlListarCargosPorSesion,
            new { sesionId },
            ct).ConfigureAwait(false);

        var resultado = new List<CargoSocio>(filas.Count);
        foreach (var fila in filas)
        {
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

            resultado.Add(reconstruido.Valor);
        }

        return resultado;
    }

    private sealed class FilaConcepto
    {
        public string ConceptoId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public string TipoValorTexto { get; init; } = string.Empty;
        public long Valor { get; init; }
        public string VigenteDesdeTexto { get; init; } = string.Empty;
        public string? VigenteHastaTexto { get; init; }
        public string? ResolucionIdTexto { get; init; }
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
