using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;

/// <summary>
/// Repositorio SQL directo con Dapper para el agregado <see cref="Empleado"/> (<c>per_empleado</c>;
/// <c>SCRUM-109 / CU-D3.7</c>, <c>ADR-035</c>).
/// </summary>
public sealed class EmpleadoRepositorio : IEmpleadoRepositorio
{
    private const string ColumnasEmpleado = """
        SELECT empleado_id AS EmpleadoId,
               persona_id AS PersonaId,
               cargo AS Cargo,
               sueldo_mensual AS SueldoMensualCentavos,
               afiliado_iess AS AfiliadoIessEntero,
               fecha_ingreso AS FechaIngreso,
               fecha_salida AS FechaSalidaTexto
        FROM per_empleado
        """;

    private const string SqlObtenerPorId = $"{ColumnasEmpleado}\r\nWHERE empleado_id = @empleadoId\r\nLIMIT 1;";

    private const string SqlObtenerActivoPorPersonaId =
        $"{ColumnasEmpleado}\r\nWHERE persona_id = @personaId\r\n  AND fecha_salida IS NULL\r\nORDER BY fecha_ingreso DESC, rowid DESC\r\nLIMIT 1;";

    private const string SqlObtenerFechaOperativaAbierta = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado = 'ABIERTA'
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO per_empleado (
            empleado_id, persona_id, cargo, sueldo_mensual, afiliado_iess, fecha_ingreso, fecha_salida
        ) VALUES (
            @empleadoId, @personaId, @cargo, @sueldoMensual, @afiliadoIess, @fechaIngreso, @fechaSalida
        );
        """;

    private const string SqlActualizarDesvinculacion = """
        UPDATE per_empleado
        SET fecha_salida = @fechaSalida
        WHERE empleado_id = @empleadoId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public EmpleadoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Empleado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid empleadoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaEmpleado>(
            transaccion,
            SqlObtenerPorId,
            new { empleadoId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<Empleado?> ObtenerActivoPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaEmpleado>(
            transaccion,
            SqlObtenerActivoPorPersonaId,
            new { personaId },
            ct).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlObtenerFechaOperativaAbierta,
            parametros: null,
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Empleado empleado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(empleado);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    empleadoId = empleado.EmpleadoId,
                    personaId = empleado.PersonaId,
                    cargo = empleado.Cargo,
                    sueldoMensual = empleado.SueldoMensual.Centavos,
                    afiliadoIess = empleado.AfiliadoIess ? 1L : 0L,
                    fechaIngreso = empleado.FechaIngreso,
                    fechaSalida = empleado.FechaSalida?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarDesvinculacion(
        ITransaccionUnidadDeTrabajo transaccion,
        Empleado empleado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(empleado);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarDesvinculacion,
                new
                {
                    empleadoId = empleado.EmpleadoId,
                    fechaSalida = empleado.FechaSalida?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static Empleado Mapear(FilaEmpleado fila)
    {
        DateOnly? fechaSalida = string.IsNullOrWhiteSpace(fila.FechaSalidaTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaSalidaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return Empleado.Reconstruir(
            fila.EmpleadoId,
            fila.PersonaId,
            fila.Cargo,
            Dinero.DeCentavos(fila.SueldoMensualCentavos),
            fila.AfiliadoIessEntero != 0L,
            fila.FechaIngreso,
            fechaSalida);
    }

    private sealed record FilaEmpleado(
        Guid EmpleadoId,
        Guid PersonaId,
        string Cargo,
        long SueldoMensualCentavos,
        long AfiliadoIessEntero,
        DateOnly FechaIngreso,
        string? FechaSalidaTexto);
}
