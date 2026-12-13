using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Ahorro;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Aplicacion.Regulacion;

/// <summary>Datos de entrada para registrar la evaluación previa de riesgos PLA/FT del producto.</summary>
public sealed record EvaluacionRiesgoEntrada(
    string RiesgosIdentificados,
    string NivelRiesgo,
    string Controles,
    DateOnly Fecha,
    Guid? ResolucionId = null);

/// <summary>Comando transaccional para definir el producto de ahorro a la vista.</summary>
public sealed record DefinirProductoAhorroComando(
    Guid ComandoId,
    string Codigo,
    string Nombre,
    long MontoMinimoAperturaCentavos,
    long SaldoMinimoCentavos,
    bool Retirable,
    string? CodigoModalidad,
    long? AportePeriodicoCentavos,
    string? Periodicidad,
    long TasaNominalAnualMillonesimas,
    DateOnly VigenteDesde,
    Guid ResolucionId,
    EvaluacionRiesgoEntrada? EvaluacionRiesgo,
    bool ActivarAlDefinir);

/// <summary>Comando para activar o reactivar un producto de ahorro.</summary>
public sealed record ActivarProductoAhorroComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId,
    EvaluacionRiesgoEntrada? EvaluacionRiesgo = null);

/// <summary>Comando para suspender un producto de ahorro activo.</summary>
public sealed record SuspenderProductoAhorroComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId);

/// <summary>Comando para retirar definitivamente un producto de ahorro.</summary>
public sealed record RetirarProductoAhorroComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid ResolucionId,
    DateOnly? VigenteHasta = null);

public sealed record PublicarCondicionesAhorroComando(
    Guid ComandoId,
    Guid ProductoId,
    Guid VersionEsperadaId,
    Guid ResolucionId,
    long SaldoMinimoCentavos,
    bool Retirable,
    long? AportePeriodicoCentavos,
    string? Periodicidad,
    long TasaNominalAnualMillonesimas);

/// <summary>Comando para fijar una nueva versión de tasa pasiva nominal anual.</summary>
public sealed record FijarTasaAhorroComando(
    Guid ComandoId,
    Guid ProductoId,
    long TasaNominalAnualMillonesimas,
    DateOnly VigenteDesde,
    Guid ResolucionId);

/// <summary>Proyección libre de dominio de <see cref="EvaluacionRiesgoProducto"/>.</summary>
public sealed record EvaluacionRiesgoProductoDto(
    Guid EvaluacionRiesgoId,
    Guid ProductoId,
    string RiesgosIdentificados,
    string NivelRiesgo,
    string Controles,
    DateOnly Fecha,
    Guid? ResolucionId);

/// <summary>Proyección libre de dominio de <see cref="TasaAhorro"/>.</summary>
public sealed record TasaAhorroDto(
    Guid TasaId,
    Guid VersionProductoId,
    long TasaNominalAnualMillonesimas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    Guid? ResolucionId);

/// <summary>Proyección libre de dominio de <see cref="CondicionesAhorro"/>.</summary>
public sealed record CondicionesAhorroDto(
    Guid VersionProductoId,
    Guid ProductoId,
    string Codigo,
    bool Activo,
    bool Retirable,
    long? AportePeriodicoCentavos,
    string? Periodicidad,
    Guid? ResolucionId,
    long SaldoMinimoCentavos,
    IReadOnlyList<TasaAhorroDto> Tasas);

/// <summary>Proyección libre de dominio de <see cref="ProductoFinanciero"/> de ahorro.</summary>
public sealed record ProductoAhorroDto(
    Guid ProductoId,
    string Tipo,
    string Codigo,
    string Nombre,
    string Estado,
    long MontoMinimoAperturaCentavos,
    Guid? ResolucionId,
    Guid? EvaluacionRiesgoId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    EvaluacionRiesgoProductoDto? EvaluacionRiesgo,
    CondicionesAhorroDto? Condiciones);

/// <summary>Envoltorio desacoplado de dominio para el adaptador gRPC de D12.</summary>
public sealed record RespuestaServicioNormas<T>(
    bool Exitoso,
    T? Valor,
    string? CodigoError,
    string? MensajeError,
    bool EsTecnico);

