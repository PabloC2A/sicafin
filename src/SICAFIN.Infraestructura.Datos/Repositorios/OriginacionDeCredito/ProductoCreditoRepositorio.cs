using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.CreditoYCobranza;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ProductoCredito"/> (<c>cmp_producto_financiero</c>,
/// <c>cre_producto_credito</c>, <c>cre_perfil_sujeto_credito</c>, <c>cre_orden_imputacion</c> y
/// <c>cre_requisito_documental</c>; <c>CU-D12.2</c>, <c>SCRUM-64</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ProductoCreditoRepositorio : IProductoCreditoRepositorio
{
    private const string SqlSelectBase = """
        SELECT p.producto_id AS ProductoId,
               p.codigo AS Codigo,
               p.nombre AS Nombre,
               p.estado AS Estado,
               c.segmento_id AS SegmentoId,
               c.metodo AS Metodo,
               c.tasa_nominal_anual AS TasaNominalAnualMillonesimas,
               p.monto_minimo_apertura AS MontoMinimoCentavos,
               c.monto_maximo AS MontoMaximoCentavos,
               c.plazo_max_meses AS PlazoMaxMeses,
               c.pct_encaje AS PctEncajeMillonesimas,
               c.garantes_requeridos AS GarantesRequeridos,
               p.resolucion_id AS ResolucionId,
               p.evaluacion_riesgo_id AS EvaluacionRiesgoId,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHasta,
               e.riesgos_identificados AS RiesgosIdentificados,
               e.nivel_riesgo AS NivelRiesgo,
               e.controles AS Controles,
               e.fecha AS FechaEvaluacion,
               e.resolucion_id AS EvaluacionResolucionId
        FROM cmp_producto_financiero p
        JOIN cre_producto_credito c ON c.producto_id = p.producto_id
        LEFT JOIN pla_evaluacion_riesgo_producto e
          ON e.evaluacion_riesgo_id = p.evaluacion_riesgo_id
        """;

    /// <summary>Inicializa el repositorio asegurando el registro de manejadores de tipo SQLite.</summary>
    public ProductoCreditoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo = 'DIRECTIVO'
                  AND s.clase <> 'INFORMATIVA'
                  AND s.quorum = 1
                  AND (
                      (o.es_unipersonal = 1 AND s.socios_habilitados = 1 AND s.presentes = 1)
                      OR (o.es_unipersonal = 0 AND s.presentes * 2 > s.socios_habilitados)
                  )
                  AND (
                      (r.votos_favor * 2 > s.presentes AND r.votos_favor > r.votos_contra)
                      OR (
                          o.es_unipersonal = 0
                          AND r.votos_favor > 0
                          AND r.votos_favor = r.votos_contra
                          AND (r.votos_favor + 1) * 2 > s.presentes
                          AND EXISTS (
                              SELECT 1
                              FROM aud_comando_procesado cp
                              WHERE cp.operacion = 'ADOPTAR_RESOLUCION'
                                AND cp.entidad_tabla = 'gob_resolucion_organo'
                                AND cp.registro_id = r.resolucion_id
                                AND CASE
                                      WHEN json_valid(cp.resultado_json) = 1
                                      THEN json_extract(cp.resultado_json, '$.votoDirimentePresidente')
                                      ELSE 0
                                    END = 1
                          )
                      )
                  )
                  AND r.materia IN ('CREDITO', 'REGLAMENTO', 'TASAS')
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { resolucionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fechaTexto = await tx.Conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            transaction: tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return DateOnly.TryParse(fechaTexto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteCodigoProducto(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cmp_producto_financiero
                WHERE UPPER(TRIM(codigo)) = UPPER(TRIM(@codigo))
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { codigo },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<ProductoCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = $"{SqlSelectBase}\nWHERE p.producto_id = @productoId AND p.tipo = 'CREDITO';";
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaProductoCredito>(new CommandDefinition(
            sql,
            new { productoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        const string sqlPerfiles = """
            SELECT perfil_sujeto_id AS PerfilSujetoId,
                   producto_id AS ProductoId,
                   edad_min AS EdadMin,
                   edad_max AS EdadMax,
                   actividades AS Actividades,
                   genero AS Genero,
                   ingreso_minimo AS IngresoMinimoCentavos
            FROM cre_perfil_sujeto_credito
            WHERE producto_id = @productoId
            ORDER BY edad_min ASC, ingreso_minimo ASC;
            """;

        const string sqlOrdenes = """
            SELECT producto_id AS ProductoId,
                   canal_id AS CanalId,
                   componente AS Componente,
                   orden AS Orden
            FROM cre_orden_imputacion
            WHERE producto_id = @productoId
            ORDER BY canal_id ASC, orden ASC;
            """;

        const string sqlRequisitos = """
            SELECT requisito_documental_id AS RequisitoDocumentalId,
                   producto_id AS ProductoId,
                   documento AS Documento,
                   obligatorio AS Obligatorio,
                   aplica_garante AS AplicaGarante
            FROM cre_requisito_documental
            WHERE producto_id = @productoId
            ORDER BY documento ASC;
            """;

        var perfiles = (await tx.Conexion.QueryAsync<FilaPerfilSujeto>(new CommandDefinition(
            sqlPerfiles, new { productoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearPerfil)
            .ToArray();

        var ordenes = (await tx.Conexion.QueryAsync<FilaOrdenImputacion>(new CommandDefinition(
            sqlOrdenes, new { productoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearOrden)
            .ToArray();

        var requisitos = (await tx.Conexion.QueryAsync<FilaRequisitoDocumental>(new CommandDefinition(
            sqlRequisitos, new { productoId }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearRequisito)
            .ToArray();

        return MapearProducto(fila, perfiles, ordenes, requisitos);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProductoCredito>> ListarCredito(
        ITransaccionUnidadDeTrabajo tx,
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var parametro = new { soloActivos = soloActivos ? 1 : 0 };
        const string sqlProductos = $"{SqlSelectBase}\nWHERE p.tipo = 'CREDITO' AND (@soloActivos = 0 OR p.estado = 'ACTIVO')\nORDER BY p.vigente_desde DESC, p.codigo ASC;";

        var filas = (await tx.Conexion.QueryAsync<FilaProductoCredito>(new CommandDefinition(
            sqlProductos, parametro, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        if (filas.Length == 0)
        {
            return [];
        }

        const string sqlPerfiles = """
            SELECT s.perfil_sujeto_id AS PerfilSujetoId,
                   s.producto_id AS ProductoId,
                   s.edad_min AS EdadMin,
                   s.edad_max AS EdadMax,
                   s.actividades AS Actividades,
                   s.genero AS Genero,
                   s.ingreso_minimo AS IngresoMinimoCentavos
            FROM cre_perfil_sujeto_credito s
            JOIN cmp_producto_financiero p ON p.producto_id = s.producto_id
            WHERE p.tipo = 'CREDITO' AND (@soloActivos = 0 OR p.estado = 'ACTIVO')
            ORDER BY s.edad_min ASC, s.ingreso_minimo ASC;
            """;

        const string sqlOrdenes = """
            SELECT o.producto_id AS ProductoId,
                   o.canal_id AS CanalId,
                   o.componente AS Componente,
                   o.orden AS Orden
            FROM cre_orden_imputacion o
            JOIN cmp_producto_financiero p ON p.producto_id = o.producto_id
            WHERE p.tipo = 'CREDITO' AND (@soloActivos = 0 OR p.estado = 'ACTIVO')
            ORDER BY o.canal_id ASC, o.orden ASC;
            """;

        const string sqlRequisitos = """
            SELECT r.requisito_documental_id AS RequisitoDocumentalId,
                   r.producto_id AS ProductoId,
                   r.documento AS Documento,
                   r.obligatorio AS Obligatorio,
                   r.aplica_garante AS AplicaGarante
            FROM cre_requisito_documental r
            JOIN cmp_producto_financiero p ON p.producto_id = r.producto_id
            WHERE p.tipo = 'CREDITO' AND (@soloActivos = 0 OR p.estado = 'ACTIVO')
            ORDER BY r.documento ASC;
            """;

        var perfilesPorProducto = (await tx.Conexion.QueryAsync<FilaPerfilSujeto>(new CommandDefinition(
            sqlPerfiles, parametro, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearPerfil)
            .GroupBy(static x => x.ProductoId)
            .ToDictionary(static g => g.Key, static g => (IReadOnlyList<PerfilSujetoCredito>)[.. g]);

        var ordenesPorProducto = (await tx.Conexion.QueryAsync<FilaOrdenImputacion>(new CommandDefinition(
            sqlOrdenes, parametro, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearOrden)
            .GroupBy(static x => x.ProductoId)
            .ToDictionary(static g => g.Key, static g => (IReadOnlyList<OrdenImputacion>)[.. g]);

        var requisitosPorProducto = (await tx.Conexion.QueryAsync<FilaRequisitoDocumental>(new CommandDefinition(
            sqlRequisitos, parametro, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false))
            .Select(MapearRequisito)
            .GroupBy(static x => x.ProductoId)
            .ToDictionary(static g => g.Key, static g => (IReadOnlyList<RequisitoDocumental>)[.. g]);

        return
        [
            .. filas.Select(f => MapearProducto(
                f,
                perfilesPorProducto.GetValueOrDefault(f.ProductoId, []),
                ordenesPorProducto.GetValueOrDefault(f.ProductoId, []),
                requisitosPorProducto.GetValueOrDefault(f.ProductoId, []))),
        ];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ProductoCredito producto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(producto);

        const string sqlCabecera = """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura,
                resolucion_id, evaluacion_riesgo_id, vigente_desde, vigente_hasta
            ) VALUES (
                @ProductoId, 'CREDITO', @Codigo, @Nombre, 'EN_EVALUACION', @MontoMinimoCentavos,
                @ResolucionId, NULL, @VigenteDesde, NULL
            );
            """;

        const string sqlDetalle = """
            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual,
                monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id
            ) VALUES (
                @ProductoId, @SegmentoId, @Nombre, @Metodo, @TasaNominalAnualMillonesimas,
                @MontoMaximoCentavos, @PlazoMaxMeses, @PctEncajeMillonesimas, @GarantesRequeridos, @ResolucionId
            );
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sqlCabecera,
            new
            {
                producto.ProductoId,
                producto.Codigo,
                producto.Nombre,
                MontoMinimoCentavos = producto.MontoMinimo.Centavos,
                producto.ResolucionId,
                producto.VigenteDesde,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sqlDetalle,
            new
            {
                producto.ProductoId,
                producto.SegmentoId,
                producto.Nombre,
                Metodo = producto.MetodoComoTexto(),
                TasaNominalAnualMillonesimas = producto.TasaNominalAnual.Millonesimas,
                MontoMaximoCentavos = producto.MontoMaximo.Centavos,
                producto.PlazoMaxMeses,
                PctEncajeMillonesimas = producto.PctEncaje.Millonesimas,
                producto.GarantesRequeridos,
                producto.ResolucionId,
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task InsertarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        EvaluacionRiesgoProducto evaluacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(evaluacion);

        const string sql = """
            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo,
                controles, resolucion_id, fecha
            ) VALUES (
                @EvaluacionRiesgoId, @ProductoId, @RiesgosIdentificados, @NivelRiesgo,
                @Controles, @ResolucionId, @Fecha
            );
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                evaluacion.EvaluacionRiesgoId,
                evaluacion.ProductoId,
                evaluacion.RiesgosIdentificados,
                NivelRiesgo = evaluacion.NivelComoTexto(),
                evaluacion.Controles,
                evaluacion.ResolucionId,
                evaluacion.Fecha,
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task AsignarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        Guid evaluacionRiesgoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            UPDATE cmp_producto_financiero
            SET evaluacion_riesgo_id = @evaluacionRiesgoId
            WHERE producto_id = @productoId;
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { productoId, evaluacionRiesgoId },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo tx,
        ProductoCredito producto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(producto);

        if (producto.VigenteHasta is { } vigenteHasta)
        {
            const string sqlConCierre = """
                UPDATE cmp_producto_financiero
                SET estado = @Estado,
                    resolucion_id = @ResolucionId,
                    evaluacion_riesgo_id = @EvaluacionRiesgoId,
                    vigente_hasta = @VigenteHasta
                WHERE producto_id = @ProductoId;
                """;

            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sqlConCierre,
                new
                {
                    producto.ProductoId,
                    Estado = producto.EstadoComoTexto(),
                    producto.ResolucionId,
                    producto.EvaluacionRiesgoId,
                    VigenteHasta = vigenteHasta,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
        else
        {
            const string sqlSinCierre = """
                UPDATE cmp_producto_financiero
                SET estado = @Estado,
                    resolucion_id = @ResolucionId,
                    evaluacion_riesgo_id = @EvaluacionRiesgoId
                WHERE producto_id = @ProductoId;
                """;

            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sqlSinCierre,
                new
                {
                    producto.ProductoId,
                    Estado = producto.EstadoComoTexto(),
                    producto.ResolucionId,
                    producto.EvaluacionRiesgoId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }

        const string sqlResolucionCredito = """
            UPDATE cre_producto_credito
            SET resolucion_id = @ResolucionId
            WHERE producto_id = @ProductoId;
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sqlResolucionCredito,
            new { producto.ProductoId, producto.ResolucionId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerCanalIdPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigoCanal,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCanal);

        const string sql = """
            SELECT canal_id
            FROM cre_canal_pago
            WHERE UPPER(TRIM(codigo)) = UPPER(TRIM(@codigoCanal))
            LIMIT 1;
            """;

        return tx.Conexion.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            sql,
            new { codigoCanal },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarCanal(
        ITransaccionUnidadDeTrabajo tx,
        CanalPago canal,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(canal);

        const string sql = """
            INSERT INTO cre_canal_pago (canal_id, codigo)
            VALUES (@CanalId, @Codigo);
            """;

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { canal.CanalId, canal.Codigo },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> ObtenerCodigosCanales(
        ITransaccionUnidadDeTrabajo tx,
        IEnumerable<Guid> canalIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(canalIds);

        var idsTexto = canalIds
            .Where(static id => id != Guid.Empty)
            .Distinct()
            .Select(static id => id.ToString("D", CultureInfo.InvariantCulture))
            .ToArray();

        if (idsTexto.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        const string sql = """
            SELECT canal_id AS CanalId, codigo AS Codigo
            FROM cre_canal_pago
            WHERE canal_id IN @idsTexto;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCanal>(new CommandDefinition(
            sql,
            new { idsTexto },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return filas.ToDictionary(static f => f.CanalId, static f => f.Codigo);
    }

    /// <inheritdoc />
    public async Task InsertarPerfilesSujeto(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<PerfilSujetoCredito> perfiles,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(perfiles);

        const string sql = """
            INSERT INTO cre_perfil_sujeto_credito (
                perfil_sujeto_id, producto_id, edad_min, edad_max, actividades, genero, ingreso_minimo
            ) VALUES (
                @PerfilSujetoId, @ProductoId, @EdadMin, @EdadMax, @Actividades, @Genero, @IngresoMinimoCentavos
            );
            """;

        foreach (var perfil in perfiles)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    perfil.PerfilSujetoId,
                    perfil.ProductoId,
                    perfil.EdadMin,
                    perfil.EdadMax,
                    perfil.Actividades,
                    perfil.Genero,
                    IngresoMinimoCentavos = perfil.IngresoMinimo.Centavos,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task InsertarOrdenesImputacion(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<OrdenImputacion> ordenes,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(ordenes);

        const string sql = """
            INSERT INTO cre_orden_imputacion (producto_id, canal_id, componente, orden)
            VALUES (@ProductoId, @CanalId, @Componente, @Orden);
            """;

        foreach (var orden in ordenes)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    orden.ProductoId,
                    orden.CanalId,
                    Componente = ComponenteComoTexto(orden.Componente),
                    orden.Orden,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task InsertarRequisitosDocumentales(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<RequisitoDocumental> requisitos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(requisitos);

        const string sql = """
            INSERT INTO cre_requisito_documental (
                requisito_documental_id, producto_id, documento, obligatorio, aplica_garante
            ) VALUES (
                @RequisitoDocumentalId, @ProductoId, @Documento, @Obligatorio, @AplicaGarante
            );
            """;

        foreach (var req in requisitos)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    req.RequisitoDocumentalId,
                    req.ProductoId,
                    req.Documento,
                    Obligatorio = req.Obligatorio ? 1 : 0,
                    AplicaGarante = req.AplicaGarante ? 1 : 0,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private static ProductoCredito MapearProducto(
        FilaProductoCredito fila,
        IReadOnlyList<PerfilSujetoCredito> perfiles,
        IReadOnlyList<OrdenImputacion> ordenes,
        IReadOnlyList<RequisitoDocumental> requisitos)
    {
        EvaluacionRiesgoProducto? evaluacion = null;
        if (fila.EvaluacionRiesgoId is { } evalId &&
            fila.RiesgosIdentificados is not null &&
            fila.NivelRiesgo is not null &&
            fila.Controles is not null &&
            fila.FechaEvaluacion is { } fechaEval)
        {
            evaluacion = EvaluacionRiesgoProducto.Rehidratar(
                evalId,
                fila.ProductoId,
                fila.RiesgosIdentificados,
                fila.NivelRiesgo,
                fila.Controles,
                fechaEval,
                fila.EvaluacionResolucionId);
        }

        return ProductoCredito.Rehidratar(
            fila.ProductoId,
            fila.Codigo,
            fila.Nombre,
            fila.Estado,
            fila.SegmentoId,
            fila.Metodo,
            fila.TasaNominalAnualMillonesimas,
            fila.MontoMinimoCentavos,
            fila.MontoMaximoCentavos,
            checked((int)fila.PlazoMaxMeses),
            fila.PctEncajeMillonesimas,
            checked((int)fila.GarantesRequeridos),
            fila.ResolucionId,
            fila.EvaluacionRiesgoId,
            evaluacion,
            fila.VigenteDesde,
            fila.VigenteHasta,
            perfiles,
            ordenes,
            requisitos);
    }

    private static PerfilSujetoCredito MapearPerfil(FilaPerfilSujeto fila) =>
        PerfilSujetoCredito.Rehidratar(
            fila.PerfilSujetoId,
            fila.ProductoId,
            checked((int)fila.EdadMin),
            checked((int)fila.EdadMax),
            fila.Actividades,
            fila.Genero,
            fila.IngresoMinimoCentavos);

    private static OrdenImputacion MapearOrden(FilaOrdenImputacion fila)
    {
        var componente = fila.Componente switch
        {
            "MORA" => ComponentePago.Mora,
            "INTERES" => ComponentePago.Interes,
            "CAPITAL" => ComponentePago.Capital,
            _ => throw new InvalidOperationException($"Componente de imputación desconocido: '{fila.Componente}'."),
        };

        var resultado = OrdenImputacion.Crear(fila.ProductoId, fila.CanalId, componente, checked((int)fila.Orden));
        return resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException(resultado.Error.Mensaje);
    }

    private static RequisitoDocumental MapearRequisito(FilaRequisitoDocumental fila) =>
        RequisitoDocumental.Reconstruir(
            fila.RequisitoDocumentalId,
            fila.ProductoId,
            fila.Documento,
            fila.Obligatorio != 0,
            fila.AplicaGarante != 0);

    private static string ComponenteComoTexto(ComponentePago componente) => componente switch
    {
        ComponentePago.Mora => "MORA",
        ComponentePago.Interes => "INTERES",
        ComponentePago.Capital => "CAPITAL",
        _ => throw new InvalidOperationException($"Componente de imputación no soportado: {componente}."),
    };

    private sealed class FilaProductoCredito
    {
        public Guid ProductoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public Guid SegmentoId { get; init; }
        public string Metodo { get; init; } = string.Empty;
        public long TasaNominalAnualMillonesimas { get; init; }
        public long MontoMinimoCentavos { get; init; }
        public long MontoMaximoCentavos { get; init; }
        public long PlazoMaxMeses { get; init; }
        public long PctEncajeMillonesimas { get; init; }
        public long GarantesRequeridos { get; init; }
        public Guid? ResolucionId { get; init; }
        public Guid? EvaluacionRiesgoId { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public string? RiesgosIdentificados { get; init; }
        public string? NivelRiesgo { get; init; }
        public string? Controles { get; init; }
        public DateOnly? FechaEvaluacion { get; init; }
        public Guid? EvaluacionResolucionId { get; init; }
    }

    private sealed class FilaPerfilSujeto
    {
        public Guid PerfilSujetoId { get; init; }
        public Guid ProductoId { get; init; }
        public long EdadMin { get; init; }
        public long EdadMax { get; init; }
        public string Actividades { get; init; } = string.Empty;
        public string Genero { get; init; } = string.Empty;
        public long IngresoMinimoCentavos { get; init; }
    }

    private sealed class FilaOrdenImputacion
    {
        public Guid ProductoId { get; init; }
        public Guid CanalId { get; init; }
        public string Componente { get; init; } = string.Empty;
        public long Orden { get; init; }
    }

    private sealed class FilaRequisitoDocumental
    {
        public Guid RequisitoDocumentalId { get; init; }
        public Guid ProductoId { get; init; }
        public string Documento { get; init; } = string.Empty;
        public long Obligatorio { get; init; }
        public long AplicaGarante { get; init; }
    }

    private sealed class FilaCanal
    {
        public Guid CanalId { get; init; }
        public string Codigo { get; init; } = string.Empty;
    }
}
