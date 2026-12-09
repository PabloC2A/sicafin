using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Catalogos;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;

using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.D13;

/// <summary>Valor externo de entrada para cargar en un catálogo oficial (SCRUM-36).</summary>
public sealed record ValorCatalogoEntrada(
    string Codigo,
    string Descripcion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null);

/// <summary>Homologación de código interno a código del ente para cargar junto al catálogo.</summary>
public sealed record HomologacionCodigoEntrada(
    string ListaInterna,
    string ValorInterno,
    string CodigoExterno,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null);

/// <summary>Comando transaccional para cargar un catálogo externo, su ente si es nuevo y sus homologaciones (CA-1, CA-3, CA-4).</summary>
public sealed record CargarCatalogoComando(
    Guid ComandoId,
    string EnteCodigo,
    string EnteNombre,
    string Numero,
    string Nombre,
    string VersionFuente,
    DateOnly VigenteDesde,
    IReadOnlyList<ValorCatalogoEntrada> Valores,
    IReadOnlyList<HomologacionCodigoEntrada> Homologaciones,
    string? ListaVerificacion = null,
    string? ValorVerificacion = null,
    DateOnly? FechaVerificacion = null);

/// <summary>Datos para registrar un nivel de la jerarquía normativa (<c>reg_jerarquia_normativa</c>; Flujo 1a CA-2).</summary>
public sealed record DatosJerarquiaNormativaSolicitud(
    int Nivel,
    string Nombre,
    string Ejemplo);

/// <summary>Datos para registrar una política de retención documental (<c>aud_politica_retencion</c>; Flujo 1a CA-2).</summary>
public sealed record DatosPoliticaRetencionSolicitud(
    string TipoRegistro,
    string Soporte,
    string EventoInicio,
    int Anios,
    Guid ArticuloId);

/// <summary>Comando para registrar un nivel normativo o política de retención documental (Flujo 1a CA-2, CA-4).</summary>
public sealed record RegistrarTablaComando(
    Guid ComandoId,
    string TipoTabla,
    DatosJerarquiaNormativaSolicitud? Jerarquia = null,
    DatosPoliticaRetencionSolicitud? PoliticaRetencion = null);

/// <summary>Consulta de traducción de código interno al código del ente vigente a la fecha del hecho.</summary>
public sealed record TraducirCodigoConsulta(
    string ListaInterna,
    string ValorInterno,
    DateOnly FechaHecho,
    string? CatalogoNumero = null,
    string? EnteCodigo = null,
    Guid? CatalogoId = null);

/// <summary>Proyección libre de dominio de <see cref="EnteRegulador"/>.</summary>
public sealed record EnteReguladorDto(Guid EnteId, string Codigo, string Nombre);

