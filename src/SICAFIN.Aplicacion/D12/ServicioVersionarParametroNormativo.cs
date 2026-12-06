using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.CreditoYCobranza;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.D12;

/// <summary>Comando idempotente para versionar un parámetro normativo (<c>CU-D12.5</c>).</summary>
public sealed record VersionarParametroNormativoComando(
    Guid ComandoId,
    string Codigo,
    long Valor,
    string? Unidad,
    DateOnly VigenteDesde,
    Guid ArticuloId,
    Guid? ParametroSuperiorId = null,
    string? SentidoValidacion = null);

/// <summary>Comando idempotente para fijar una nueva tasa efectiva máxima de segmento (<c>CU-D12.5</c>).</summary>
public sealed record FijarTasaMaximaSegmentoComando(
    Guid ComandoId,
    Guid SegmentoId,
    long TasaEfectivaMaximaMillonesimas,
    DateOnly VigenteDesde,
    Guid NormaId,
    Guid? ArticuloId = null);

/// <summary>Territorio de cobertura de una medida de alivio financiero.</summary>
public sealed record TerritorioAlivioEntrada(
    string ProvinciaId,
    string? CantonId = null,
    string? ParroquiaId = null);

/// <summary>Comando idempotente para registrar una medida de alivio financiero (<c>CU-D12.5</c>).</summary>
public sealed record RegistrarMedidaAlivioComando(
    Guid ComandoId,
    Guid NormaId,
    string CodigoReporte,
    DateOnly AplicableDesde,
    DateOnly? AplicableHasta,
    DateOnly? ReportarHasta,
    IReadOnlyList<TerritorioAlivioEntrada>? Territorios = null);

/// <summary>Comando idempotente para versionar un requisito de cargo por grupo (<c>CU-D12.5</c>).</summary>
public sealed record VersionarRequisitoCargoComando(
    Guid ComandoId,
    Guid GrupoId,
    string Cargo,
    string Requisito,
    DateOnly VigenteDesde,
    Guid ArticuloId);

/// <summary>Comando idempotente para registrar un feriado nacional o local (<c>CU-D12.5</c>, <c>DEC-92</c>).</summary>
public sealed record RegistrarFeriadoComando(
    Guid ComandoId,
    DateOnly Fecha,
    string Nombre,
    string Ambito,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    Guid? NormaId = null);

/// <summary>Comando idempotente para corregir un feriado cerrando su versión previa (<c>CA-7</c>).</summary>
public sealed record CorregirFeriadoComando(
    Guid ComandoId,
    Guid FeriadoAnteriorId,
    DateOnly NuevaFecha,
    string NuevoNombre,
    string NuevoAmbito,
    DateOnly NuevoVigenteDesde,
    DateOnly? NuevoVigenteHasta = null,
    Guid? NuevaNormaId = null,
    DateOnly? FechaCierreAnterior = null);

/// <summary>Comando idempotente para dar de baja un feriado fijando <c>vigente_hasta</c> (<c>CA-7</c>).</summary>
public sealed record DarDeBajaFeriadoComando(
    Guid ComandoId,
    Guid FeriadoId,
    DateOnly VigenteHasta);

/// <summary>Proyección libre de dominio de una validación jerárquica registrada.</summary>
public sealed record ValidacionJerarquicaDto(
    Guid ValidacionId,
    Guid ParametroInferiorId,
    Guid ParametroSuperiorId,
    string Sentido,
    string Resultado,
    DateTimeOffset FechaUtc);

/// <summary>Proyección libre de dominio de un parámetro normativo versionado.</summary>
public sealed record ParametroNormativoDto(
    Guid ParametroId,
    Guid ArticuloId,
    string Codigo,
    long Valor,
    string Unidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    DateTimeOffset RegistradoEnUtc,
    Guid? ParametroAnteriorCerradoId = null,
    ValidacionJerarquicaDto? ValidacionJerarquica = null);

/// <summary>Proyección libre de dominio de una tasa efectiva máxima versionada.</summary>
public sealed record TasaMaximaSegmentoDto(
    Guid TasaMaximaId,
    Guid SegmentoId,
    string CodigoSegmento,
    Guid NormaId,
    long TasaEfectivaMaximaMillonesimas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    DateTimeOffset RegistradoEnUtc,
    Guid? TasaAnteriorCerradaId = null);

/// <summary>Proyección libre de dominio de un territorio de medida de alivio.</summary>
public sealed record TerritorioAlivioDto(
    string ProvinciaId,
    string? CantonId,
    string? ParroquiaId);

/// <summary>Proyección libre de dominio de una medida de alivio.</summary>
public sealed record MedidaAlivioDto(
    Guid MedidaId,
    Guid NormaId,
    string CodigoReporte,
    DateOnly AplicableDesde,
    DateOnly? AplicableHasta,
    DateOnly? ReportarHasta,
    IReadOnlyList<TerritorioAlivioDto> Territorios);

/// <summary>Proyección libre de dominio de un requisito de cargo versionado.</summary>
public sealed record VersionRequisitoCargoDto(
    Guid RequisitoId,
    Guid GrupoId,
    string Cargo,
    string Requisito,
    Guid ArticuloId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    DateTimeOffset RegistradoEnUtc,
    Guid? RequisitoAnteriorCerradoId = null);

/// <summary>Proyección libre de dominio de un feriado del calendario de la caja.</summary>
public sealed record FeriadoDto(
    Guid FeriadoId,
    DateOnly Fecha,
    string Nombre,
    string Ambito,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    Guid? NormaId,
    Guid? FeriadoAnteriorCerradoId = null);