/// <summary>Puerto de persistencia para <see cref="ProductoFinanciero"/> y su evaluación de riesgo.</summary>
public interface IProductoFinancieroRepositorio
{
    /// <summary>
    /// Valida formalmente que la resolución pertenezca a un órgano competente (<c>GOBIERNO</c> o <c>DIRECTIVO</c>),
    /// en sesión no informativa con cuórum estructural acreditado (<c>SEPS-2025-0148</c> Arts. 30 y 31),
    /// mayoría favorable o empate dirimido por la presidencia con evidencia D4 en <c>aud_comando_procesado</c>
    /// (Art. 35), y materia <c>REGLAMENTO</c> o <c>TASAS</c>.
    /// </summary>
    Task<bool> EsResolucionDeOrganoCompetente(ITransaccionUnidadDeTrabajo tx, Guid resolucionId, CancellationToken ct);
    Task<DateOnly?> ObtenerFechaOperativaAbierta(ITransaccionUnidadDeTrabajo tx, CancellationToken ct);
    Task<ProductoFinanciero?> ObtenerPorId(ITransaccionUnidadDeTrabajo tx, Guid productoId, CancellationToken ct);
    Task<IReadOnlyList<ProductoFinanciero>> ListarAhorro(ITransaccionUnidadDeTrabajo tx, bool soloActivos, CancellationToken ct);
    Task Insertar(ITransaccionUnidadDeTrabajo tx, ProductoFinanciero producto, CancellationToken ct);
    Task InsertarEvaluacionRiesgo(ITransaccionUnidadDeTrabajo tx, EvaluacionRiesgoProducto evaluacion, CancellationToken ct);
    Task AsignarEvaluacionRiesgo(ITransaccionUnidadDeTrabajo tx, Guid productoId, Guid evaluacionRiesgoId, CancellationToken ct);
    Task ActualizarEstado(ITransaccionUnidadDeTrabajo tx, ProductoFinanciero producto, CancellationToken ct);
}

/// <summary>Puerto de persistencia para <see cref="CondicionesAhorro"/> y <see cref="TasaAhorro"/>.</summary>
public interface ICondicionesAhorroRepositorio
{
    Task<CondicionesAhorro?> ObtenerPorProductoId(ITransaccionUnidadDeTrabajo tx, Guid productoId, CancellationToken ct);
    Task Insertar(ITransaccionUnidadDeTrabajo tx, CondicionesAhorro condiciones, CancellationToken ct);
    Task ActualizarActivo(ITransaccionUnidadDeTrabajo tx, Guid versionProductoId, bool activo, Guid? resolucionId, CancellationToken ct);
    Task CerrarTasaVigente(ITransaccionUnidadDeTrabajo tx, Guid tasaId, DateOnly vigenteHasta, CancellationToken ct);
    Task InsertarTasa(ITransaccionUnidadDeTrabajo tx, TasaAhorro tasa, CancellationToken ct);
}

