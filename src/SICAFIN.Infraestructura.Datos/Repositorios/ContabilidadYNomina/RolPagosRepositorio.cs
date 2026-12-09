using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Nomina;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>
/// Repositorio SQL directo con Dapper sobre <c>con_rol_pagos</c> y <c>con_rol_pagos_detalle</c>
/// (<c>SCRUM-127 / CU-D8.6</c>, <c>ADR-035</c>).
/// </summary>
public sealed class RolPagosRepositorio : IRolPagosRepositorio
{
    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public RolPagosRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<PeriodoContableContexto?> ObtenerPeriodoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid periodoContableId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT p.periodo_contable_id AS PeriodoContableId,
                   e.anio AS Anio,
                   p.mes AS Mes,
                   p.estado AS Estado
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE p.periodo_contable_id = @periodoContableId
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPeriodo>(
            new CommandDefinition(sql, new { periodoContableId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new PeriodoContableContexto(
                fila.PeriodoContableId,
                checked((int)fila.Anio),
                checked((int)fila.Mes),
                string.Equals(fila.Estado, "ABIERTO", StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT fecha_negocio AS Fecha
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaFecha>(
            new CommandDefinition(sql, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila?.Fecha;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Empleado>> ListarEmpleadosActivosEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaInicioPeriodo,
        DateOnly fechaFinPeriodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT empleado_id AS EmpleadoId,
                   persona_id AS PersonaId,
                   cargo AS Cargo,
                   sueldo_mensual AS SueldoMensualCentavos,
                   afiliado_iess AS AfiliadoIessEntero,
                   fecha_ingreso AS FechaIngreso,
                   fecha_salida AS FechaSalidaTexto
            FROM per_empleado
            WHERE fecha_ingreso <= @fechaFinPeriodo
              AND (fecha_salida IS NULL OR fecha_salida >= @fechaInicioPeriodo)
            ORDER BY fecha_ingreso ASC, empleado_id ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaEmpleado>(
            new CommandDefinition(
                sql,
                new { fechaInicioPeriodo, fechaFinPeriodo },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MapearEmpleado)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ConceptoNominaVigente>> ListarConceptosNominaVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT concepto_nomina_id AS ConceptoNominaId,
                   codigo AS Codigo,
                   nombre AS Nombre,
                   tipo AS Tipo,
                   calculo AS Calculo,
                   porcentaje AS PorcentajeMillonesimas
            FROM con_concepto_nomina
            WHERE vigente_desde <= @fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
            ORDER BY codigo ASC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaConcepto>(
            new CommandDefinition(sql, new { fecha }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => new ConceptoNominaVigente(
                f.ConceptoNominaId,
                f.Codigo,
                f.Nombre,
                f.Tipo,
                f.Calculo,
                f.PorcentajeMillonesimas)),
        ];
    }

    /// <inheritdoc />
    public async Task<bool> ExisteRolEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        string periodo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(periodo);

        const string sql = """
            SELECT EXISTS(
                SELECT 1
                FROM con_rol_pagos
                WHERE periodo = @periodo
            );
            """;

        var existe = await transaccion.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition(sql, new { periodo }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return existe != 0L;
    }

    /// <inheritdoc />
    public async Task<RolPagos?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid rolPagosId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sqlCabecera = """
            SELECT rol_pagos_id AS RolPagosId,
                   periodo_contable_id AS PeriodoContableId,
                   periodo AS Periodo,
                   estado AS Estado,
                   elaborado_por AS ElaboradoPor,
                   aprobado_por AS AprobadoPor,
                   asiento_id AS AsientoId,
                   transaccion_id AS TransaccionId
            FROM con_rol_pagos
            WHERE rol_pagos_id = @rolPagosId
            LIMIT 1;
            """;

        var cabecera = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaRolPagos>(
            new CommandDefinition(sqlCabecera, new { rolPagosId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        if (cabecera is null)
        {
            return null;
        }

        const string sqlDetalles = """
            SELECT d.rol_pagos_id AS RolPagosId,
                   d.empleado_id AS EmpleadoId,
                   d.concepto_nomina_id AS ConceptoNominaId,
                   c.codigo AS CodigoConcepto,
                   c.tipo AS TipoConcepto,
                   d.base AS BaseCentavos,
                   d.valor AS ValorCentavos
            FROM con_rol_pagos_detalle d
            JOIN con_concepto_nomina c ON c.concepto_nomina_id = d.concepto_nomina_id
            WHERE d.rol_pagos_id = @rolPagosId
            ORDER BY d.empleado_id ASC, c.codigo ASC;
            """;

        var filasDetalle = await transaccion.Conexion.QueryAsync<FilaDetalleRol>(
            new CommandDefinition(sqlDetalles, new { rolPagosId }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var estado = RolPagos.ParsearEstado(cabecera.Estado);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado de rol de pagos no reconocido: '{cabecera.Estado}'.");
        }

        var detalles = filasDetalle.Select(static d => new DetalleRolPagos(
            d.RolPagosId,
            d.EmpleadoId,
            d.ConceptoNominaId,
            d.CodigoConcepto,
            d.TipoConcepto,
            Dinero.DeCentavos(d.BaseCentavos),
            Dinero.DeCentavos(d.ValorCentavos)));

        return RolPagos.Reconstruir(
            cabecera.RolPagosId,
            cabecera.PeriodoContableId,
            cabecera.Periodo,
            estado.Valor,
            cabecera.ElaboradoPor,
            cabecera.AprobadoPor,
            cabecera.AsientoId,
            cabecera.TransaccionId,
            detalles);
    }

    /// <inheritdoc />
    public async Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(rol);

        const string sqlCabecera = """
            INSERT INTO con_rol_pagos (
                rol_pagos_id, periodo_contable_id, periodo, estado,
                elaborado_por, aprobado_por, asiento_id, transaccion_id
            ) VALUES (
                @rolPagosId, @periodoContableId, @periodo, @estado,
                @elaboradoPor, NULL, NULL, NULL
            );
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlCabecera,
                new
                {
                    rolPagosId = rol.RolPagosId,
                    periodoContableId = rol.PeriodoContableId,
                    periodo = rol.Periodo,
                    estado = rol.EstadoCodigo,
                    elaboradoPor = rol.ElaboradoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        const string sqlDetalle = """
            INSERT INTO con_rol_pagos_detalle (
                rol_pagos_id, empleado_id, concepto_nomina_id, base, valor
            ) VALUES (
                @rolPagosId, @empleadoId, @conceptoNominaId, @baseValor, @valor
            );
            """;

        foreach (var detalle in rol.Detalles)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlDetalle,
                    new
                    {
                        rolPagosId = detalle.RolPagosId,
                        empleadoId = detalle.EmpleadoId,
                        conceptoNominaId = detalle.ConceptoNominaId,
                        baseValor = detalle.Base.Centavos,
                        valor = detalle.Valor.Centavos,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task ActualizarAprobacion(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(rol);

        const string sql = """
            UPDATE con_rol_pagos
            SET estado = @estado,
                aprobado_por = @aprobadoPor
            WHERE rol_pagos_id = @rolPagosId;
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    rolPagosId = rol.RolPagosId,
                    estado = rol.EstadoCodigo,
                    aprobadoPor = rol.AprobadoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ActualizarPago(
        ITransaccionUnidadDeTrabajo transaccion,
        RolPagos rol,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(rol);

        const string sql = """
            UPDATE con_rol_pagos
            SET estado = @estado,
                asiento_id = @asientoId,
                transaccion_id = @transaccionId
            WHERE rol_pagos_id = @rolPagosId;
            """;

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    rolPagosId = rol.RolPagosId,
                    estado = rol.EstadoCodigo,
                    asientoId = rol.AsientoId,
                    transaccionId = rol.TransaccionId,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static Empleado MapearEmpleado(FilaEmpleado fila)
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

    private sealed class FilaPeriodo
    {
        public Guid PeriodoContableId { get; init; }
        public long Anio { get; init; }
        public long Mes { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaFecha
    {
        public DateOnly Fecha { get; init; }
    }

    private sealed class FilaEmpleado
    {
        public Guid EmpleadoId { get; init; }
        public Guid PersonaId { get; init; }
        public string Cargo { get; init; } = string.Empty;
        public long SueldoMensualCentavos { get; init; }
        public long AfiliadoIessEntero { get; init; }
        public DateOnly FechaIngreso { get; init; }
        public string? FechaSalidaTexto { get; init; }
    }

    private sealed class FilaConcepto
    {
        public Guid ConceptoNominaId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string Calculo { get; init; } = string.Empty;
        public long? PorcentajeMillonesimas { get; init; }
    }

    private sealed class FilaRolPagos
    {
        public Guid RolPagosId { get; init; }
        public Guid PeriodoContableId { get; init; }
        public string Periodo { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public Guid ElaboradoPor { get; init; }
        public Guid? AprobadoPor { get; init; }
        public Guid? AsientoId { get; init; }
        public Guid? TransaccionId { get; init; }
    }

    private sealed class FilaDetalleRol
    {
        public Guid RolPagosId { get; init; }
        public Guid EmpleadoId { get; init; }
        public Guid ConceptoNominaId { get; init; }
        public string CodigoConcepto { get; init; } = string.Empty;
        public string TipoConcepto { get; init; } = string.Empty;
        public long BaseCentavos { get; init; }
        public long ValorCentavos { get; init; }
    }
}
