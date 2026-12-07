using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.CreditoYCobranza;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Aplicacion.D12;

/// <summary>Datos para registrar un segmento nuevo cuando no existe en catálogo (<c>CU-D12.2 CA-2</c>).</summary>
public sealed record NuevoSegmentoCreditoEntrada(
    string Codigo,
    string Nombre,
    long? TasaEfectivaMaximaMillonesimas = null,
    Guid? NormaId = null,
    DateOnly? VigenteDesde = null);

/// <summary>Entrada para registrar un perfil de sujeto de crédito (<c>cre_perfil_sujeto_credito</c>).</summary>
public sealed record PerfilSujetoCreditoEntrada(
    int EdadMin,
    int EdadMax,
    string Actividades,
    string? Genero,
    long IngresoMinimoCentavos);

/// <summary>Entrada para registrar el orden de imputación de un canal de pago (<c>cre_orden_imputacion</c>).</summary>
public sealed record OrdenImputacionCanalEntrada(
    Guid? CanalId,
    string? CodigoCanal,
    IReadOnlyList<PosicionImputacionEntrada> OrdenImputacion);

/// <summary>Entrada para registrar un requisito documental del producto (<c>cre_requisito_documental</c>).</summary>
public sealed record RequisitoDocumentalProductoEntrada(
    string Documento,
    bool Obligatorio,
    bool AplicaGarante);

/// <summary>Comando idempotente para definir un producto de crédito (<c>CU-D12.2</c>, <c>SCRUM-64</c>).</summary>
public sealed record DefinirProductoCreditoComando(
    Guid ComandoId,
    string Codigo,
    string Nombre,
    Guid? SegmentoId,
    NuevoSegmentoCreditoEntrada? NuevoSegmento,
    string Metodo,
    long TasaNominalAnualMillonesimas,
    long MontoMinimoCentavos,
    long MontoMaximoCentavos,
    int PlazoMaxMeses,
    long PctEncajeMillonesimas,
    int GarantesRequeridos,
    DateOnly VigenteDesde,
    Guid ResolucionId,
    EvaluacionRiesgoEntrada? EvaluacionRiesgo,
    bool ActivarAlDefinir,
    IReadOnlyList<PerfilSujetoCreditoEntrada>? PerfilesSujeto = null,
    IReadOnlyList<OrdenImputacionCanalEntrada>? OrdenesImputacion = null,
    IReadOnlyList<RequisitoDocumentalProductoEntrada>? RequisitosDocumentales = null);

/// <summary>Comando idempotente para activar o reactivar un producto de crédito (<c>ES-14</c>).</summary>
public sealed record ActivarProductoCreditoComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId,
    EvaluacionRiesgoEntrada? EvaluacionRiesgo = null);

/// <summary>Comando idempotente para suspender un producto de crédito activo (<c>CA-4</c>, <c>ES-14</c>).</summary>
public sealed record SuspenderProductoCreditoComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId);

/// <summary>Comando idempotente para retirar definitivamente un producto de crédito (<c>CA-4</c>, <c>ES-14</c>).</summary>
public sealed record RetirarProductoCreditoComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId,
    DateOnly? VigenteHasta = null);

/// <summary>Proyección libre de dominio de un perfil de sujeto de crédito.</summary>
public sealed record PerfilSujetoCreditoDto(
    Guid PerfilSujetoId,
    int EdadMin,
    int EdadMax,
    string Actividades,
    string Genero,
    long IngresoMinimoCentavos);

/// <summary>Proyección libre de dominio del orden de imputación por canal.</summary>
public sealed record OrdenImputacionCanalDto(
    Guid CanalId,
    string CodigoCanal,
    IReadOnlyList<PosicionImputacionDto> OrdenImputacion);

/// <summary>Proyección libre de dominio de un requisito documental del producto.</summary>
public sealed record RequisitoDocumentalProductoDto(
    Guid RequisitoDocumentalId,
    string Documento,
    bool Obligatorio,
    bool AplicaGarante);