/// <summary>
/// Orquestador de Definir producto de ahorro: ciclo de vida
/// validación de órgano competente (Asamblea u Órgano directivo, SEPS-2025-0148 Arts. 30, 31 y 35),
/// evaluación previa de riesgos, versiones contratables por producto e idempotencia.
/// </summary>
/// <remarks>
/// Bajo (la persona decide), este servicio valida los requisitos formales y trazables de la
/// resolución en D4 Gobernanza (órgano competente, sesión no informativa, cuórum estructural, mayoría o voto
/// dirimente presidencial documentado y materia <c>REGLAMENTO</c>/<c>TASAS</c>) y persiste el <c>ResolucionId</c>
/// elegido en <c>cmp_producto_financiero</c>, <c>aud_comando_procesado</c> (<c>resultado_json</c>) y la cadena
/// inmutable <c>aud_bitacora_auditoria</c>. La verificación material de que el texto sustantivo de dicha
/// resolución corresponde al producto y acto específico (alta, suspensión, retiro o tasa) permanece bajo
/// responsabilidad humana del Representante Legal, quien completa esa confirmación seleccionando expresamente
/// la resolución desde D4 Gobernanza en <c>PantallaNormativa</c>, sin agregar columnas al esquema ni analizar
/// texto libre.
/// </remarks>
public sealed class ServicioDefinirProductoDeAhorro(
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IProductoFinancieroRepositorio productos,
    ICondicionesAhorroRepositorio versiones,
    ITraductorErrores traductorErrores)
{
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoDefinirProductoDeAhorro = "d12.definir_producto_de_ahorro";

    private const string TablaProducto = "cmp_producto_financiero";
    private const string TablaTasa = "aho_tasa_ahorro";

    public async Task<RespuestaServicioNormas<ProductoAhorroDto>> DefinirProductoAhorroParaServicio(
        DefinirProductoAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await DefinirProductoAhorro(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<ProductoAhorroDto>> ActivarProductoAhorroParaServicio(
        ActivarProductoAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ActivarProductoAhorro(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<ProductoAhorroDto>> SuspenderParaServicio(
        SuspenderProductoAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await Suspender(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<ProductoAhorroDto>> RetirarProductoParaServicio(
        RetirarProductoAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await RetirarProducto(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<ProductoAhorroDto>> PublicarCondicionesParaServicio(
        PublicarCondicionesAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await PublicarCondiciones(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<TasaAhorroDto>> FijarTasaAhorroParaServicio(
        FijarTasaAhorroComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await FijarTasaAhorro(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaServicioNormas<IReadOnlyList<ProductoAhorroDto>>> ConsultarProductosAhorroParaServicio(
        bool soloActivos = false,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ConsultarProductosAhorro(soloActivos, ct).ConfigureAwait(false));

    /// <summary>Define el producto de ahorro a la vista, sus condiciones y tasa inicial.</summary>
    public async Task<Resultado<ProductoAhorroDto>> DefinirProductoAhorro(
        DefinirProductoAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        var huella = CalcularHuellaDefinir(comando);
        return await EjecutarConIdempotencia(
            comando.ComandoId,
            "DefinirProductoAhorro",
            TablaProducto,
            huella,
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La definición del producto requiere una resolución aprobada con cuórum y materia REGLAMENTO o TASAS de Asamblea u Órgano directivo en sesión no informativa.");
                }

                if (comando.EvaluacionRiesgo?.ResolucionId is { } evalResId &&
                    !await productos.EsResolucionDeOrganoCompetente(tx, evalResId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La resolución vinculada a la evaluación de riesgo debe corresponder a un órgano competente con cuórum, mayoría favorable y materia REGLAMENTO o TASAS.");
                }

                var productoId = Guid.CreateVersion7();
                var productoResultado = ProductoFinanciero.CrearAhorro(
                    productoId,
                    comando.Codigo,
                    comando.Nombre,
                    Dinero.DeCentavos(comando.MontoMinimoAperturaCentavos),
                    comando.VigenteDesde,
                    comando.ResolucionId);
                if (productoResultado.EsFallo)
                {
                    return productoResultado.Error;
                }

                var producto = productoResultado.Valor;
                var versionProductoId = Guid.CreateVersion7();
                var condicionesResultado = CondicionesAhorro.Crear(
                    versionProductoId,
                    productoId,
                    comando.CodigoModalidad ?? CondicionesAhorro.CodigoVistaPorDefecto,
                    activo: comando.ActivarAlDefinir,
                    retirable: comando.Retirable,
                    saldoMinimo: Dinero.DeCentavos(comando.SaldoMinimoCentavos),
                    aportePeriodico: comando.AportePeriodicoCentavos is { } aporte ? Dinero.DeCentavos(aporte) : null,
                    periodicidad: comando.Periodicidad,
                    resolucionId: comando.ResolucionId);
                if (condicionesResultado.EsFallo)
                {
                    return condicionesResultado.Error;
                }

                var condiciones = condicionesResultado.Valor;
                var fijacionTasa = condiciones.FijarTasa(
                    Guid.CreateVersion7(),
                    Tasa.DeMillonesimas(comando.TasaNominalAnualMillonesimas),
                    comando.VigenteDesde,
                    comando.ResolucionId);
                if (fijacionTasa.EsFallo)
                {
                    return fijacionTasa.Error;
                }

                EvaluacionRiesgoProducto? evaluacion = null;
                if (comando.EvaluacionRiesgo is { } entradaRiesgo)
                {
                    var evalResultado = EvaluacionRiesgoProducto.Crear(
                        Guid.CreateVersion7(),
                        productoId,
                        entradaRiesgo.RiesgosIdentificados,
                        entradaRiesgo.NivelRiesgo,
                        entradaRiesgo.Controles,
                        entradaRiesgo.Fecha,
                        entradaRiesgo.ResolucionId ?? comando.ResolucionId);
                    if (evalResultado.EsFallo)
                    {
                        return evalResultado.Error;
                    }

                    evaluacion = evalResultado.Valor;
                    var asociacion = producto.AsociarEvaluacionRiesgo(evaluacion);
                    if (asociacion.EsFallo)
                    {
                        return asociacion.Error;
                    }
                }

                if (comando.ActivarAlDefinir)
                {
                    var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, token).ConfigureAwait(false);
                    if (fechaOperativa is null)
                    {
                        return Error.Funcional(CodigosError.Reg013,
                            "No existe una fecha operativa abierta para activar el producto de ahorro.");
                    }

                var activacion = producto.Activar(fechaOperativa.Value, comando.ResolucionId);
                    if (activacion.EsFallo)
                    {
                        return activacion.Error;
                    }

                    if (condiciones.TasaVigente(fechaOperativa.Value) is null)
                    {
                        return Error.Funcional("E-AHO-TASA-NO-VIGENTE",
                            "El producto debe tener una tasa pasiva vigente en la fecha operativa abierta antes de activarse.");
                    }
                }

                await productos.Insertar(tx, producto, token).ConfigureAwait(false);
                if (evaluacion is not null)
                {
                    await productos.InsertarEvaluacionRiesgo(tx, evaluacion, token).ConfigureAwait(false);
                    if (comando.ActivarAlDefinir)
                    {
                        await productos.ActualizarEstado(tx, producto, token).ConfigureAwait(false);
                    }
                    else
                    {
                        await productos.AsignarEvaluacionRiesgo(tx, producto.ProductoId, evaluacion.EvaluacionRiesgoId, token).ConfigureAwait(false);
                    }
                }

                await versiones.Insertar(tx, condiciones, token).ConfigureAwait(false);
                await versiones.InsertarTasa(tx, fijacionTasa.Valor.NuevaTasa, token).ConfigureAwait(false);

                return Resultado<(string, ProductoAhorroDto)>.Exito((producto.ProductoId.ToString("D"), Mapear(producto, condiciones)));
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>Activa o reactiva un producto de ahorro existente.</summary>
    public async Task<Resultado<ProductoAhorroDto>> ActivarProductoAhorro(
        ActivarProductoAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        var huella = CalcularHuellaActivar(comando);
        return await EjecutarConIdempotencia(
            comando.ComandoId,
            "ActivarProductoAhorro",
            TablaProducto,
            huella,
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La activación del producto requiere una resolución aprobada con cuórum y materia REGLAMENTO o TASAS de Asamblea u Órgano directivo en sesión no informativa.");
                }

                var producto = await productos.ObtenerPorId(tx, comando.ProductoId, token).ConfigureAwait(false);
                if (producto is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "No existe el producto de ahorro indicado.");
                }

                var condiciones = await versiones.ObtenerPorProductoId(tx, producto.ProductoId, token).ConfigureAwait(false);
                if (condiciones is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "El producto no tiene una versión de ahorro configurada.");
                }

                if (comando.EvaluacionRiesgo is not null && producto.EvaluacionRiesgoId is not null)
                {
                    return Error.Funcional(
                        "E-AHO-EVALUACION-EXISTENTE",
                        "El producto ya posee una evaluación de riesgo registrada; no se admite reemplazarla al reactivar.");
                }

                EvaluacionRiesgoProducto? nuevaEvaluacion = null;
                if (comando.EvaluacionRiesgo is { } entradaRiesgo)
                {
                    if (entradaRiesgo.ResolucionId is { } evalResId &&
                        !await productos.EsResolucionDeOrganoCompetente(tx, evalResId, token).ConfigureAwait(false))
                    {
                        return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                            "La resolución de la evaluación de riesgo debe corresponder a un órgano competente con cuórum, mayoría favorable y materia REGLAMENTO o TASAS.");
                    }

                    var evalResultado = EvaluacionRiesgoProducto.Crear(
                        Guid.CreateVersion7(),
                        producto.ProductoId,
                        entradaRiesgo.RiesgosIdentificados,
                        entradaRiesgo.NivelRiesgo,
                        entradaRiesgo.Controles,
                        entradaRiesgo.Fecha,
                        entradaRiesgo.ResolucionId ?? comando.ResolucionId);
                    if (evalResultado.EsFallo)
                    {
                        return evalResultado.Error;
                    }

                    nuevaEvaluacion = evalResultado.Valor;
                    var asociacion = producto.AsociarEvaluacionRiesgo(nuevaEvaluacion);
                    if (asociacion.EsFallo)
                    {
                        return asociacion.Error;
                    }
                }

                var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, token).ConfigureAwait(false);
                if (fechaOperativa is null)
                {
                    return Error.Funcional(CodigosError.Reg013,
                        "No existe una fecha operativa abierta para activar el producto de ahorro.");
                }

                var activacion = producto.Activar(fechaOperativa.Value, comando.ResolucionId);
                if (activacion.EsFallo)
                {
                    return activacion.Error;
                }

                if (condiciones.TasaVigente(fechaOperativa.Value) is null)
                {
                    return Error.Funcional("E-AHO-TASA-NO-VIGENTE",
                        "El producto debe tener una tasa pasiva vigente en la fecha operativa abierta antes de activarse.");
                }

                condiciones.ActualizarEstadoActivo(true, comando.ResolucionId);
                if (nuevaEvaluacion is not null)
                {
                    await productos.InsertarEvaluacionRiesgo(tx, nuevaEvaluacion, token).ConfigureAwait(false);
                }

                await productos.ActualizarEstado(tx, producto, token).ConfigureAwait(false);
                await versiones.ActualizarActivo(tx, condiciones.VersionProductoId, true, comando.ResolucionId, token).ConfigureAwait(false);

                return Resultado<(string, ProductoAhorroDto)>.Exito((producto.ProductoId.ToString("D"), Mapear(producto, condiciones)));
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Suspende un producto de ahorro activo por resolución expresa del órgano competente.
    /// Registra el <c>ResolucionId</c> seleccionado por el Representante Legal en <c>cmp_producto_financiero</c>,
    /// <c>aho_version_producto</c>, <c>aud_comando_procesado</c> y <c>aud_bitacora_auditoria</c>; la correspondencia
    /// material del texto de la resolución con la suspensión se confirma por el actor desde D4 Gobernanza en
    /// <c>PantallaNormativa</c>.
    /// </summary>
    public async Task<Resultado<ProductoAhorroDto>> Suspender(
        SuspenderProductoAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        var huella = CalcularSha256Hex(FormattableString.Invariant($"SUSPENDER|{comando.ProductoId:D}|{comando.ResolucionId:D}"));
        return await EjecutarConIdempotencia(
            comando.ComandoId,
            "SuspenderProductoAhorro",
            TablaProducto,
            huella,
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La suspensión del producto requiere una resolución aprobada con cuórum y materia REGLAMENTO o TASAS de Asamblea u Órgano directivo en sesión no informativa.");
                }

                var producto = await productos.ObtenerPorId(tx, comando.ProductoId, token).ConfigureAwait(false);
                if (producto is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "No existe el producto de ahorro indicado.");
                }

                var condiciones = await versiones.ObtenerPorProductoId(tx, producto.ProductoId, token).ConfigureAwait(false);
                if (condiciones is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "El producto no tiene una versión de ahorro configurada.");
                }

                var suspension = producto.Suspender(comando.ResolucionId);
                if (suspension.EsFallo)
                {
                    return suspension.Error;
                }

                condiciones.ActualizarEstadoActivo(false, comando.ResolucionId);
                await productos.ActualizarEstado(tx, producto, token).ConfigureAwait(false);
                await versiones.ActualizarActivo(tx, condiciones.VersionProductoId, false, comando.ResolucionId, token).ConfigureAwait(false);

                return Resultado<(string, ProductoAhorroDto)>.Exito((producto.ProductoId.ToString("D"), Mapear(producto, condiciones)));
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Retira definitivamente un producto de ahorro activo o suspendido cerrando su vigencia.
    /// Registra el <c>ResolucionId</c> seleccionado por el Representante Legal en <c>cmp_producto_financiero</c>,
    /// <c>aho_version_producto</c>, <c>aud_comando_procesado</c> y <c>aud_bitacora_auditoria</c>; la correspondencia
    /// material del texto de la resolución con el retiro definitivo se confirma por el actor desde D4 Gobernanza en
    /// <c>PantallaNormativa</c>.
    /// </summary>
    public async Task<Resultado<ProductoAhorroDto>> RetirarProducto(
        RetirarProductoAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        var huella = CalcularSha256Hex(FormattableString.Invariant(
            $"RETIRAR|{comando.ProductoId:D}|{comando.ResolucionId:D}|{comando.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty}"));

        return await EjecutarConIdempotencia(
            comando.ComandoId,
            "RetirarProductoAhorro",
            TablaProducto,
            huella,
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "El retiro del producto requiere una resolución aprobada con cuórum y materia REGLAMENTO o TASAS de Asamblea u Órgano directivo en sesión no informativa.");
                }

                var producto = await productos.ObtenerPorId(tx, comando.ProductoId, token).ConfigureAwait(false);
                if (producto is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "No existe el producto de ahorro indicado.");
                }

                var condiciones = await versiones.ObtenerPorProductoId(tx, producto.ProductoId, token).ConfigureAwait(false);
                if (condiciones is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "El producto no tiene una versión de ahorro configurada.");
                }

                var fechaOperativa = await productos.ObtenerFechaOperativaAbierta(tx, token).ConfigureAwait(false);
                if (fechaOperativa is null)
                {
                    return Error.Funcional(CodigosError.Reg013,
                        "No existe una fecha operativa abierta para retirar el producto de ahorro.");
                }

                var fechaRetiro = comando.VigenteHasta
                    ?? (fechaOperativa.Value >= producto.VigenteDesde ? fechaOperativa.Value : producto.VigenteDesde);
                var retiro = producto.Retirar(comando.ResolucionId, fechaRetiro, fechaOperativa.Value);
                if (retiro.EsFallo)
                {
                    return retiro.Error;
                }

                condiciones.ActualizarEstadoActivo(false, comando.ResolucionId);
                await productos.ActualizarEstado(tx, producto, token).ConfigureAwait(false);
                await versiones.ActualizarActivo(tx, condiciones.VersionProductoId, false, comando.ResolucionId, token).ConfigureAwait(false);

                return Resultado<(string, ProductoAhorroDto)>.Exito((producto.ProductoId.ToString("D"), Mapear(producto, condiciones)));
            },
            ct).ConfigureAwait(false);
    }

    public async Task<Resultado<ProductoAhorroDto>> PublicarCondiciones(
        PublicarCondicionesAhorroComando comando, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        return await EjecutarConIdempotencia(
            comando.ComandoId, "PublicarCondicionesAhorro", "aho_version_producto",
            CalcularSha256Hex(JsonSerializer.Serialize(comando)),
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La publicación de condiciones requiere una resolución aprobada del órgano competente.");
                }

                var fecha = await productos.ObtenerFechaOperativaAbierta(tx, token).ConfigureAwait(false);
                if (fecha is null)
                {
                    return Error.Funcional(CodigosError.Reg013, "Abra una fecha operativa para publicar las condiciones.");
                }

                var producto = await productos.ObtenerPorId(tx, comando.ProductoId, token).ConfigureAwait(false);
                var anterior = await versiones.ObtenerPorProductoId(tx, comando.ProductoId, token).ConfigureAwait(false);
                if (producto is not { Tipo: TipoProductoFinanciero.Ahorro, Estado: EstadoProductoFinanciero.Activo }
                    || anterior is not { Activo: true } || anterior.VersionProductoId != comando.VersionEsperadaId)
                {
                    return Error.Funcional("E-AHO-VERSION-OBSOLETA",
                        "La versión indicada ya no está en oferta. Actualice el producto antes de publicar.");
                }

                var resultado = CondicionesAhorro.Crear(Guid.CreateVersion7(), producto.ProductoId, anterior.Codigo,
                    true, comando.Retirable, Dinero.DeCentavos(comando.SaldoMinimoCentavos),
                    comando.AportePeriodicoCentavos is { } aporte ? Dinero.DeCentavos(aporte) : null,
                    comando.Periodicidad, comando.ResolucionId);
                if (resultado.EsFallo)
                {
                    return resultado.Error;
                }

                var nueva = resultado.Valor;
                var tasa = nueva.FijarTasa(Guid.CreateVersion7(), Tasa.DeMillonesimas(comando.TasaNominalAnualMillonesimas),
                    fecha.Value, comando.ResolucionId);
                if (tasa.EsFallo)
                {
                    return tasa.Error;
                }

                await versiones.ActualizarActivo(tx, anterior.VersionProductoId, false, null, token).ConfigureAwait(false);
                await versiones.Insertar(tx, nueva, token).ConfigureAwait(false);
                await versiones.InsertarTasa(tx, tasa.Valor.NuevaTasa, token).ConfigureAwait(false);
                return Resultado<(string, ProductoAhorroDto)>.Exito((nueva.VersionProductoId.ToString("D"), Mapear(producto, nueva)));
            }, ct).ConfigureAwait(false);
    }

    /// <summary>Fija una nueva versión de tasa pasiva nominal anual sin solapamientos.</summary>
    public async Task<Resultado<TasaAhorroDto>> FijarTasaAhorro(
        FijarTasaAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { } fallo)
        {
            return fallo;
        }

        var huella = CalcularSha256Hex(FormattableString.Invariant(
            $"TASA|{comando.ProductoId:D}|{comando.TasaNominalAnualMillonesimas}|{comando.VigenteDesde:yyyy-MM-dd}|{comando.ResolucionId:D}"));

        return await EjecutarConIdempotencia(
            comando.ComandoId,
            "FijarTasaAhorro",
            TablaTasa,
            huella,
            async (tx, token) =>
            {
                if (!await productos.EsResolucionDeOrganoCompetente(tx, comando.ResolucionId, token).ConfigureAwait(false))
                {
                    return Error.Funcional("E-GOB-RESOLUCION-COMPETENTE",
                        "La fijación de tasa requiere una resolución aprobada con cuórum y materia REGLAMENTO o TASAS de Asamblea u Órgano directivo en sesión no informativa.");
                }

                var producto = await productos.ObtenerPorId(tx, comando.ProductoId, token).ConfigureAwait(false);
                if (producto is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "No existe el producto de ahorro indicado.");
                }

                if (producto.Estado == EstadoProductoFinanciero.Retirado)
                {
                    return Error.Funcional(CodigosError.Cmp001, "No se puede fijar tasa en un producto retirado.");
                }

                var condiciones = await versiones.ObtenerPorProductoId(tx, producto.ProductoId, token).ConfigureAwait(false);
                if (condiciones is null)
                {
                    return Error.Funcional("E-AHO-NO-ENCONTRADO", "El producto no tiene una versión de ahorro configurada.");
                }

                var fijacion = condiciones.FijarTasa(
                    Guid.CreateVersion7(),
                    Tasa.DeMillonesimas(comando.TasaNominalAnualMillonesimas),
                    comando.VigenteDesde,
                    comando.ResolucionId);
                if (fijacion.EsFallo)
                {
                    return fijacion.Error;
                }

                if (fijacion.Valor.TasaAnteriorCerrada is { } anterior && anterior.VigenteHasta is { } fechaCierre)
                {
                    await versiones.CerrarTasaVigente(tx, anterior.TasaId, fechaCierre, token).ConfigureAwait(false);
                }

                await versiones.InsertarTasa(tx, fijacion.Valor.NuevaTasa, token).ConfigureAwait(false);
                var dto = MapearTasa(fijacion.Valor.NuevaTasa);
                return Resultado<(string, TasaAhorroDto)>.Exito((dto.TasaId.ToString("D"), dto));
            },
            ct).ConfigureAwait(false);
    }

    /// <summary>Consulta los productos de ahorro registrados con sus condiciones, tasas y evaluación de riesgo.</summary>
    public async Task<Resultado<IReadOnlyList<ProductoAhorroDto>>> ConsultarProductosAhorro(
        bool soloActivos = false,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId ||
            !sesion.Roles.Contains(RolPermitido, StringComparer.Ordinal))
        {
            return Error.Funcional("E-SEG-PERMISO",
                "Solo una persona autenticada con el rol Representante Legal puede consultar productos de ahorro.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var lista = await productos.ListarAhorro(tx, soloActivos, ct).ConfigureAwait(false);
            var resultado = new List<ProductoAhorroDto>(lista.Count);
            foreach (var producto in lista)
            {
                var condiciones = await versiones.ObtenerPorProductoId(tx, producto.ProductoId, ct).ConfigureAwait(false);
                resultado.Add(Mapear(producto, condiciones));
            }

            await tx.Deshacer(ct).ConfigureAwait(false);
            return resultado;
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return traductorErrores.Traducir(excepcion);
        }
    }

    private Error? ValidarComandoYSesion(Guid comandoId)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is null ||
            !sesion.Roles.Contains(RolPermitido, StringComparer.Ordinal))
        {
            return Error.Funcional("E-SEG-PERMISO",
                "Solo una persona autenticada con el rol Representante Legal puede definir o modificar productos de ahorro.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "Ingrese un identificador de comando UUIDv7 válido.");
        }

        return null;
    }

    private async Task<Resultado> VerificarAutorizacionAsync(ITransaccionUnidadDeTrabajo tx, Guid actorId, CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolPermitido, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoDefinirProductoDeAhorro, StringComparer.Ordinal))
        {
            return Error.Funcional("E-SEG-PERMISO",
                "Se requieren el rol Representante Legal y el permiso para definir productos de ahorro.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<TDto>> EjecutarConIdempotencia<TDto>(
        Guid comandoId,
        string operacion,
        string tabla,
        string huella,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<(string RegistroId, TDto Respuesta)>>> accion,
        CancellationToken ct)
    {
        var actorId = sesion.UsuarioId!.Value;
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comandoId, operacion, tabla, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var guardado = existente.Como<RegistroIdempotencia<TDto>>();
                return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                    ? guardado.Respuesta
                    : Error.Funcional("E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador de comando ya fue utilizado con parámetros distintos.");
            }

            var resultado = await accion(tx, ct).ConfigureAwait(false);
            if (resultado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return resultado.Error;
            }

            var registro = new RegistroIdempotencia<TDto>(huella, resultado.Valor.Respuesta);
            var confirmado = await tx.Confirmar(comandoId, operacion, tabla, resultado.Valor.RegistroId, registro, ct)
                .ConfigureAwait(false);
            if (confirmado.EsFallo)
            {
                return confirmado.Error;
            }

            return string.Equals(confirmado.Valor.Huella, huella, StringComparison.Ordinal)
                ? confirmado.Valor.Respuesta
                : Error.Funcional("E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador de comando ya fue utilizado con parámetros distintos.");
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return traductorErrores.Traducir(excepcion);
        }
    }

    private static string CalcularHuellaDefinir(DefinirProductoAhorroComando c)
    {
        var canonico = new
        {
            Codigo = (c.Codigo ?? string.Empty).Trim().ToUpperInvariant(),
            Nombre = (c.Nombre ?? string.Empty).Trim(),
            c.MontoMinimoAperturaCentavos,
            c.SaldoMinimoCentavos,
            c.Retirable,
            CodigoModalidad = string.IsNullOrWhiteSpace(c.CodigoModalidad)
                ? CondicionesAhorro.CodigoVistaPorDefecto
                : c.CodigoModalidad.Trim().ToUpperInvariant(),
            c.AportePeriodicoCentavos,
            Periodicidad = string.IsNullOrWhiteSpace(c.Periodicidad)
                ? null
                : c.Periodicidad.Trim().ToUpperInvariant(),
            c.TasaNominalAnualMillonesimas,
            VigenteDesde = c.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            c.ResolucionId,
            Evaluacion = c.EvaluacionRiesgo is null
                ? null
                : new
                {
                    Riesgos = (c.EvaluacionRiesgo.RiesgosIdentificados ?? string.Empty).Trim(),
                    Nivel = (c.EvaluacionRiesgo.NivelRiesgo ?? string.Empty).Trim().ToUpperInvariant(),
                    Controles = (c.EvaluacionRiesgo.Controles ?? string.Empty).Trim(),
                    Fecha = c.EvaluacionRiesgo.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    c.EvaluacionRiesgo.ResolucionId,
                },
            c.ActivarAlDefinir,
        };
        return CalcularSha256Hex(JsonSerializer.Serialize(canonico));
    }

    private static string CalcularHuellaActivar(ActivarProductoAhorroComando c)
    {
        var canonico = new
        {
            c.ProductoId,
            c.ResolucionId,
            Evaluacion = c.EvaluacionRiesgo is null
                ? null
                : new
                {
                    Riesgos = (c.EvaluacionRiesgo.RiesgosIdentificados ?? string.Empty).Trim(),
                    Nivel = (c.EvaluacionRiesgo.NivelRiesgo ?? string.Empty).Trim().ToUpperInvariant(),
                    Controles = (c.EvaluacionRiesgo.Controles ?? string.Empty).Trim(),
                    Fecha = c.EvaluacionRiesgo.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    c.EvaluacionRiesgo.ResolucionId,
                },
        };
        return CalcularSha256Hex(JsonSerializer.Serialize(canonico));
    }

    private static string CalcularSha256Hex(string contenido) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contenido)));

    private static ProductoAhorroDto Mapear(ProductoFinanciero producto, CondicionesAhorro? condiciones) => new(
        producto.ProductoId,
        producto.TipoComoTexto(),
        producto.Codigo,
        producto.Nombre,
        producto.EstadoComoTexto(),
        producto.MontoMinimoApertura.Centavos,
        producto.ResolucionId,
        producto.EvaluacionRiesgoId,
        producto.VigenteDesde,
        producto.VigenteHasta,
        producto.EvaluacionRiesgo is { } eval
            ? new EvaluacionRiesgoProductoDto(
                eval.EvaluacionRiesgoId,
                eval.ProductoId,
                eval.RiesgosIdentificados,
                eval.NivelComoTexto(),
                eval.Controles,
                eval.Fecha,
                eval.ResolucionId)
            : null,
        condiciones is null
            ? null
            : new CondicionesAhorroDto(
                condiciones.VersionProductoId,
                condiciones.ProductoId,
                condiciones.Codigo,
                condiciones.Activo,
                condiciones.Retirable,
                condiciones.AportePeriodico?.Centavos,
                condiciones.Periodicidad,
                condiciones.ResolucionId,
                condiciones.SaldoMinimo.Centavos,
                [.. condiciones.Tasas.Select(MapearTasa)]));

    private static TasaAhorroDto MapearTasa(TasaAhorro tasa) => new(
        tasa.TasaId,
        tasa.VersionProductoId,
        tasa.TasaNominalAnual.Millonesimas,
        tasa.VigenteDesde,
        tasa.VigenteHasta,
        tasa.ResolucionId);

    private static RespuestaServicioNormas<T> AplanarRespuesta<T>(Resultado<T> resultado) => resultado.EsExito
        ? new RespuestaServicioNormas<T>(true, resultado.Valor, null, null, false)
        : new RespuestaServicioNormas<T>(
            false,
            default,
            resultado.Error.Codigo,
            resultado.Error.Mensaje,
            resultado.Error.Tipo == TipoError.Tecnico);

    private sealed record RegistroIdempotencia<TDto>(string Huella, TDto Respuesta);
}