/// <summary>Proyección libre de dominio de <see cref="ValorCatalogo"/>.</summary>
public sealed record ValorCatalogoDto(
    Guid ValorId,
    Guid CatalogoId,
    string Codigo,
    string Descripcion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Proyección libre de dominio de <see cref="HomologacionCodigo"/>.</summary>
public sealed record HomologacionCodigoDto(
    Guid HomologacionId,
    string ListaInterna,
    string ValorInterno,
    Guid ValorId,
    string CodigoExterno,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Proyección libre de dominio de <see cref="CatalogoExterno"/>.</summary>
public sealed record CatalogoExternoDto(
    Guid CatalogoId,
    Guid EnteId,
    string EnteCodigo,
    string EnteNombre,
    string Numero,
    string Nombre,
    string VersionFuente,
    DateOnly VigenteDesde,
    IReadOnlyList<ValorCatalogoDto> Valores,
    IReadOnlyList<HomologacionCodigoDto> Homologaciones);

/// <summary>Proyección libre de dominio de <see cref="JerarquiaNormativa"/>.</summary>
public sealed record JerarquiaNormativaDto(int Nivel, string Nombre, string Ejemplo);

/// <summary>Proyección libre de dominio de <see cref="PoliticaRetencion"/>.</summary>
public sealed record PoliticaRetencionDto(
    Guid PoliticaRetencionId,
    string TipoRegistro,
    string Soporte,
    string EventoInicio,
    int Anios,
    Guid ArticuloId);

/// <summary>Resultado consolidado de la carga de un catálogo externo.</summary>
public sealed record ResultadoCargaCatalogoDto(
    bool EnteRegistrado,
    CatalogoExternoDto Catalogo,
    string? CodigoVerificado);

/// <summary>Resultado consolidado del registro de tabla normativa o de retención (Flujo 1a CA-2).</summary>
public sealed record ResultadoTablaReferenciaDto(
    string TipoTabla,
    JerarquiaNormativaDto? Jerarquia,
    PoliticaRetencionDto? PoliticaRetencion);

/// <summary>Resultado de traducción de código interno al código del ente en la fecha del hecho.</summary>
public sealed record ResultadoTraduccionCodigoDto(
    bool Encontrado,
    Guid? CatalogoId,
    string? CatalogoNumero,
    Guid? ValorId,
    string? CodigoExterno,
    string? Descripcion);

/// <summary>Listado consolidado de entes, catálogos externos y tablas de referencia.</summary>
public sealed record ListadoCatalogosExternosDto(
    IReadOnlyList<EnteReguladorDto> Entes,
    IReadOnlyList<CatalogoExternoDto> Catalogos,
    IReadOnlyList<JerarquiaNormativaDto> Jerarquias,
    IReadOnlyList<PoliticaRetencionDto> PoliticasRetencion);

/// <summary>Respuesta libre de dominio para adaptadores de transporte de catálogos externos (ADR-034).</summary>
public sealed record RespuestaServicioCatalogos<T>(
    bool Exito,
    T? Datos,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Caso de uso <c>CU-D13.5 Mantener catálogos externos</c> (<c>SD-D13.5</c>, <c>SCRUM-36</c>):
/// carga catálogos oficiales de entes reguladores (SEPS, BCE, UAFE, etc.), homologaciones con vigencia,
/// tablas de jerarquía normativa / retención documental y traducción vigente a la fecha del hecho.
/// </summary>
public sealed class ServicioMantenerCatalogosExternos
{
    /// <summary>Permiso funcional asignado a la operación en la especificación de SCRUM-36.</summary>
    public const string PermisoMantenerCatalogosExternos = "d13.mantener_catalogos_externos";

    public const string TipoTablaJerarquia = "JERARQUIA_NORMATIVA";
    public const string TipoTablaPoliticaRetencion = "POLITICA_RETENCION";

    private const string OperacionCargarCatalogo = "D13.CargarCatalogoExterno";
    private const string OperacionRegistrarTabla = "D13.RegistrarTablaReferencia";

    private const string TablaCatalogo = "cmp_catalogo_externo";
    private const string TablaJerarquia = "reg_jerarquia_normativa";
    private const string TablaPoliticaRetencion = "aud_politica_retencion";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IEnteReguladorRepositorio _entes;
    private readonly ICatalogoExternoRepositorio _catalogos;
    private readonly IJerarquiaNormativaRepositorio _jerarquias;
    private readonly IPoliticaRetencionRepositorio _politicas;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el servicio de mantenimiento de catálogos externos y tablas de referencia.</summary>
    public ServicioMantenerCatalogosExternos(
        IUnidadDeTrabajo unidadDeTrabajo,
        IEnteReguladorRepositorio entes,
        ICatalogoExternoRepositorio catalogos,
        IJerarquiaNormativaRepositorio jerarquias,
        IPoliticaRetencionRepositorio politicas,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(entes);
        ArgumentNullException.ThrowIfNull(catalogos);
        ArgumentNullException.ThrowIfNull(jerarquias);
        ArgumentNullException.ThrowIfNull(politicas);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _entes = entes;
        _catalogos = catalogos;
        _jerarquias = jerarquias;
        _politicas = politicas;
        _sesiones = sesiones;
        _sesion = sesion;
        _traductorErrores = traductorErrores;
    }

    /// <summary>Ejecuta <see cref="CargarCatalogo"/> en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCatalogos<ResultadoCargaCatalogoDto>> CargarCatalogoParaServicio(
        CargarCatalogoComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await CargarCatalogo(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="RegistrarTabla"/> en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCatalogos<ResultadoTablaReferenciaDto>> RegistrarTablaParaServicio(
        RegistrarTablaComando comando,
        CancellationToken ct = default) =>
        AplanarRespuesta(await RegistrarTabla(comando, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="Traducir"/> en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCatalogos<ResultadoTraduccionCodigoDto>> TraducirParaServicio(
        TraducirCodigoConsulta consulta,
        CancellationToken ct = default) =>
        AplanarRespuesta(await Traducir(consulta, ct).ConfigureAwait(false));

    /// <summary>Ejecuta <see cref="ListarCatalogos"/> en un DTO desacoplado de dominio.</summary>
    public async Task<RespuestaServicioCatalogos<ListadoCatalogosExternosDto>> ListarCatalogosParaServicio(
        string? enteCodigo = null,
        bool incluirValores = true,
        CancellationToken ct = default) =>
        AplanarRespuesta(await ListarCatalogos(enteCodigo, incluirValores, ct).ConfigureAwait(false));

    /// <summary>
    /// Carga un catálogo externo oficial, registra el ente si es nuevo, persiste valores y
    /// homologaciones y verifica la traducción si se solicita (<c>cargarCatalogo</c>; CA-1, CA-3..CA-5).
    /// </summary>
    public async Task<Resultado<ResultadoCargaCatalogoDto>> CargarCatalogo(
        CargarCatalogoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } falloPrecondicion)
        {
            return falloPrecondicion.Error;
        }

        var creacionEntePrevia = EnteRegulador.Crear(
            Guid.CreateVersion7(),
            comando.EnteCodigo ?? string.Empty,
            comando.EnteNombre ?? string.Empty);
        if (creacionEntePrevia.EsFallo)
        {
            return creacionEntePrevia.Error;
        }

        var huellaSolicitud = CalcularHuellaCarga(comando);
        var actorId = _sesion.UsuarioId!.Value;

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionCargarCatalogo, TablaCatalogo, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaCarga(existente, huellaSolicitud);
            }

            var enteExistente = await _entes.ObtenerPorCodigo(tx, creacionEntePrevia.Valor.Codigo, ct).ConfigureAwait(false);
            var enteRegistrado = enteExistente is null;
            var ente = enteExistente ?? creacionEntePrevia.Valor;
            if (enteRegistrado)
            {
                await _entes.Insertar(tx, ente, ct).ConfigureAwait(false);
            }

            var resultadoCatalogo = await PersistirCatalogoYDetalleAsync(tx, ente, comando, ct).ConfigureAwait(false);
            if (resultadoCatalogo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return resultadoCatalogo.Error;
            }

            var (catalogoPersistido, codigoVerificado) = resultadoCatalogo.Valor;
            var dto = new ResultadoCargaCatalogoDto(
                enteRegistrado,
                MapearCatalogo(catalogoPersistido, ente),
                codigoVerificado);

            var confirmado = await tx.Confirmar(
                comando.ComandoId,
                OperacionCargarCatalogo,
                TablaCatalogo,
                catalogoPersistido.CatalogoId.ToString("D"),
                new RegistroIdempotenciaCarga(huellaSolicitud, dto),
                ct).ConfigureAwait(false);

            return confirmado.EsFallo ? confirmado.Error : dto;
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra un nivel de jerarquía normativa o una política de retención documental
    /// (<c>registrarTabla</c>; Flujo 1a CA-2, CA-4, CA-5).
    /// </summary>
    public async Task<Resultado<ResultadoTablaReferenciaDto>> RegistrarTabla(
        RegistrarTablaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando.ComandoId) is { EsFallo: true } falloPrecondicion)
        {
            return falloPrecondicion.Error;
        }

        var tipoTabla = (comando.TipoTabla ?? string.Empty).Trim().ToUpperInvariant();
        if (tipoTabla is not TipoTablaJerarquia and not TipoTablaPoliticaRetencion)
        {
            return Error.Funcional(
                "E-REG-TABLA-INVALIDA",
                "El tipo de tabla debe ser JERARQUIA_NORMATIVA o POLITICA_RETENCION.");
        }

        var tablaDestino = tipoTabla == TipoTablaJerarquia ? TablaJerarquia : TablaPoliticaRetencion;
        var huellaSolicitud = CalcularHuellaTabla(tipoTabla, comando);
        var actorId = _sesion.UsuarioId!.Value;

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var previo = await tx.YaProcesado(comando.ComandoId, OperacionRegistrarTabla, tablaDestino, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotenciaTabla(existente, huellaSolicitud);
            }

            ResultadoTablaReferenciaDto dto;
            string registroId;

            if (tipoTabla == TipoTablaJerarquia)
            {
                var resJerarquia = await RegistrarJerarquiaInternoAsync(tx, comando.Jerarquia, ct).ConfigureAwait(false);
                if (resJerarquia.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return resJerarquia.Error;
                }

                var jerarquia = resJerarquia.Valor;
                registroId = jerarquia.Nivel.ToString(CultureInfo.InvariantCulture);
                dto = new ResultadoTablaReferenciaDto(
                    TipoTablaJerarquia,
                    new JerarquiaNormativaDto(jerarquia.Nivel, jerarquia.Nombre, jerarquia.Ejemplo),
                    null);
            }
            else
            {
                var resPolitica = await RegistrarPoliticaInternoAsync(tx, comando.PoliticaRetencion, ct).ConfigureAwait(false);
                if (resPolitica.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return resPolitica.Error;
                }

                var politica = resPolitica.Valor;
                registroId = politica.PoliticaRetencionId.ToString("D");
                dto = new ResultadoTablaReferenciaDto(
                    TipoTablaPoliticaRetencion,
                    null,
                    MapearPolitica(politica));
            }

            var confirmado = await tx.Confirmar(
                comando.ComandoId,
                OperacionRegistrarTabla,
                tablaDestino,
                registroId,
                new RegistroIdempotenciaTabla(huellaSolicitud, dto),
                ct).ConfigureAwait(false);

            return confirmado.EsFallo ? confirmado.Error : dto;
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Traduce un código interno al valor externo vigente a la fecha del hecho evaluada
    /// (<c>CatalogoExterno.traducir</c>; regla N-06 / CA-1, CA-3).
    /// </summary>
    public async Task<Resultado<ResultadoTraduccionCodigoDto>> Traducir(
        TraducirCodigoConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada para consultar traducciones de catálogos externos.");
        }

        if (string.IsNullOrWhiteSpace(consulta.ListaInterna) || string.IsNullOrWhiteSpace(consulta.ValorInterno))
        {
            return Error.Funcional(
                "E-CMP-TRADUCCION-ENTRADA",
                "Debe especificar lista interna y valor interno para traducir el código.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var enteCodigo = string.IsNullOrWhiteSpace(consulta.EnteCodigo)
                ? null
                : consulta.EnteCodigo.Trim().ToUpperInvariant();
            var entradas = await _catalogos.ListarParaTraduccion(
                tx,
                consulta.ListaInterna.Trim().ToUpperInvariant(),
                consulta.FechaHecho,
                string.IsNullOrWhiteSpace(consulta.CatalogoNumero) ? null : consulta.CatalogoNumero.Trim(),
                enteCodigo,
                consulta.CatalogoId,
                ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var traduccion = CatalogoExterno.Traducir(
                consulta.ListaInterna,
                consulta.ValorInterno,
                consulta.FechaHecho,
                entradas.Select(e => e.Valor).DistinctBy(v => v.ValorId),
                entradas.Select(e => e.Homologacion));

            if (traduccion.EsFallo)
            {
                if (traduccion.Error.Codigo == "E-CMP-HOMOLOGACION-NO-ENCONTRADA")
                {
                    return new ResultadoTraduccionCodigoDto(false, null, null, null, null, null);
                }

                return traduccion.Error;
            }

            var valor = traduccion.Valor;
            var numeroCatalogo = entradas.First(e => e.Valor.ValorId == valor.ValorId).CatalogoNumero;
            return new ResultadoTraduccionCodigoDto(
                true,
                valor.CatalogoId,
                numeroCatalogo,
                valor.ValorId,
                valor.Codigo,
                valor.Descripcion);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Lista entes reguladores, catálogos externos y tablas de referencia vigentes.</summary>
    public async Task<Resultado<ListadoCatalogosExternosDto>> ListarCatalogos(
        string? enteCodigo = null,
        bool incluirValores = true,
        CancellationToken ct = default)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada para consultar catálogos externos.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await VerificarAutorizacionAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var entes = await _entes.Listar(tx, ct).ConfigureAwait(false);
            Guid? enteIdFiltro = null;
            if (!string.IsNullOrWhiteSpace(enteCodigo))
            {
                var codigoNorm = enteCodigo.Trim().ToUpperInvariant();
                var encontrado = entes.FirstOrDefault(e => string.Equals(e.Codigo, codigoNorm, StringComparison.Ordinal));
                enteIdFiltro = encontrado?.EnteId ?? Guid.Empty;
            }

            var catalogos = enteIdFiltro == Guid.Empty
                ? []
                : await _catalogos.Listar(tx, enteIdFiltro, incluirValores, ct).ConfigureAwait(false);
            var jerarquias = await _jerarquias.Listar(tx, ct).ConfigureAwait(false);
            var politicas = await _politicas.Listar(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var mapaEntes = entes.ToDictionary(e => e.EnteId);
            return new ListadoCatalogosExternosDto(
                entes.Select(e => new EnteReguladorDto(e.EnteId, e.Codigo, e.Nombre)).ToArray(),
                catalogos.Select(c => MapearCatalogo(c, mapaEntes[c.EnteId])).ToArray(),
                jerarquias.Select(j => new JerarquiaNormativaDto(j.Nivel, j.Nombre, j.Ejemplo)).ToArray(),
                politicas.Select(MapearPolitica).ToArray());
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    private async Task<Resultado<(CatalogoExterno Catalogo, string? CodigoVerificado)>> PersistirCatalogoYDetalleAsync(
        ITransaccionUnidadDeTrabajo tx,
        EnteRegulador ente,
        CargarCatalogoComando comando,
        CancellationToken ct)
    {
        var numeroNorm = (comando.Numero ?? string.Empty).Trim();
        var versionNorm = (comando.VersionFuente ?? string.Empty).Trim();
        var valoresEntrada = comando.Valores ?? [];
        var homologacionesEntrada = comando.Homologaciones ?? [];

        var catalogoExistente = await _catalogos
            .ObtenerPorClave(tx, ente.EnteId, numeroNorm, versionNorm, ct)
            .ConfigureAwait(false);

        var catalogoId = catalogoExistente?.CatalogoId ?? Guid.CreateVersion7();
        var nuevosValores = new List<ValorCatalogo>();
        foreach (var entrada in valoresEntrada)
        {
            var valorRes = ValorCatalogo.Crear(
                Guid.CreateVersion7(),
                catalogoId,
                entrada.Codigo ?? string.Empty,
                entrada.Descripcion ?? string.Empty,
                entrada.VigenteDesde,
                entrada.VigenteHasta);
            if (valorRes.EsFallo)
            {
                return valorRes.Error;
            }

            nuevosValores.Add(valorRes.Valor);
        }

        IReadOnlyList<ValorCatalogo> valoresPrevios = catalogoExistente is null
            ? []
            : await _catalogos.ListarValoresPorCatalogo(tx, catalogoId, ct).ConfigureAwait(false);
        IReadOnlyList<HomologacionCodigo> homologacionesPrevias = catalogoExistente is null
            ? []
            : await _catalogos.ListarHomologacionesPorCatalogo(tx, catalogoId, ct).ConfigureAwait(false);

        var todosValores = valoresPrevios.Concat(nuevosValores).ToArray();
        var nuevasHomologaciones = new List<HomologacionCodigo>();
        foreach (var h in homologacionesEntrada)
        {
            var codigoExternoNorm = (h.CodigoExterno ?? string.Empty).Trim();
            var valorDestino = todosValores.FirstOrDefault(v =>
                string.Equals(v.Codigo, codigoExternoNorm, StringComparison.Ordinal)
                && v.EstaVigenteEn(h.VigenteDesde));

            if (valorDestino is null)
            {
                return Error.Funcional(
                    "E-CMP-VALOR-NO-ENCONTRADO",
                    $"La homologación '{h.ListaInterna}/{h.ValorInterno}' referencia un código externo no vigente o inexistente para la fecha {h.VigenteDesde:yyyy-MM-dd}: '{codigoExternoNorm}'.");
            }

            if (h.VigenteHasta is { } finHomologacion
                && valorDestino.VigenteHasta is { } finValor
                && finHomologacion > finValor)
            {
                return Error.Funcional(
                    "E-REG-FECHA-INVALIDA",
                    $"La homologación '{h.ListaInterna}/{h.ValorInterno}' no puede exceder la fecha fin ({finValor:yyyy-MM-dd}) del valor externo '{valorDestino.Codigo}'.");
            }

            var vigenteHastaEfectivo = h.VigenteHasta ?? valorDestino.VigenteHasta;
            var homRes = HomologacionCodigo.Crear(
                Guid.CreateVersion7(),
                h.ListaInterna ?? string.Empty,
                h.ValorInterno ?? string.Empty,
                valorDestino.ValorId,
                h.VigenteDesde,
                vigenteHastaEfectivo);
            if (homRes.EsFallo)
            {
                return homRes.Error;
            }

            nuevasHomologaciones.Add(homRes.Valor);
        }

        if (catalogoExistente is not null && nuevosValores.Count == 0 && nuevasHomologaciones.Count == 0)
        {
            return Error.Funcional(
                CodigosError.PersistenciaDuplicado,
                $"El catálogo '{numeroNorm}' ({versionNorm}) ya está registrado para el ente '{ente.Codigo}'.");
        }

        var todasHomologaciones = homologacionesPrevias.Concat(nuevasHomologaciones).ToArray();
        var validacionCatalogo = CatalogoExterno.Crear(
            catalogoId,
            ente.EnteId,
            catalogoExistente?.Numero ?? comando.Numero ?? string.Empty,
            catalogoExistente?.Nombre ?? comando.Nombre ?? string.Empty,
            catalogoExistente?.VersionFuente ?? comando.VersionFuente ?? string.Empty,
            catalogoExistente?.VigenteDesde ?? comando.VigenteDesde,
            todosValores,
            todasHomologaciones);
        if (validacionCatalogo.EsFallo)
        {
            return validacionCatalogo.Error;
        }

        string? codigoVerificado = null;
        if (!string.IsNullOrWhiteSpace(comando.ListaVerificacion)
            && !string.IsNullOrWhiteSpace(comando.ValorVerificacion))
        {
            var fechaCheck = comando.FechaVerificacion ?? comando.VigenteDesde;
            var check = validacionCatalogo.Valor.Traducir(comando.ListaVerificacion, comando.ValorVerificacion, fechaCheck);
            if (check.EsFallo)
            {
                return check.Error;
            }

            codigoVerificado = check.Valor.Codigo;
        }

        if (catalogoExistente is null)
        {
            await _catalogos.InsertarCatalogo(tx, validacionCatalogo.Valor, ct).ConfigureAwait(false);
        }
        else
        {
            await _catalogos
                .InsertarValoresYHomologaciones(tx, nuevosValores, nuevasHomologaciones, ct)
                .ConfigureAwait(false);
        }

        return (validacionCatalogo.Valor, codigoVerificado);
    }

    private async Task<Resultado<JerarquiaNormativa>> RegistrarJerarquiaInternoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DatosJerarquiaNormativaSolicitud? solicitud,
        CancellationToken ct)
    {
        if (solicitud is null)
        {
            return Error.Funcional("E-REG-JERARQUIA-DATOS", "Debe proporcionar los datos del nivel de jerarquía normativa.");
        }

        var creacion = JerarquiaNormativa.Crear(solicitud.Nivel, solicitud.Nombre, solicitud.Ejemplo);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        if (await _jerarquias.ObtenerPorNivel(tx, creacion.Valor.Nivel, ct).ConfigureAwait(false) is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaDuplicado,
                $"Ya existe un nivel de jerarquía normativa registrado para el orden {creacion.Valor.Nivel}.");
        }

        await _jerarquias.Insertar(tx, creacion.Valor, ct).ConfigureAwait(false);
        return creacion.Valor;
    }

    private async Task<Resultado<PoliticaRetencion>> RegistrarPoliticaInternoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DatosPoliticaRetencionSolicitud? solicitud,
        CancellationToken ct)
    {
        if (solicitud is null)
        {
            return Error.Funcional("E-AUD-POLITICA-DATOS", "Debe proporcionar los datos de la política de retención documental.");
        }

        var soporteRes = PoliticaRetencion.ParsearSoporte(solicitud.Soporte);
        if (soporteRes.EsFallo)
        {
            return soporteRes.Error;
        }

        var creacion = PoliticaRetencion.Crear(
            Guid.CreateVersion7(),
            solicitud.TipoRegistro,
            soporteRes.Valor,
            solicitud.EventoInicio,
            solicitud.Anios,
            solicitud.ArticuloId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        if (!await _politicas.ArticuloExiste(tx, creacion.Valor.ArticuloId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-AUD-POLITICA-ARTICULO",
                "El artículo normativo referenciado por la política de retención no existe.");
        }

        await _politicas.Insertar(tx, creacion.Valor, ct).ConfigureAwait(false);
        return creacion.Valor;
    }

    private Resultado ValidarComandoYSesion(Guid comandoId)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio para garantizar idempotencia.");
        }

        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is null)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada de administrador para mantener catálogos externos.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> VerificarAutorizacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(Rol.NombreAdministradorSistema, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un administrador del sistema autorizado puede mantener catálogos externos y tablas normativas.");
        }

        return Resultado.Exito();
    }

    private static Resultado<ResultadoCargaCatalogoDto> ResolverIdempotenciaCarga(
        ComandoProcesado existente,
        string huellaSolicitud)
    {
        var registro = existente.Como<RegistroIdempotenciaCarga>();
        if (!string.Equals(registro.Huella, huellaSolicitud, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para cargar otro catálogo externo distinto.");
        }

        return registro.Respuesta;
    }

    private static Resultado<ResultadoTablaReferenciaDto> ResolverIdempotenciaTabla(
        ComandoProcesado existente,
        string huellaSolicitud)
    {
        var registro = existente.Como<RegistroIdempotenciaTabla>();
        if (!string.Equals(registro.Huella, huellaSolicitud, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para otra tabla de referencia o con datos distintos.");
        }

        return registro.Respuesta;
    }

    private static string CalcularHuellaCarga(CargarCatalogoComando comando)
    {
        var canonico = new
        {
            EnteCodigo = (comando.EnteCodigo ?? string.Empty).Trim().ToUpperInvariant(),
            EnteNombre = (comando.EnteNombre ?? string.Empty).Trim(),
            Numero = (comando.Numero ?? string.Empty).Trim(),
            Nombre = (comando.Nombre ?? string.Empty).Trim(),
            VersionFuente = (comando.VersionFuente ?? string.Empty).Trim(),
            VigenteDesde = comando.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Valores = (comando.Valores ?? []).Select(v => new
            {
                Codigo = (v.Codigo ?? string.Empty).Trim(),
                Descripcion = (v.Descripcion ?? string.Empty).Trim(),
                VigenteDesde = v.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = v.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            }).ToArray(),
            Homologaciones = (comando.Homologaciones ?? []).Select(h => new
            {
                ListaInterna = (h.ListaInterna ?? string.Empty).Trim().ToUpperInvariant(),
                ValorInterno = (h.ValorInterno ?? string.Empty).Trim().ToUpperInvariant(),
                CodigoExterno = (h.CodigoExterno ?? string.Empty).Trim(),
                VigenteDesde = h.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = h.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            }).ToArray(),
            ListaVerificacion = (comando.ListaVerificacion ?? string.Empty).Trim().ToUpperInvariant(),
            ValorVerificacion = (comando.ValorVerificacion ?? string.Empty).Trim().ToUpperInvariant(),
            FechaVerificacion = comando.FechaVerificacion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        };

        return CalcularSha256Hex(JsonSerializer.Serialize(canonico));
    }

    private static string CalcularHuellaTabla(string tipoTabla, RegistrarTablaComando comando)
    {
        var canonico = new
        {
            TipoTabla = tipoTabla,
            Jerarquia = comando.Jerarquia is null
                ? null
                : new
                {
                    comando.Jerarquia.Nivel,
                    Nombre = (comando.Jerarquia.Nombre ?? string.Empty).Trim(),
                    Ejemplo = (comando.Jerarquia.Ejemplo ?? string.Empty).Trim(),
                },
            PoliticaRetencion = comando.PoliticaRetencion is null
                ? null
                : new
                {
                    TipoRegistro = (comando.PoliticaRetencion.TipoRegistro ?? string.Empty).Trim(),
                    Soporte = (comando.PoliticaRetencion.Soporte ?? string.Empty).Trim().ToUpperInvariant(),
                    EventoInicio = (comando.PoliticaRetencion.EventoInicio ?? string.Empty).Trim(),
                    comando.PoliticaRetencion.Anios,
                    comando.PoliticaRetencion.ArticuloId,
                },
        };

        return CalcularSha256Hex(JsonSerializer.Serialize(canonico));
    }

    private static string CalcularSha256Hex(string contenido) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contenido)));

    private sealed record RegistroIdempotenciaCarga(string Huella, ResultadoCargaCatalogoDto Respuesta);

    private sealed record RegistroIdempotenciaTabla(string Huella, ResultadoTablaReferenciaDto Respuesta);

    private static CatalogoExternoDto MapearCatalogo(CatalogoExterno c, EnteRegulador ente)
    {
        var mapaValores = c.Valores.ToDictionary(v => v.ValorId);
        return new CatalogoExternoDto(
            c.CatalogoId,
            c.EnteId,
            ente.Codigo,
            ente.Nombre,
            c.Numero,
            c.Nombre,
            c.VersionFuente,
            c.VigenteDesde,
            c.Valores.Select(v => new ValorCatalogoDto(
                v.ValorId,
                v.CatalogoId,
                v.Codigo,
                v.Descripcion,
                v.VigenteDesde,
                v.VigenteHasta)).ToArray(),
            c.Homologaciones.Select(h => new HomologacionCodigoDto(
                h.HomologacionId,
                h.ListaInterna,
                h.ValorInterno,
                h.ValorId,
                mapaValores.TryGetValue(h.ValorId, out var val) ? val.Codigo : string.Empty,
                h.VigenteDesde,
                h.VigenteHasta)).ToArray());
    }

    private static PoliticaRetencionDto MapearPolitica(PoliticaRetencion p) => new(
        p.PoliticaRetencionId,
        p.TipoRegistro,
        p.SoporteComoTexto(),
        p.EventoInicio,
        p.Anios,
        p.ArticuloId);

    private static RespuestaServicioCatalogos<T> AplanarRespuesta<T>(Resultado<T> resultado) => resultado.EsExito
        ? new RespuestaServicioCatalogos<T>(true, resultado.Valor, null, null, false)
        : new RespuestaServicioCatalogos<T>(
            false,
            default,
            resultado.Error.Codigo,
            resultado.Error.Mensaje,
            resultado.Error.Tipo == TipoError.Tecnico);
}