/// <summary>Proyección libre de dominio de <see cref="ProductoCredito"/>.</summary>
public sealed record ProductoCreditoDto(
    Guid ProductoId,
    string Codigo,
    string Nombre,
    string Estado,
    Guid SegmentoId,
    string CodigoSegmento,
    string NombreSegmento,
    string Metodo,
    long TasaNominalAnualMillonesimas,
    long TasaEfectivaMaximaVigenteMillonesimas,
    long MontoMinimoCentavos,
    long MontoMaximoCentavos,
    int PlazoMaxMeses,
    long PctEncajeMillonesimas,
    int GarantesRequeridos,
    Guid? ResolucionId,
    Guid? EvaluacionRiesgoId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    EvaluacionRiesgoProductoDto? EvaluacionRiesgo,
    IReadOnlyList<PerfilSujetoCreditoDto> PerfilesSujeto,
    IReadOnlyList<OrdenImputacionCanalDto> OrdenesImputacion,
    IReadOnlyList<RequisitoDocumentalProductoDto> RequisitosDocumentales);

/// <summary>
/// Orquestador de <c>CU-D12.2 Definir producto de crédito</c> (<c>SCRUM-64</c>): valida resolución del
/// órgano directivo, registra segmento si no existe (<c>CA-2</c>), verifica tasa máxima vigente (<c>CA-3</c>),
/// gestiona ciclo de vida <c>ES-14</c> (<c>CA-1</c>, <c>CA-4</c>) e idempotencia (<c>CA-5</c>).
/// </summary>
public sealed class ServicioDefinirProductoDeCredito(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IProductoCreditoRepositorio productos,
    ISegmentoCreditoRepositorio segmentos,
    IParametrosVigentes parametrosVigentes,
    ITraductorErrores traductorErrores,
    TimeProvider? reloj = null)
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoDefinirProductoDeCredito = "d12.definir_producto_de_credito";

    private const string TablaProducto = "cmp_producto_financiero";

    /// <summary>Define y opcionalmente activa un producto de crédito (<c>CA-1</c>, <c>CA-2</c>, <c>CA-3</c>, <c>CA-5</c>, <c>CA-6</c>).</summary>
    public Task<RespuestaAplicacion<ProductoCreditoDto>> DefinirProductoCredito(
        DefinirProductoCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ProductoCreditoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaDefinirProductoCredito(this, comando, actorId),
            ct);
    }

    /// <summary>Activa o reactiva un producto de crédito en evaluación o suspendido (<c>ES-14</c>).</summary>
    public Task<RespuestaAplicacion<ProductoCreditoDto>> ActivarProductoCredito(
        ActivarProductoCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ProductoCreditoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaActivarProductoCredito(this, comando, actorId),
            ct);
    }

    /// <summary>Suspende un producto de crédito activo con resolución del órgano directivo (<c>CA-4</c>).</summary>
    public Task<RespuestaAplicacion<ProductoCreditoDto>> SuspenderProductoCredito(
        SuspenderProductoCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ProductoCreditoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaSuspenderProductoCredito(this, comando, actorId),
            ct);
    }

    /// <summary>Retira definitivamente un producto de crédito con resolución del órgano directivo (<c>CA-4</c>).</summary>
    public Task<RespuestaAplicacion<ProductoCreditoDto>> RetirarProductoCredito(
        RetirarProductoCreditoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ProductoCreditoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRetirarProductoCredito(this, comando, actorId),
            ct);
    }

    /// <summary>Consulta los productos de crédito registrados.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<ProductoCreditoDto>>> ConsultarProductosCredito(
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<ProductoCreditoDto>>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar los productos de crédito.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            try
            {
                var autorizado = await AutorizarActorAsync(tx, usuarioId, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<ProductoCreditoDto>>.Fallo(autorizado.Error));
                }

                var lista = await productos.ListarCredito(tx, soloActivos, ct).ConfigureAwait(false);
                var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
                var fechaRef = fechaOperativa ?? DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);
                var segmentosCache = new Dictionary<Guid, SegmentoCredito>();
                var canalIds = lista.SelectMany(static p => p.OrdenesImputacion.Select(static o => o.CanalId)).Distinct();
                var codigosCanales = await productos.ObtenerCodigosCanales(tx, canalIds, ct).ConfigureAwait(false);

                var salida = new List<ProductoCreditoDto>(lista.Count);
                foreach (var producto in lista)
                {
                    if (!segmentosCache.TryGetValue(producto.SegmentoId, out var seg))
                    {
                        seg = await segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
                        if (seg is not null)
                        {
                            segmentosCache[producto.SegmentoId] = seg;
                        }
                    }

                    salida.Add(ProyectarDto(producto, seg, fechaRef, codigosCanales));
                }

                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Exito<IReadOnlyList<ProductoCreditoDto>>(salida);
            }
            catch (DbException ex)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<ProductoCreditoDto>>.Fallo(traductorErrores.Traducir(ex)));
            }
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<IReadOnlyList<ProductoCreditoDto>>.Fallo(traductorErrores.Traducir(ex)));
        }
    }

    private RespuestaAplicacion<T>? ValidarSesionYComando<T>(Guid comandoId, out Guid actorId)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-SEG-SESION",
                "Debe iniciar sesión para definir o gestionar productos de crédito.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return RespuestaAplicacion.Fallo<T>(
                "E-COM-COMANDO-ID",
                "Ingrese un identificador de comando UUIDv7 válido.");
        }

        actorId = usuarioId;
        return null;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolPermitido, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoDefinirProductoDeCredito, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para definir productos de crédito.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<ProductoCreditoDto>>> EjecutarDefinirAsync(
        ITransaccionUnidadDeTrabajo tx,
        DefinirProductoCreditoComando comando,
        CancellationToken ct)
    {
        if (!await productos.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La definición del producto de crédito requiere una resolución aprobada con cuórum y materia CREDITO, REGLAMENTO o TASAS del Órgano directivo en sesión no informativa.");
        }

        if (comando.EvaluacionRiesgo?.ResolucionId is { } evalResId &&
            !await productos.EsResolucionDeOrganoDirectivoCompetente(tx, evalResId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La resolución vinculada a la evaluación de riesgo debe corresponder al Órgano directivo competente.");
        }

        var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para definir el producto de crédito.");
        }

        var codigoNormalizado = (comando.Codigo ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture);
        if (!string.IsNullOrEmpty(codigoNormalizado) &&
            await productos.ExisteCodigoProducto(tx, codigoNormalizado, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CRE-CODIGO-DUPLICADO",
                $"Ya existe un producto financiero registrado con el código '{codigoNormalizado}'.");
        }

        var topeActivos = await parametrosVigentes.TopeActivos(fechaOperativa.Value, ct).ConfigureAwait(false);
        if (topeActivos.EsFallo)
        {
            return topeActivos.Error;
        }

        if (topeActivos.Valor is { } tope && Dinero.DeCentavos(comando.MontoMaximoCentavos) > tope)
        {
            return Error.Funcional(
                "E-CRE-MONTO-SUPERA-TOPE",
                "El monto máximo del producto de crédito no puede superar el tope normativo de activos vigente.");
        }

        var segmentoResultado = await ResolverORegistrarSegmentoAsync(tx, comando, ct).ConfigureAwait(false);
        if (segmentoResultado.EsFallo)
        {
            return segmentoResultado.Error;
        }

        var segmento = segmentoResultado.Valor;
        var metodoResultado = ProductoCredito.ParsearMetodo(comando.Metodo);
        if (metodoResultado.EsFallo)
        {
            return metodoResultado.Error;
        }

        var productoId = Guid.CreateVersion7();

        var perfilesResultado = ConstruirPerfiles(productoId, comando.PerfilesSujeto);
        if (perfilesResultado.EsFallo)
        {
            return perfilesResultado.Error;
        }

        var ordenesResultado = await ConstruirOrdenesAsync(tx, productoId, comando.OrdenesImputacion, ct).ConfigureAwait(false);
        if (ordenesResultado.EsFallo)
        {
            return ordenesResultado.Error;
        }

        var requisitosResultado = ConstruirRequisitos(productoId, comando.RequisitosDocumentales);
        if (requisitosResultado.EsFallo)
        {
            return requisitosResultado.Error;
        }

        var productoResultado = ProductoCredito.Crear(
            productoId,
            codigoNormalizado,
            comando.Nombre ?? string.Empty,
            segmento,
            metodoResultado.Valor,
            Tasa.DeMillonesimas(comando.TasaNominalAnualMillonesimas),
            Dinero.DeCentavos(comando.MontoMinimoCentavos),
            Dinero.DeCentavos(comando.MontoMaximoCentavos),
            comando.PlazoMaxMeses,
            Tasa.DeMillonesimas(comando.PctEncajeMillonesimas),
            comando.GarantesRequeridos,
            comando.VigenteDesde,
            fechaOperativa.Value,
            comando.ResolucionId,
            perfilesResultado.Valor,
            ordenesResultado.Valor.Ordenes,
            requisitosResultado.Valor);
        if (productoResultado.EsFallo)
        {
            return productoResultado.Error;
        }

        var producto = productoResultado.Valor;
        await productos.Insertar(tx, producto, ct).ConfigureAwait(false);

        if (perfilesResultado.Valor.Count > 0)
        {
            await productos.InsertarPerfilesSujeto(tx, perfilesResultado.Valor, ct).ConfigureAwait(false);
        }

        if (ordenesResultado.Valor.Ordenes.Count > 0)
        {
            await productos.InsertarOrdenesImputacion(tx, ordenesResultado.Valor.Ordenes, ct).ConfigureAwait(false);
        }

        if (requisitosResultado.Valor.Count > 0)
        {
            await productos.InsertarRequisitosDocumentales(tx, requisitosResultado.Valor, ct).ConfigureAwait(false);
        }

        if (comando.EvaluacionRiesgo is { } evalEntrada)
        {
            var evalResultado = EvaluacionRiesgoProducto.Crear(
                Guid.CreateVersion7(),
                productoId,
                evalEntrada.RiesgosIdentificados,
                evalEntrada.NivelRiesgo,
                evalEntrada.Controles,
                evalEntrada.Fecha,
                evalEntrada.ResolucionId ?? comando.ResolucionId);
            if (evalResultado.EsFallo)
            {
                return evalResultado.Error;
            }

            var asociacion = producto.AsociarEvaluacionRiesgo(evalResultado.Valor);
            if (asociacion.EsFallo)
            {
                return asociacion.Error;
            }

            await productos.InsertarEvaluacionRiesgo(tx, evalResultado.Valor, ct).ConfigureAwait(false);
            await productos.AsignarEvaluacionRiesgo(tx, productoId, evalResultado.Valor.EvaluacionRiesgoId, ct).ConfigureAwait(false);
        }

        if (comando.ActivarAlDefinir)
        {
            var activacion = producto.Activar(segmento, fechaOperativa.Value, comando.ResolucionId);
            if (activacion.EsFallo)
            {
                return activacion.Error;
            }

            await productos.ActualizarEstado(tx, producto, ct).ConfigureAwait(false);
        }

        var dto = ProyectarDto(producto, segmento, fechaOperativa.Value, ordenesResultado.Valor.CodigosCanales);
        return new SalidaComando<ProductoCreditoDto>(productoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<ProductoCreditoDto>>> EjecutarActivarAsync(
        ITransaccionUnidadDeTrabajo tx,
        ActivarProductoCreditoComando comando,
        CancellationToken ct)
    {
        if (comando.ProductoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "El identificador del producto de crédito es obligatorio.");
        }

        if (!await productos.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La activación del producto de crédito requiere una resolución competente del Órgano directivo.");
        }

        if (comando.EvaluacionRiesgo?.ResolucionId is { } evalResId &&
            !await productos.EsResolucionDeOrganoDirectivoCompetente(tx, evalResId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La resolución vinculada a la evaluación de riesgo debe corresponder al Órgano directivo competente.");
        }

        var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
        }

        var producto = await productos.ObtenerPorId(tx, comando.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito indicado no existe.");
        }

        var segmento = await segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
        if (segmento is null)
        {
            return Error.Funcional("E-CRE-SEGMENTO-NO-ENCONTRADO", "No se encontró el segmento asociado al producto de crédito.");
        }

        if (comando.EvaluacionRiesgo is { } evalEntrada)
        {
            var evalResultado = EvaluacionRiesgoProducto.Crear(
                Guid.CreateVersion7(),
                producto.ProductoId,
                evalEntrada.RiesgosIdentificados,
                evalEntrada.NivelRiesgo,
                evalEntrada.Controles,
                evalEntrada.Fecha,
                evalEntrada.ResolucionId ?? comando.ResolucionId);
            if (evalResultado.EsFallo)
            {
                return evalResultado.Error;
            }

            var asociacion = producto.AsociarEvaluacionRiesgo(evalResultado.Valor);
            if (asociacion.EsFallo)
            {
                return asociacion.Error;
            }

            await productos.InsertarEvaluacionRiesgo(tx, evalResultado.Valor, ct).ConfigureAwait(false);
            await productos.AsignarEvaluacionRiesgo(tx, producto.ProductoId, evalResultado.Valor.EvaluacionRiesgoId, ct).ConfigureAwait(false);
        }

        var activacion = producto.Activar(segmento, fechaOperativa.Value, comando.ResolucionId);
        if (activacion.EsFallo)
        {
            return activacion.Error;
        }

        await productos.ActualizarEstado(tx, producto, ct).ConfigureAwait(false);
        var codigosCanales = await productos.ObtenerCodigosCanales(
            tx,
            producto.OrdenesImputacion.Select(static o => o.CanalId),
            ct).ConfigureAwait(false);
        var dto = ProyectarDto(producto, segmento, fechaOperativa.Value, codigosCanales);
        return new SalidaComando<ProductoCreditoDto>(producto.ProductoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<ProductoCreditoDto>>> EjecutarSuspenderAsync(
        ITransaccionUnidadDeTrabajo tx,
        SuspenderProductoCreditoComando comando,
        CancellationToken ct)
    {
        if (comando.ProductoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "El identificador del producto de crédito es obligatorio.");
        }

        if (!await productos.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "La suspensión del producto de crédito requiere una resolución competente del Órgano directivo.");
        }

        var producto = await productos.ObtenerPorId(tx, comando.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito indicado no existe.");
        }

        var suspension = producto.Suspender(comando.ResolucionId);
        if (suspension.EsFallo)
        {
            return suspension.Error;
        }

        await productos.ActualizarEstado(tx, producto, ct).ConfigureAwait(false);
        var segmento = await segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
        var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        var codigosCanales = await productos.ObtenerCodigosCanales(
            tx,
            producto.OrdenesImputacion.Select(static o => o.CanalId),
            ct).ConfigureAwait(false);
        var dto = ProyectarDto(producto, segmento, fechaOperativa ?? producto.VigenteDesde, codigosCanales);
        return new SalidaComando<ProductoCreditoDto>(producto.ProductoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SalidaComando<ProductoCreditoDto>>> EjecutarRetirarAsync(
        ITransaccionUnidadDeTrabajo tx,
        RetirarProductoCreditoComando comando,
        CancellationToken ct)
    {
        if (comando.ProductoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "El identificador del producto de crédito es obligatorio.");
        }

        if (!await productos.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "El retiro del producto de crédito requiere una resolución competente del Órgano directivo.");
        }

        var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
        }

        var producto = await productos.ObtenerPorId(tx, comando.ProductoId, ct).ConfigureAwait(false);
        if (producto is null)
        {
            return Error.Funcional("E-CRE-PRODUCTO-NO-ENCONTRADO", "El producto de crédito indicado no existe.");
        }

        var fechaRetiro = comando.VigenteHasta ?? (fechaOperativa.Value >= producto.VigenteDesde ? fechaOperativa.Value : producto.VigenteDesde);
        var retiro = producto.Retirar(comando.ResolucionId, fechaRetiro, fechaOperativa.Value);
        if (retiro.EsFallo)
        {
            return retiro.Error;
        }

        await productos.ActualizarEstado(tx, producto, ct).ConfigureAwait(false);
        var segmento = await segmentos.ObtenerPorId(tx, producto.SegmentoId, ct).ConfigureAwait(false);
        var codigosCanales = await productos.ObtenerCodigosCanales(
            tx,
            producto.OrdenesImputacion.Select(static o => o.CanalId),
            ct).ConfigureAwait(false);
        var dto = ProyectarDto(producto, segmento, fechaOperativa.Value, codigosCanales);
        return new SalidaComando<ProductoCreditoDto>(producto.ProductoId.ToString("D", CultureInfo.InvariantCulture), dto);
    }

    private async Task<Resultado<SegmentoCredito>> ResolverORegistrarSegmentoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DefinirProductoCreditoComando comando,
        CancellationToken ct)
    {
        if (comando.SegmentoId is { } segmentoId && segmentoId != Guid.Empty)
        {
            var existente = await segmentos.ObtenerPorId(tx, segmentoId, ct).ConfigureAwait(false);
            return existente is not null
                ? existente
                : Error.Funcional("E-CRE-SEGMENTO-NO-ENCONTRADO", "El segmento de crédito indicado no existe en el catálogo.");
        }

        if (comando.NuevoSegmento is not { } nuevo)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-OBLIGATORIO",
                "Seleccione un segmento de crédito existente o proporcione los datos para registrar uno nuevo.");
        }

        var codigoLimpio = (nuevo.Codigo ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture);
        if (string.IsNullOrEmpty(codigoLimpio))
        {
            return Error.Funcional("E-CRE-SEGMENTO-CODIGO", "El código del segmento de crédito es obligatorio.");
        }

        var segmento = await segmentos.ObtenerPorCodigo(tx, codigoLimpio, ct).ConfigureAwait(false);
        if (segmento is null)
        {
            var creacionSeg = SegmentoCredito.Crear(Guid.CreateVersion7(), codigoLimpio, nuevo.Nombre);
            if (creacionSeg.EsFallo)
            {
                return creacionSeg.Error;
            }

            segmento = creacionSeg.Valor;
            await segmentos.InsertarSegmento(tx, segmento, ct).ConfigureAwait(false);
        }

        if (nuevo.TasaEfectivaMaximaMillonesimas is { } tasaMax)
        {
            if (nuevo.NormaId is not { } normaId || normaId == Guid.Empty)
            {
                return Error.Funcional(
                    "E-REG-NORMA-OBLIGATORIA",
                    "Se requiere una norma vigente para registrar la tasa efectiva máxima del nuevo segmento.");
            }

            var norma = await segmentos.ObtenerNorma(tx, normaId, ct).ConfigureAwait(false);
            if (norma is null)
            {
                return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma indicada para la tasa máxima no existe.");
            }

            var fechaInicioTasa = nuevo.VigenteDesde ?? comando.VigenteDesde;
            var fijar = segmento.FijarTasaMaxima(
                Guid.CreateVersion7(),
                Tasa.DeMillonesimas(tasaMax),
                fechaInicioTasa,
                normaId,
                _reloj.GetUtcNow(),
                norma.VigenteDesde);
            if (fijar.EsFallo)
            {
                return fijar.Error;
            }

            if (fijar.Valor.TasaAnteriorCerrada is { } cerrada && cerrada.VigenteHasta is { } cierreFecha)
            {
                await segmentos.CerrarTasaMaxima(tx, cerrada.TasaMaximaId, cierreFecha, ct).ConfigureAwait(false);
            }

            await segmentos.InsertarTasaMaxima(tx, fijar.Valor.NuevaTasa, ct).ConfigureAwait(false);
        }

        return segmento;
    }

    private static Resultado<IReadOnlyList<PerfilSujetoCredito>> ConstruirPerfiles(
        Guid productoId,
        IReadOnlyList<PerfilSujetoCreditoEntrada>? entradas)
    {
        if (entradas is null || entradas.Count == 0)
        {
            return Array.Empty<PerfilSujetoCredito>();
        }

        var salida = new List<PerfilSujetoCredito>(entradas.Count);
        foreach (var e in entradas)
        {
            var res = PerfilSujetoCredito.Crear(
                Guid.CreateVersion7(),
                productoId,
                e.EdadMin,
                e.EdadMax,
                e.Actividades,
                e.Genero,
                Dinero.DeCentavos(e.IngresoMinimoCentavos));
            if (res.EsFallo)
            {
                return res.Error;
            }

            salida.Add(res.Valor);
        }

        return salida;
    }

    private async Task<Resultado<(IReadOnlyList<OrdenImputacion> Ordenes, IReadOnlyDictionary<Guid, string> CodigosCanales)>> ConstruirOrdenesAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        IReadOnlyList<OrdenImputacionCanalEntrada>? entradas,
        CancellationToken ct)
    {
        var codigosCanales = new Dictionary<Guid, string>();
        if (entradas is null || entradas.Count == 0)
        {
            return (Array.Empty<OrdenImputacion>(), codigosCanales);
        }

        var ordenes = new List<OrdenImputacion>();
        foreach (var canalEntrada in entradas)
        {
            Guid canalId;
            string codigoCanal;

            if (canalEntrada.CanalId is { } idExistente && idExistente != Guid.Empty)
            {
                canalId = idExistente;
                var mapa = await productos.ObtenerCodigosCanales(tx, [idExistente], ct).ConfigureAwait(false);
                if (!mapa.TryGetValue(idExistente, out var codigoEncontrado))
                {
                    return Error.Funcional("E-CRE-CANAL-NO-ENCONTRADO", "El canal de pago indicado no existe.");
                }

                codigoCanal = codigoEncontrado;
            }
            else if (!string.IsNullOrWhiteSpace(canalEntrada.CodigoCanal))
            {
                codigoCanal = canalEntrada.CodigoCanal.Trim().ToUpper(CultureInfo.InvariantCulture);
                var idPorCodigo = await productos.ObtenerCanalIdPorCodigo(tx, codigoCanal, ct).ConfigureAwait(false);
                if (idPorCodigo is { } encontrado)
                {
                    canalId = encontrado;
                }
                else
                {
                    var nuevoCanal = CanalPago.Crear(Guid.CreateVersion7(), codigoCanal);
                    if (nuevoCanal.EsFallo)
                    {
                        return nuevoCanal.Error;
                    }

                    await productos.InsertarCanal(tx, nuevoCanal.Valor, ct).ConfigureAwait(false);
                    canalId = nuevoCanal.Valor.CanalId;
                }
            }
            else
            {
                return Error.Funcional("E-CRE-CANAL-001", "Cada orden de imputación debe especificar un canal de pago válido.");
            }

            codigosCanales[canalId] = codigoCanal;

            foreach (var pos in canalEntrada.OrdenImputacion)
            {
                var comp = ParsearComponente(pos.Componente);
                if (comp.EsFallo)
                {
                    return comp.Error;
                }

                var orden = OrdenImputacion.Crear(productoId, canalId, comp.Valor, pos.Orden);
                if (orden.EsFallo)
                {
                    return orden.Error;
                }

                ordenes.Add(orden.Valor);
            }
        }

        return (ordenes, codigosCanales);
    }

    private static Resultado<IReadOnlyList<RequisitoDocumental>> ConstruirRequisitos(
        Guid productoId,
        IReadOnlyList<RequisitoDocumentalProductoEntrada>? entradas)
    {
        if (entradas is null || entradas.Count == 0)
        {
            return Array.Empty<RequisitoDocumental>();
        }

        var salida = new List<RequisitoDocumental>(entradas.Count);
        foreach (var e in entradas)
        {
            var res = RequisitoDocumental.Crear(
                Guid.CreateVersion7(),
                productoId,
                e.Documento,
                e.Obligatorio,
                e.AplicaGarante);
            if (res.EsFallo)
            {
                return res.Error;
            }

            salida.Add(res.Valor);
        }

        return salida;
    }

    private static Resultado<ComponentePago> ParsearComponente(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "MORA" => ComponentePago.Mora,
            "INTERES" => ComponentePago.Interes,
            "CAPITAL" => ComponentePago.Capital,
            _ => Error.Funcional(
                "E-CRE-IMPUTACION-INVALIDA",
                "El componente de imputación debe ser MORA, INTERES o CAPITAL."),
        };

    private static ProductoCreditoDto ProyectarDto(
        ProductoCredito producto,
        SegmentoCredito? segmento,
        DateOnly fechaReferencia,
        IReadOnlyDictionary<Guid, string> codigosCanales)
    {
        var evalDto = producto.EvaluacionRiesgo is { } eval
            ? new EvaluacionRiesgoProductoDto(
                eval.EvaluacionRiesgoId,
                eval.ProductoId,
                eval.RiesgosIdentificados,
                eval.NivelComoTexto(),
                eval.Controles,
                eval.Fecha,
                eval.ResolucionId)
            : null;

        var perfilesDto = producto.PerfilesSujeto
            .Select(static p => new PerfilSujetoCreditoDto(
                p.PerfilSujetoId,
                p.EdadMin,
                p.EdadMax,
                p.Actividades,
                p.Genero,
                p.IngresoMinimo.Centavos))
            .ToArray();

        var ordenesDto = producto.OrdenesImputacion
            .GroupBy(static o => o.CanalId)
            .Select(g => new OrdenImputacionCanalDto(
                g.Key,
                codigosCanales.GetValueOrDefault(g.Key, string.Empty),
                [.. g.OrderBy(static x => x.Orden).Select(static x => new PosicionImputacionDto(
                    x.ProductoId,
                    x.CanalId,
                    x.Componente switch
                    {
                        ComponentePago.Mora => "MORA",
                        ComponentePago.Interes => "INTERES",
                        ComponentePago.Capital => "CAPITAL",
                        _ => string.Empty,
                    },
                    x.Orden))]))
            .ToArray();

        var requisitosDto = producto.RequisitosDocumentales
            .Select(static r => new RequisitoDocumentalProductoDto(
                r.RequisitoDocumentalId,
                r.Documento,
                r.Obligatorio,
                r.AplicaGarante))
            .ToArray();

        var tasaMaximaVigente = segmento?.TasaMaximaVigente(fechaReferencia)?.Millonesimas ?? 0L;

        return new ProductoCreditoDto(
            producto.ProductoId,
            producto.Codigo,
            producto.Nombre,
            producto.EstadoComoTexto(),
            producto.SegmentoId,
            segmento?.Codigo ?? string.Empty,
            segmento?.Nombre ?? string.Empty,
            producto.MetodoComoTexto(),
            producto.TasaNominalAnual.Millonesimas,
            tasaMaximaVigente,
            producto.MontoMinimo.Centavos,
            producto.MontoMaximo.Centavos,
            producto.PlazoMaxMeses,
            producto.PctEncaje.Millonesimas,
            producto.GarantesRequeridos,
            producto.ResolucionId,
            producto.EvaluacionRiesgoId,
            producto.VigenteDesde,
            producto.VigenteHasta,
            evalDto,
            perfilesDto,
            ordenesDto,
            requisitosDto);
    }

    private sealed class EstrategiaDefinirProductoCredito(
        ServicioDefinirProductoDeCredito servicio,
        DefinirProductoCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ProductoCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "DEFINIR_PRODUCTO_CREDITO";
        public string EntidadTabla => TablaProducto;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ProductoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarDefinirAsync(transaccion, comando, ct);
    }

    private sealed class EstrategiaActivarProductoCredito(
        ServicioDefinirProductoDeCredito servicio,
        ActivarProductoCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ProductoCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "ACTIVAR_PRODUCTO_CREDITO";
        public string EntidadTabla => TablaProducto;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ProductoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarActivarAsync(transaccion, comando, ct);
    }

    private sealed class EstrategiaSuspenderProductoCredito(
        ServicioDefinirProductoDeCredito servicio,
        SuspenderProductoCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ProductoCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "SUSPENDER_PRODUCTO_CREDITO";
        public string EntidadTabla => TablaProducto;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ProductoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarSuspenderAsync(transaccion, comando, ct);
    }

    private sealed class EstrategiaRetirarProductoCredito(
        ServicioDefinirProductoDeCredito servicio,
        RetirarProductoCreditoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ProductoCreditoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "RETIRAR_PRODUCTO_CREDITO";
        public string EntidadTabla => TablaProducto;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ProductoCreditoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRetirarAsync(transaccion, comando, ct);
    }
}