/// <summary>Resultado de consultar el calendario de feriados incluyendo el aviso preventivo de diciembre (<c>CA-9</c>).</summary>
public sealed record CalendarioFeriadosDto(
    IReadOnlyList<FeriadoDto> Feriados,
    DateOnly FechaReferencia,
    bool RequiereAvisoAnioSiguiente,
    string? MensajeAvisoAnioSiguiente);

/// <summary>
/// Orquestador de <c>CU-D12.5 Versionar parámetro normativo</c> (<c>SCRUM-63</c>): versiona parámetros
/// normativos, tasas máximas por segmento, medidas de alivio, requisitos de cargo y calendario de
/// feriados (<c>DEC-92</c>) sin sobrescribir ni borrar versiones previas, respetando la jerarquía
/// normativa (<c>Art. 425</c>) y rechazando artículos derogados (<c>DEC-65</c>).
/// </summary>
public sealed class ServicioVersionarParametroNormativo(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IParametroNormativoRepositorio parametros,
    ISegmentoCreditoRepositorio segmentos,
    IMedidaAlivioRepositorio medidasAlivio,
    IRequisitoCargoRepositorio requisitosCargo,
    IFeriadoRepositorio feriados,
    ISesionUsuarioRepositorio sesiones,
    ITraductorErrores traductorErrores,
    ISesion sesion,
    TimeProvider? reloj = null)
{
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoVersionarParametroNormativo = "d12.versionar_parametro_normativo";
    public const string CodigoErrorContradiceNormaSuperior = "E-REG-CONTRADICE-NORMA-SUPERIOR";

    private const string TablaParametroNormativo = "reg_parametro_normativo";
    private const string TablaTasaMaxima = "cre_tasa_maxima";
    private const string TablaMedidaAlivio = "cre_medida_alivio";
    private const string TablaRequisitoCargo = "reg_requisito_cargo";
    private const string TablaFeriado = "reg_feriado";

    private const string OperacionVersionarParametro = "D12.VersionarParametroNormativo";
    private const string OperacionFijarTasaMaxima = "D12.FijarTasaMaximaSegmento";
    private const string OperacionRegistrarMedidaAlivio = "D12.RegistrarMedidaAlivio";
    private const string OperacionVersionarRequisitoCargo = "D12.VersionarRequisitoCargo";
    private const string OperacionRegistrarFeriado = "D12.RegistrarFeriado";
    private const string OperacionCorregirFeriado = "D12.CorregirFeriado";
    private const string OperacionDarDeBajaFeriado = "D12.DarDeBajaFeriado";

    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <summary>
    /// Operación del diagrama de clases (<c>ServicioVersionarParametroNormativo.versionar</c>) que
    /// versiona un parámetro normativo y devuelve el resultado completo.
    /// </summary>
    public Task<RespuestaAplicacion<ParametroNormativoDto>> Versionar(
        Guid comandoId,
        string parametro,
        long valor,
        DateOnly desde,
        Guid articuloId,
        string? unidad = null,
        Guid? parametroSuperiorId = null,
        string? sentidoValidacion = null,
        CancellationToken ct = default) =>
        VersionarParametro(
            new VersionarParametroNormativoComando(
                comandoId,
                parametro,
                valor,
                unidad,
                desde,
                articuloId,
                parametroSuperiorId,
                sentidoValidacion),
            ct);

    /// <summary>Registra una nueva versión de parámetro normativo sin sobrescribir la anterior (<c>CA-1</c>.. <c>CA-6</c>).</summary>
    public async Task<RespuestaAplicacion<ParametroNormativoDto>> VersionarParametro(
        VersionarParametroNormativoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ParametroNormativoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return fallo;
        }

        var estrategia = new EstrategiaVersionarParametro(this, comando, actorId);
        var respuesta = await ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);

        if (respuesta.EsFallo &&
            string.Equals(respuesta.Error.Codigo, CodigoErrorContradiceNormaSuperior, StringComparison.Ordinal) &&
            estrategia.ContradiccionPendiente is { } contradiccion)
        {
            var registroBitacora = await RegistrarContradiccionEnBitacoraAsync(contradiccion).ConfigureAwait(false);
            if (registroBitacora.EsFallo)
            {
                return RespuestaAplicacion.Fallo<ParametroNormativoDto>(
                    registroBitacora.Error.Codigo,
                    registroBitacora.Error.Mensaje,
                    registroBitacora.Error.Tipo == TipoError.Tecnico);
            }
        }

        return respuesta;
    }

    /// <summary>Fija una nueva tasa efectiva máxima vigente para un segmento de crédito (<c>SegmentoCredito.fijarTasaMaxima</c>).</summary>
    public Task<RespuestaAplicacion<TasaMaximaSegmentoDto>> FijarTasaMaxima(
        FijarTasaMaximaSegmentoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<TasaMaximaSegmentoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaFijarTasaMaxima(this, comando, actorId), ct);
    }

    /// <summary>Registra una nueva medida de alivio financiero con su vigencia y cobertura territorial.</summary>
    public Task<RespuestaAplicacion<MedidaAlivioDto>> RegistrarMedidaAlivio(
        RegistrarMedidaAlivioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<MedidaAlivioDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaRegistrarMedidaAlivio(this, comando, actorId), ct);
    }

    /// <summary>Versiona un requisito normativo de cargo sin sobrescribir la versión previa.</summary>
    public Task<RespuestaAplicacion<VersionRequisitoCargoDto>> VersionarRequisitoCargo(
        VersionarRequisitoCargoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<VersionRequisitoCargoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaVersionarRequisitoCargo(this, comando, actorId), ct);
    }

    /// <summary>Registra un feriado nacional o local en el calendario de la caja (<c>CA-7</c>, <c>CA-8</c>).</summary>
    public Task<RespuestaAplicacion<FeriadoDto>> RegistrarFeriado(
        RegistrarFeriadoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<FeriadoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaRegistrarFeriado(this, comando, actorId), ct);
    }

    /// <summary>Corrige un feriado cerrando su versión previa y creando una nueva sin borrar historial (<c>CA-7</c>).</summary>
    public Task<RespuestaAplicacion<FeriadoDto>> CorregirFeriado(
        CorregirFeriadoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<FeriadoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaCorregirFeriado(this, comando, actorId), ct);
    }

    /// <summary>Da de baja un feriado fijando <c>vigente_hasta</c> sin eliminarlo (<c>CA-7</c>).</summary>
    public Task<RespuestaAplicacion<FeriadoDto>> DarDeBajaFeriado(
        DarDeBajaFeriadoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<FeriadoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaDarDeBajaFeriado(this, comando, actorId), ct);
    }

    /// <summary>Consulta los parámetros normativos históricos o vigentes a la fecha operativa.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<ParametroNormativoDto>>> ConsultarParametrosNormativos(
        string? codigo = null,
        bool soloVigentes = true,
        DateOnly? fechaConsulta = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<ParametroNormativoDto>>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar parámetros normativos.");
        }

        try
        {
            var lista = await parametros.ListarParametros(codigo, soloVigentes, fechaConsulta, ct).ConfigureAwait(false);
            IReadOnlyList<ParametroNormativoDto> salida = [.. lista.Select(p => MapearParametro(p))];
            return RespuestaAplicacion.Exito(salida);
        }
        catch (DbException ex)
        {
            return ConvertirErrorDb<IReadOnlyList<ParametroNormativoDto>>(ex);
        }
    }

    /// <summary>
    /// Consulta el calendario de feriados y evalúa el aviso no bloqueante de diciembre si faltan
    /// feriados para el año siguiente (<c>CA-9</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<CalendarioFeriadosDto>> ConsultarCalendarioFeriados(
        int? anio = null,
        bool soloVigentes = true,
        DateOnly? fechaReferencia = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<CalendarioFeriadosDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar el calendario de feriados.");
        }

        try
        {
            var todos = await feriados.ListarFeriados(anio: null, soloVigentes: true, ct).ConfigureAwait(false);
            var filtrados = anio is null && soloVigentes
                ? todos
                : await feriados.ListarFeriados(anio, soloVigentes, ct).ConfigureAwait(false);

            var fechaActual = fechaReferencia
                ?? await feriados.ObtenerFechaOperativaLectura(ct).ConfigureAwait(false)
                ?? DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);

            var requiereAviso = Feriado.RequiereAvisoAnioSiguiente(fechaActual, todos);
            var mensajeAviso = requiereAviso
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"Aviso preventivo: no existen feriados vigentes registrados para el año {fechaActual.Year + 1}. Puede continuar operando y registrarlos cuando se publiquen.")
                : null;

            return RespuestaAplicacion.Exito(new CalendarioFeriadosDto(
                [.. filtrados.Select(f => MapearFeriado(f))],
                fechaActual,
                requiereAviso,
                mensajeAviso));
        }
        catch (DbException ex)
        {
            return ConvertirErrorDb<CalendarioFeriadosDto>(ex);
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
                "Debe iniciar sesión para versionar parámetros normativos.");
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
            !rolesYPermisos.Permisos.Contains(PermisoVersionarParametroNormativo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para versionar parámetros normativos.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<ParametroNormativoDto>>> PersistirVersionParametroAsync(
        ITransaccionUnidadDeTrabajo tx,
        VersionarParametroNormativoComando comando,
        Action<ContradiccionJerarquicaPendiente> registrarContradiccion,
        CancellationToken ct)
    {
        if (comando.ArticuloId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ARTICULO-NO-ENCONTRADO", "El artículo normativo de respaldo es obligatorio.");
        }

        var articulo = await parametros.ObtenerArticuloConNorma(tx, comando.ArticuloId, ct).ConfigureAwait(false);
        if (articulo is null)
        {
            return Error.Funcional(
                "E-REG-ARTICULO-NO-ENCONTRADO",
                "El artículo normativo de respaldo no existe.");
        }

        if (articulo.EstadoVigencia == EstadoVigenciaArticulo.Derogado)
        {
            return Error.Funcional(
                CodigosError.Reg003,
                "El artículo que respalda el parámetro está derogado. Seleccione un fundamento vigente.");
        }

        if (string.IsNullOrWhiteSpace(comando.Codigo))
        {
            return Error.Funcional("E-REG-CODIGO", "El código del parámetro normativo es obligatorio.");
        }

        var codigoNormalizado = comando.Codigo.Trim().ToUpperInvariant();
        var existentes = await parametros.ObtenerPorCodigo(tx, codigoNormalizado, ct).ConfigureAwait(false);

        var unidadEfectiva = string.IsNullOrWhiteSpace(comando.Unidad)
            ? (existentes.Count > 0 ? existentes[^1].Unidad : null)
            : comando.Unidad;

        if (string.IsNullOrWhiteSpace(unidadEfectiva))
        {
            return Error.Funcional("E-REG-UNIDAD-PARAMETRO", "La unidad del parámetro normativo es obligatoria.");
        }

        var ahoraUtc = _reloj.GetUtcNow();
        var versionado = ParametroNormativo.NuevaVersion(
            Guid.CreateVersion7(),
            comando.ArticuloId,
            codigoNormalizado,
            comando.Valor,
            unidadEfectiva,
            comando.VigenteDesde,
            ahoraUtc,
            articulo.EstadoVigencia,
            articulo.NormaVigenteDesde,
            existentes);

        if (versionado.EsFallo)
        {
            return versionado.Error;
        }

        var nuevoParametro = versionado.Valor.NuevaVersion;
        var anteriorCerrado = versionado.Valor.VersionAnteriorCerrada;

        var superior = await ResolverParametroSuperiorAsync(tx, comando, articulo, codigoNormalizado, ct).ConfigureAwait(false);
        if (superior.EsFallo)
        {
            return superior.Error;
        }

        ValidacionJerarquica? validacion = null;
        if (superior.Valor is { } sup)
        {
            var sentidoResultado = ResolverSentidoValidacion(comando, codigoNormalizado);
            if (sentidoResultado.EsFallo)
            {
                return sentidoResultado.Error;
            }

            var evaluacion = ValidacionJerarquica.Evaluar(
                Guid.CreateVersion7(),
                nuevoParametro,
                sup.Parametro,
                articulo.NivelJerarquico,
                sup.NivelJerarquico,
                sentidoResultado.Valor,
                ahoraUtc);

            if (evaluacion.EsFallo)
            {
                return evaluacion.Error;
            }

            validacion = evaluacion.Valor;
            if (validacion.ResultadoEvaluacion == ResultadoValidacionJerarquica.Contradice)
            {
                registrarContradiccion(new ContradiccionJerarquicaPendiente(
                    validacion.ValidacionId,
                    sup.Parametro.ParametroId,
                    sup.NumeroNorma,
                    nuevoParametro.Codigo,
                    nuevoParametro.Valor,
                    sup.Parametro.Valor,
                    ValidacionJerarquica.SentidoATexto(validacion.Sentido),
                    ahoraUtc));

                return Error.Funcional(
                    CodigoErrorContradiceNormaSuperior,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"El valor propuesto ({nuevoParametro.Valor}) para {nuevoParametro.Codigo} contradice la norma superior {sup.NumeroNorma} ({sup.Parametro.Valor}) y no queda vigente."));
            }
        }

        if (anteriorCerrado is not null)
        {
            await parametros.CerrarVigencia(tx, anteriorCerrado.ParametroId, anteriorCerrado.VigenteHasta!.Value, ct)
                .ConfigureAwait(false);
        }

        await parametros.Insertar(tx, nuevoParametro, ct).ConfigureAwait(false);

        if (validacion is not null)
        {
            await parametros.InsertarValidacionJerarquica(tx, validacion, ct).ConfigureAwait(false);
        }

        var dto = MapearParametro(nuevoParametro, anteriorCerrado?.ParametroId, validacion);
        return new SalidaComando<ParametroNormativoDto>(nuevoParametro.ParametroId.ToString("D"), dto);
    }

    private async Task<Resultado<ParametroConNormaRegistro?>> ResolverParametroSuperiorAsync(
        ITransaccionUnidadDeTrabajo tx,
        VersionarParametroNormativoComando comando,
        ArticuloNormaRegistro articulo,
        string codigoNormalizado,
        CancellationToken ct)
    {
        if (comando.ParametroSuperiorId is { } supId)
        {
            if (supId == Guid.Empty)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-SUPERIOR",
                    "El identificador del parámetro superior de referencia no es válido.");
            }

            var encontrado = await parametros.ObtenerPorId(tx, supId, ct).ConfigureAwait(false);
            if (encontrado is null)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-SUPERIOR",
                    "El parámetro normativo superior de referencia no existe.");
            }

            return encontrado;
        }

        var automatico = await parametros.ObtenerParametroSuperiorParaCodigo(
            tx,
            codigoNormalizado,
            articulo.NivelJerarquico,
            ct).ConfigureAwait(false);

        return automatico;
    }

    private static Resultado<SentidoValidacionJerarquica> ResolverSentidoValidacion(
        VersionarParametroNormativoComando comando,
        string codigoNormalizado)
    {
        if (!string.IsNullOrWhiteSpace(comando.SentidoValidacion))
        {
            return ValidacionJerarquica.ParsearSentido(comando.SentidoValidacion);
        }

        if (codigoNormalizado.StartsWith("MINIMO_", StringComparison.Ordinal) ||
            codigoNormalizado.Contains("_MIN_", StringComparison.Ordinal))
        {
            return SentidoValidacionJerarquica.Minimo;
        }

        return SentidoValidacionJerarquica.Maximo;
    }

    private async Task<Resultado> RegistrarContradiccionEnBitacoraAsync(ContradiccionJerarquicaPendiente contradiccion)
    {
        try
        {
            await using var txAudit = await unidadDeTrabajo.Iniciar(CancellationToken.None).ConfigureAwait(false);
            var payload = JsonSerializer.Serialize(new
            {
                validacionId = contradiccion.ValidacionId.ToString("D"),
                parametroSuperiorId = contradiccion.ParametroSuperiorId.ToString("D"),
                normaSuperior = contradiccion.NumeroNormaSuperior,
                codigo = contradiccion.Codigo,
                valorPropuesto = contradiccion.ValorPropuesto,
                valorSuperior = contradiccion.ValorSuperior,
                sentido = contradiccion.Sentido,
                resultado = "CONTRADICE",
                vigente = false,
                fecha = contradiccion.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            }, OpcionesJson);

            var motivo = string.Create(
                CultureInfo.InvariantCulture,
                $"Validación jerárquica CONTRADICE para {contradiccion.Codigo} frente a {contradiccion.NumeroNormaSuperior}; versión rechazada sin vigencia.");

            await parametros.RegistrarValidacionContradictoriaEnBitacora(
                txAudit,
                contradiccion.ValidacionId,
                payload,
                motivo,
                contradiccion.FechaUtc,
                CancellationToken.None).ConfigureAwait(false);

            return await txAudit.Confirmar(CancellationToken.None).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    private async Task<Resultado<SalidaComando<TasaMaximaSegmentoDto>>> PersistirTasaMaximaAsync(
        ITransaccionUnidadDeTrabajo tx,
        FijarTasaMaximaSegmentoComando comando,
        CancellationToken ct)
    {
        if (comando.SegmentoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-SEGMENTO-NO-ENCONTRADO", "El segmento de crédito es obligatorio.");
        }

        if (comando.NormaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma reguladora de respaldo es obligatoria.");
        }

        if (comando.ArticuloId is { } artId)
        {
            if (artId == Guid.Empty)
            {
                return Error.Funcional("E-REG-ARTICULO-NO-ENCONTRADO", "El artículo normativo indicado no es válido.");
            }

            var articulo = await parametros.ObtenerArticuloConNorma(tx, artId, ct).ConfigureAwait(false);
            if (articulo is null)
            {
                return Error.Funcional("E-REG-ARTICULO-NO-ENCONTRADO", "El artículo normativo indicado no existe.");
            }

            if (articulo.NormaId != comando.NormaId)
            {
                return Error.Funcional(
                    "E-REG-ARTICULO-NORMA",
                    "El artículo indicado no pertenece a la norma seleccionada.");
            }

            if (articulo.EstadoVigencia == EstadoVigenciaArticulo.Derogado)
            {
                return Error.Funcional(
                    CodigosError.Reg003,
                    "El artículo que respalda la tasa máxima está derogado. Seleccione un fundamento vigente.");
            }
        }

        var norma = await segmentos.ObtenerNorma(tx, comando.NormaId, ct).ConfigureAwait(false);
        if (norma is null)
        {
            return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma reguladora indicada no existe.");
        }

        var segmento = await segmentos.ObtenerPorId(tx, comando.SegmentoId, ct).ConfigureAwait(false);
        if (segmento is null)
        {
            return Error.Funcional("E-CRE-SEGMENTO-NO-ENCONTRADO", "El segmento de crédito indicado no existe.");
        }

        var ahoraUtc = _reloj.GetUtcNow();
        var resultadoFijacion = segmento.FijarTasaMaxima(
            Guid.CreateVersion7(),
            Tasa.DeMillonesimas(comando.TasaEfectivaMaximaMillonesimas),
            comando.VigenteDesde,
            comando.NormaId,
            ahoraUtc,
            norma.VigenteDesde);

        if (resultadoFijacion.EsFallo)
        {
            return resultadoFijacion.Error;
        }

        var nuevaTasa = resultadoFijacion.Valor.NuevaTasa;
        var anteriorCerrada = resultadoFijacion.Valor.TasaAnteriorCerrada;

        if (anteriorCerrada is not null)
        {
            await segmentos.CerrarTasaMaxima(tx, anteriorCerrada.TasaMaximaId, anteriorCerrada.VigenteHasta!.Value, ct)
                .ConfigureAwait(false);
        }

        await segmentos.InsertarTasaMaxima(tx, nuevaTasa, ct).ConfigureAwait(false);

        var dto = new TasaMaximaSegmentoDto(
            nuevaTasa.TasaMaximaId,
            segmento.SegmentoId,
            segmento.Codigo,
            nuevaTasa.NormaId,
            nuevaTasa.TasaEfectivaMaxima.Millonesimas,
            nuevaTasa.VigenteDesde,
            nuevaTasa.VigenteHasta,
            nuevaTasa.RegistradoEn,
            anteriorCerrada?.TasaMaximaId);

        return new SalidaComando<TasaMaximaSegmentoDto>(nuevaTasa.TasaMaximaId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<MedidaAlivioDto>>> PersistirMedidaAlivioAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarMedidaAlivioComando comando,
        CancellationToken ct)
    {
        if (comando.NormaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma que fundamenta la medida de alivio es obligatoria.");
        }

        var norma = await medidasAlivio.ObtenerNorma(tx, comando.NormaId, ct).ConfigureAwait(false);
        if (norma is null)
        {
            return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma reguladora indicada no existe.");
        }

        var medidaId = Guid.CreateVersion7();
        var territoriosDominio = new List<TerritorioAlivio>();
        if (comando.Territorios is not null)
        {
            foreach (var entrada in comando.Territorios)
            {
                if (entrada is null)
                {
                    return Error.Funcional("E-CRE-ALIVIO-TERRITORIO", "El territorio de la medida de alivio no puede ser nulo.");
                }

                var creado = TerritorioAlivio.Crear(medidaId, entrada.ProvinciaId, entrada.CantonId, entrada.ParroquiaId);
                if (creado.EsFallo)
                {
                    return creado.Error;
                }

                var territorio = creado.Valor;
                if (!await medidasAlivio.ExisteTerritorio(tx, territorio.ProvinciaId, territorio.CantonId, territorio.ParroquiaId, ct)
                    .ConfigureAwait(false))
                {
                    return Error.Funcional(
                        "E-CRE-ALIVIO-TERRITORIO",
                        "La provincia, cantón o parroquia indicada en la medida de alivio no existe.");
                }

                territoriosDominio.Add(territorio);
            }
        }

        var creacion = MedidaAlivio.Crear(
            medidaId,
            comando.NormaId,
            comando.CodigoReporte,
            comando.AplicableDesde,
            comando.AplicableHasta,
            comando.ReportarHasta,
            territoriosDominio,
            norma.VigenteDesde);

        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var medida = creacion.Valor;
        await medidasAlivio.Insertar(tx, medida, ct).ConfigureAwait(false);

        var dto = new MedidaAlivioDto(
            medida.MedidaId,
            medida.NormaId,
            medida.CodigoReporte,
            medida.AplicableDesde,
            medida.AplicableHasta,
            medida.ReportarHasta,
            [.. medida.Territorios.Select(static t => new TerritorioAlivioDto(t.ProvinciaId, t.CantonId, t.ParroquiaId))]);

        return new SalidaComando<MedidaAlivioDto>(medida.MedidaId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<VersionRequisitoCargoDto>>> PersistirRequisitoCargoAsync(
        ITransaccionUnidadDeTrabajo tx,
        VersionarRequisitoCargoComando comando,
        CancellationToken ct)
    {
        if (comando.GrupoId == Guid.Empty ||
            !await requisitosCargo.ExisteGrupo(tx, comando.GrupoId, ct).ConfigureAwait(false))
        {
            return Error.Funcional("E-REG-GRUPO-NO-ENCONTRADO", "El grupo de caja indicado no existe.");
        }

        if (comando.ArticuloId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ARTICULO-NO-ENCONTRADO", "El artículo normativo de respaldo es obligatorio.");
        }

        var articulo = await parametros.ObtenerArticuloConNorma(tx, comando.ArticuloId, ct).ConfigureAwait(false);
        if (articulo is null)
        {
            return Error.Funcional("E-REG-ARTICULO-NO-ENCONTRADO", "El artículo normativo de respaldo no existe.");
        }

        if (articulo.EstadoVigencia == EstadoVigenciaArticulo.Derogado)
        {
            return Error.Funcional(
                CodigosError.Reg003,
                "El artículo que respalda el requisito está derogado. Seleccione un fundamento vigente.");
        }

        var cargo = VersionRequisitoCargo.ParsearCargo(comando.Cargo);
        if (cargo.EsFallo)
        {
            return cargo.Error;
        }

        var tipoRequisito = VersionRequisitoCargo.ParsearRequisito(comando.Requisito);
        if (tipoRequisito.EsFallo)
        {
            return tipoRequisito.Error;
        }

        var existentes = await requisitosCargo.ListarPorGrupoCargoYRequisito(
            tx,
            comando.GrupoId,
            cargo.Valor,
            tipoRequisito.Valor,
            ct).ConfigureAwait(false);

        var ahoraUtc = _reloj.GetUtcNow();
        var versionado = VersionRequisitoCargo.NuevaVersion(
            Guid.CreateVersion7(),
            comando.GrupoId,
            cargo.Valor,
            tipoRequisito.Valor,
            comando.ArticuloId,
            comando.VigenteDesde,
            ahoraUtc,
            articulo.EstadoVigencia,
            articulo.NormaVigenteDesde,
            existentes);

        if (versionado.EsFallo)
        {
            return versionado.Error;
        }

        var nuevo = versionado.Valor.NuevaVersion;
        var anteriorCerrado = versionado.Valor.VersionAnteriorCerrada;

        if (anteriorCerrado is not null)
        {
            await requisitosCargo.CerrarVigencia(tx, anteriorCerrado.RequisitoId, anteriorCerrado.VigenteHasta!.Value, ct)
                .ConfigureAwait(false);
        }

        await requisitosCargo.Insertar(tx, nuevo, ct).ConfigureAwait(false);

        var dto = new VersionRequisitoCargoDto(
            nuevo.RequisitoId,
            nuevo.GrupoId,
            VersionRequisitoCargo.CargoATexto(nuevo.Cargo),
            VersionRequisitoCargo.RequisitoATexto(nuevo.Requisito),
            nuevo.ArticuloId,
            nuevo.VigenteDesde,
            nuevo.VigenteHasta,
            nuevo.RegistradoEn,
            anteriorCerrado?.RequisitoId);

        return new SalidaComando<VersionRequisitoCargoDto>(nuevo.RequisitoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<FeriadoDto>>> PersistirRegistroFeriadoAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarFeriadoComando comando,
        CancellationToken ct)
    {
        if (comando.NormaId is { } normaId)
        {
            if (normaId == Guid.Empty || !await feriados.ExisteNorma(tx, normaId, ct).ConfigureAwait(false))
            {
                return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma de respaldo del feriado no existe.");
            }
        }

        var ambito = Feriado.ParsearAmbito(comando.Ambito);
        if (ambito.EsFallo)
        {
            return ambito.Error;
        }

        var creacion = Feriado.Crear(
            Guid.CreateVersion7(),
            comando.Fecha,
            comando.Nombre,
            ambito.Valor,
            comando.VigenteDesde,
            comando.VigenteHasta,
            comando.NormaId);

        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nuevo = creacion.Valor;
        var existentes = await feriados.ListarPorFechaYAmbito(tx, nuevo.Fecha, nuevo.Ambito, ct).ConfigureAwait(false);
        if (existentes.Any(e => e.SeSolapaCon(nuevo.VigenteDesde, nuevo.VigenteHasta)))
        {
            return Error.Funcional(
                CodigosError.Reg009,
                "Ya existe un feriado vigente para esa fecha y ámbito. Revise las fechas de vigencia.");
        }

        await feriados.Insertar(tx, nuevo, ct).ConfigureAwait(false);
        return new SalidaComando<FeriadoDto>(nuevo.FeriadoId.ToString("D"), MapearFeriado(nuevo));
    }

    private async Task<Resultado<SalidaComando<FeriadoDto>>> PersistirCorreccionFeriadoAsync(
        ITransaccionUnidadDeTrabajo tx,
        CorregirFeriadoComando comando,
        CancellationToken ct)
    {
        if (comando.FeriadoAnteriorId == Guid.Empty)
        {
            return Error.Funcional("E-REG-FERIADO-NO-ENCONTRADO", "El identificador del feriado a corregir es obligatorio.");
        }

        var anterior = await feriados.ObtenerPorId(tx, comando.FeriadoAnteriorId, ct).ConfigureAwait(false);
        if (anterior is null)
        {
            return Error.Funcional("E-REG-FERIADO-NO-ENCONTRADO", "El feriado indicado no existe.");
        }

        if (comando.NuevaNormaId is { } normaId)
        {
            if (normaId == Guid.Empty || !await feriados.ExisteNorma(tx, normaId, ct).ConfigureAwait(false))
            {
                return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma de respaldo del feriado no existe.");
            }
        }

        var ambito = Feriado.ParsearAmbito(comando.NuevoAmbito);
        if (ambito.EsFallo)
        {
            return ambito.Error;
        }

        var correccion = anterior.Corregir(
            Guid.CreateVersion7(),
            comando.NuevaFecha,
            comando.NuevoNombre,
            ambito.Valor,
            comando.NuevoVigenteDesde,
            comando.NuevoVigenteHasta,
            comando.NuevaNormaId,
            comando.FechaCierreAnterior);

        if (correccion.EsFallo)
        {
            return correccion.Error;
        }

        var nuevo = correccion.Valor.NuevoFeriado;
        var anteriorCerrado = correccion.Valor.FeriadoAnteriorCerrado;

        var existentesDestino = await feriados.ListarPorFechaYAmbito(tx, nuevo.Fecha, nuevo.Ambito, ct).ConfigureAwait(false);
        if (existentesDestino.Any(e =>
            e.FeriadoId != anteriorCerrado.FeriadoId &&
            e.SeSolapaCon(nuevo.VigenteDesde, nuevo.VigenteHasta)))
        {
            return Error.Funcional(
                CodigosError.Reg009,
                "Ya existe un feriado vigente para esa fecha y ámbito. Revise las fechas de vigencia.");
        }

        await feriados.CerrarVigencia(tx, anteriorCerrado.FeriadoId, anteriorCerrado.VigenteHasta!.Value, ct)
            .ConfigureAwait(false);
        await feriados.Insertar(tx, nuevo, ct).ConfigureAwait(false);

        return new SalidaComando<FeriadoDto>(
            nuevo.FeriadoId.ToString("D"),
            MapearFeriado(nuevo, anteriorCerrado.FeriadoId));
    }

    private async Task<Resultado<SalidaComando<FeriadoDto>>> PersistirBajaFeriadoAsync(
        ITransaccionUnidadDeTrabajo tx,
        DarDeBajaFeriadoComando comando,
        CancellationToken ct)
    {
        if (comando.FeriadoId == Guid.Empty)
        {
            return Error.Funcional("E-REG-FERIADO-NO-ENCONTRADO", "El identificador del feriado es obligatorio.");
        }

        var existente = await feriados.ObtenerPorId(tx, comando.FeriadoId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Error.Funcional("E-REG-FERIADO-NO-ENCONTRADO", "El feriado indicado no existe.");
        }

        var baja = existente.DarDeBaja(comando.VigenteHasta);
        if (baja.EsFallo)
        {
            return baja.Error;
        }

        await feriados.CerrarVigencia(tx, existente.FeriadoId, existente.VigenteHasta!.Value, ct)
            .ConfigureAwait(false);

        return new SalidaComando<FeriadoDto>(existente.FeriadoId.ToString("D"), MapearFeriado(existente));
    }

    private RespuestaAplicacion<T> ConvertirErrorDb<T>(DbException ex)
    {
        var error = traductorErrores.Traducir(ex);
        return RespuestaAplicacion.Fallo<T>(
            error.Codigo,
            error.Mensaje,
            error.Tipo == TipoError.Tecnico);
    }

    private static ParametroNormativoDto MapearParametro(
        ParametroNormativo parametro,
        Guid? parametroAnteriorCerradoId = null,
        ValidacionJerarquica? validacion = null) =>
        new(
            parametro.ParametroId,
            parametro.ArticuloId,
            parametro.Codigo,
            parametro.Valor,
            parametro.Unidad,
            parametro.VigenteDesde,
            parametro.VigenteHasta,
            parametro.RegistradoEn,
            parametroAnteriorCerradoId,
            validacion is null
                ? null
                : new ValidacionJerarquicaDto(
                    validacion.ValidacionId,
                    validacion.ParametroInferiorId,
                    validacion.ParametroSuperiorId,
                    ValidacionJerarquica.SentidoATexto(validacion.Sentido),
                    ValidacionJerarquica.ResultadoATexto(validacion.ResultadoEvaluacion),
                    validacion.Fecha));

    private static FeriadoDto MapearFeriado(Feriado feriado, Guid? anteriorCerradoId = null) =>
        new(
            feriado.FeriadoId,
            feriado.Fecha,
            feriado.Nombre,
            Feriado.AmbitoATexto(feriado.Ambito),
            feriado.VigenteDesde,
            feriado.VigenteHasta,
            feriado.NormaId,
            anteriorCerradoId);

    private sealed record ContradiccionJerarquicaPendiente(
        Guid ValidacionId,
        Guid ParametroSuperiorId,
        string NumeroNormaSuperior,
        string Codigo,
        long ValorPropuesto,
        long ValorSuperior,
        string Sentido,
        DateTimeOffset FechaUtc);

    private sealed class EstrategiaVersionarParametro(
        ServicioVersionarParametroNormativo servicio,
        VersionarParametroNormativoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ParametroNormativoDto>
    {
        public ContradiccionJerarquicaPendiente? ContradiccionPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionVersionarParametro;
        public string EntidadTabla => TablaParametroNormativo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ParametroNormativoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirVersionParametroAsync(
                transaccion,
                comando,
                c => ContradiccionPendiente = c,
                ct);

        public Resultado<ParametroNormativoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<ParametroNormativoDto>();
            var codigoEsperado = (comando.Codigo ?? string.Empty).Trim().ToUpperInvariant();

            if (!string.Equals(guardado.Codigo, codigoEsperado, StringComparison.Ordinal) ||
                guardado.Valor != comando.Valor ||
                guardado.VigenteDesde != comando.VigenteDesde ||
                guardado.ArticuloId != comando.ArticuloId)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaFijarTasaMaxima(
        ServicioVersionarParametroNormativo servicio,
        FijarTasaMaximaSegmentoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<TasaMaximaSegmentoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionFijarTasaMaxima;
        public string EntidadTabla => TablaTasaMaxima;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<TasaMaximaSegmentoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirTasaMaximaAsync(transaccion, comando, ct);

        public Resultado<TasaMaximaSegmentoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<TasaMaximaSegmentoDto>();
            if (guardado.SegmentoId != comando.SegmentoId ||
                guardado.NormaId != comando.NormaId ||
                guardado.TasaEfectivaMaximaMillonesimas != comando.TasaEfectivaMaximaMillonesimas ||
                guardado.VigenteDesde != comando.VigenteDesde)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaRegistrarMedidaAlivio(
        ServicioVersionarParametroNormativo servicio,
        RegistrarMedidaAlivioComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<MedidaAlivioDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarMedidaAlivio;
        public string EntidadTabla => TablaMedidaAlivio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<MedidaAlivioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirMedidaAlivioAsync(transaccion, comando, ct);

        public Resultado<MedidaAlivioDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<MedidaAlivioDto>();
            var codigoEsperado = (comando.CodigoReporte ?? string.Empty).Trim().ToUpperInvariant();

            if (guardado.NormaId != comando.NormaId ||
                !string.Equals(guardado.CodigoReporte, codigoEsperado, StringComparison.Ordinal) ||
                guardado.AplicableDesde != comando.AplicableDesde ||
                guardado.AplicableHasta != comando.AplicableHasta ||
                guardado.ReportarHasta != comando.ReportarHasta)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaVersionarRequisitoCargo(
        ServicioVersionarParametroNormativo servicio,
        VersionarRequisitoCargoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<VersionRequisitoCargoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionVersionarRequisitoCargo;
        public string EntidadTabla => TablaRequisitoCargo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<VersionRequisitoCargoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirRequisitoCargoAsync(transaccion, comando, ct);

        public Resultado<VersionRequisitoCargoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<VersionRequisitoCargoDto>();
            var cargoEsperado = (comando.Cargo ?? string.Empty).Trim().ToUpperInvariant();
            var reqEsperado = (comando.Requisito ?? string.Empty).Trim().ToUpperInvariant();

            if (guardado.GrupoId != comando.GrupoId ||
                !string.Equals(guardado.Cargo, cargoEsperado, StringComparison.Ordinal) ||
                !string.Equals(guardado.Requisito, reqEsperado, StringComparison.Ordinal) ||
                guardado.VigenteDesde != comando.VigenteDesde ||
                guardado.ArticuloId != comando.ArticuloId)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaRegistrarFeriado(
        ServicioVersionarParametroNormativo servicio,
        RegistrarFeriadoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<FeriadoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarFeriado;
        public string EntidadTabla => TablaFeriado;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<FeriadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirRegistroFeriadoAsync(transaccion, comando, ct);

        public Resultado<FeriadoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<FeriadoDto>();
            var ambitoEsperado = (comando.Ambito ?? string.Empty).Trim().ToUpperInvariant();

            if (guardado.Fecha != comando.Fecha ||
                !string.Equals(guardado.Nombre, (comando.Nombre ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                !string.Equals(guardado.Ambito, ambitoEsperado, StringComparison.Ordinal) ||
                guardado.VigenteDesde != comando.VigenteDesde)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaCorregirFeriado(
        ServicioVersionarParametroNormativo servicio,
        CorregirFeriadoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<FeriadoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionCorregirFeriado;
        public string EntidadTabla => TablaFeriado;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<FeriadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirCorreccionFeriadoAsync(transaccion, comando, ct);

        public Resultado<FeriadoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<FeriadoDto>();
            var ambitoEsperado = (comando.NuevoAmbito ?? string.Empty).Trim().ToUpperInvariant();

            if (guardado.FeriadoAnteriorCerradoId != comando.FeriadoAnteriorId ||
                guardado.Fecha != comando.NuevaFecha ||
                !string.Equals(guardado.Ambito, ambitoEsperado, StringComparison.Ordinal) ||
                guardado.VigenteDesde != comando.NuevoVigenteDesde)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }

    private sealed class EstrategiaDarDeBajaFeriado(
        ServicioVersionarParametroNormativo servicio,
        DarDeBajaFeriadoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<FeriadoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionDarDeBajaFeriado;
        public string EntidadTabla => TablaFeriado;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<FeriadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirBajaFeriadoAsync(transaccion, comando, ct);

        public Resultado<FeriadoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<FeriadoDto>();

            if (guardado.FeriadoId != comando.FeriadoId ||
                guardado.VigenteHasta != comando.VigenteHasta)
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
            }

            return guardado;
        }
    }
}
