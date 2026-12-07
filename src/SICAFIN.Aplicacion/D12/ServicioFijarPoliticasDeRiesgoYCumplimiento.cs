using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CalificacionYProvisiones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.D12;

/// <summary>Entrada para registrar o versionar una banda de calificación (<c>cre_matriz_calificacion</c>).</summary>
public sealed record MatrizCalificacionEntrada(
    Guid ArticuloId,
    string TipoActivo,
    Guid? SegmentoId,
    string Categoria,
    string Metodo,
    int? DiasDesde,
    int? DiasHasta,
    long PctMinimo,
    long PctMaximo,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    bool CerrarVersionAnterior = true);

/// <summary>Entrada para registrar o versionar una política de provisión (<c>cre_politica_provision</c>).</summary>
public sealed record PoliticaProvisionEntrada(
    Guid MatrizCalificacionId,
    long PctProvision,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta = null,
    bool CerrarVersionAnterior = true);

/// <summary>Entrada para registrar una regla de cumplimiento (<c>reg_regla_cumplimiento</c>).</summary>
public sealed record ReglaCumplimientoEntrada(
    Guid ArticuloId,
    Guid ParametroId,
    Guid? GrupoId,
    string Codigo,
    string Descripcion,
    string TipoControl,
    string Momento,
    string Expresion,
    string Severidad);

/// <summary>
/// Comando idempotente para fijar una banda de calificación, una política de provisión o una regla
/// de cumplimiento aprobada por el órgano directivo (<c>CU-D12.6</c>, <c>SCRUM-96</c>).
/// </summary>
public sealed record FijarPoliticaRiesgoCumplimientoComando(
    Guid ComandoId,
    Guid ResolucionId,
    MatrizCalificacionEntrada? BandaCalificacion = null,
    PoliticaProvisionEntrada? PoliticaProvision = null,
    ReglaCumplimientoEntrada? ReglaCumplimiento = null);

/// <summary>Filtros opcionales para consultar bandas de calificación, políticas de provisión y reglas de cumplimiento.</summary>
public sealed record ConsultarPoliticasRiesgoCumplimientoConsulta(
    string? TipoActivo = null,
    Guid? SegmentoId = null,
    Guid? MatrizCalificacionId = null,
    Guid? GrupoId = null,
    bool SoloVigentes = true,
    DateOnly? FechaReferencia = null);

/// <summary>Proyección libre de dominio de <see cref="MatrizCalificacion"/>.</summary>
public sealed record MatrizCalificacionDto(
    Guid MatrizCalificacionId,
    Guid ArticuloId,
    string TipoActivo,
    Guid? SegmentoId,
    string Categoria,
    string Metodo,
    int? DiasDesde,
    int? DiasHasta,
    long PctMinimo,
    long PctMaximo,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    DateTimeOffset RegistradoEnUtc,
    Guid? VersionAnteriorCerradaId = null);

/// <summary>Proyección libre de dominio de <see cref="PoliticaProvision"/>.</summary>
public sealed record PoliticaProvisionDto(
    Guid PoliticaProvisionId,
    Guid MatrizCalificacionId,
    long PctProvision,
    Guid? ResolucionId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    DateTimeOffset RegistradoEnUtc,
    Guid? VersionAnteriorCerradaId = null);

/// <summary>Proyección libre de dominio de <see cref="ReglaCumplimiento"/>.</summary>
public sealed record ReglaCumplimientoDto(
    Guid ReglaId,
    Guid ArticuloId,
    Guid ParametroId,
    Guid? GrupoId,
    string Codigo,
    string Descripcion,
    string TipoControl,
    string Momento,
    string Expresion,
    string Severidad);

/// <summary>Resultado libre de dominio de <see cref="ServicioFijarPoliticasDeRiesgoYCumplimiento.FijarPolitica"/>.</summary>
public sealed record PoliticaRiesgoCumplimientoDto(
    string TipoElemento,
    Guid ResolucionId,
    MatrizCalificacionDto? BandaCalificacion = null,
    PoliticaProvisionDto? PoliticaProvision = null,
    ReglaCumplimientoDto? ReglaCumplimiento = null);

/// <summary>Resultado libre de dominio de la consulta de políticas de riesgo y cumplimiento.</summary>
public sealed record PoliticasRiesgoCumplimientoConsultaDto(
    DateOnly FechaReferencia,
    IReadOnlyList<MatrizCalificacionDto> BandasCalificacion,
    IReadOnlyList<PoliticaProvisionDto> PoliticasProvision,
    IReadOnlyList<ReglaCumplimientoDto> ReglasCumplimiento);

/// <summary>
/// Orquestador de <c>CU-D12.6 Fijar políticas de riesgo y cumplimiento</c> (<c>SCRUM-96</c>):
/// valida la resolución del órgano directivo, registra o versiona bandas de calificación
/// (<c>cre_matriz_calificacion</c>), políticas de provisión dentro de banda (<c>cre_politica_provision</c>)
/// o reglas de cumplimiento (<c>reg_regla_cumplimiento</c>) con idempotencia (<c>CA-5</c>),
/// traducción de errores de disparadores (<c>CA-4</c>) y bitácora encadenada (<c>CA-6</c>).
/// </summary>
public sealed class ServicioFijarPoliticasDeRiesgoYCumplimiento(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IMatrizCalificacionRepositorio matrices,
    IPoliticaProvisionRepositorio politicas,
    IReglaCumplimientoRepositorio reglas,
    ITraductorErrores traductorErrores,
    TimeProvider? reloj = null)
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoFijarPoliticas = "d12.fijar_politicas_de_riesgo_y_cumplimiento";

    public const string TipoElementoBanda = "BANDA_CALIFICACION";
    public const string TipoElementoPolitica = "POLITICA_PROVISION";
    public const string TipoElementoRegla = "REGLA_CUMPLIMIENTO";

    /// <summary>
    /// Fija una banda de calificación, una política de provisión o una regla de cumplimiento
    /// (<c>ServicioFijarPoliticasDeRiesgoYCumplimiento.fijarPolitica</c>).
    /// </summary>
    public Task<RespuestaAplicacion<PoliticaRiesgoCumplimientoDto>> FijarPolitica(
        FijarPoliticaRiesgoCumplimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<PoliticaRiesgoCumplimientoDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        var conteo = (comando.BandaCalificacion is not null ? 1 : 0)
            + (comando.PoliticaProvision is not null ? 1 : 0)
            + (comando.ReglaCumplimiento is not null ? 1 : 0);

        if (conteo == 0)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<PoliticaRiesgoCumplimientoDto>(
                "E-RIE-ELEMENTO-REQUERIDO",
                "Debe especificar una banda de calificación, una política de provisión o una regla de cumplimiento."));
        }

        if (conteo > 1)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<PoliticaRiesgoCumplimientoDto>(
                "E-RIE-ELEMENTO-UNICO",
                "Cada comando debe fijar exactamente un elemento: banda de calificación, política de provisión o regla de cumplimiento."));
        }

        var tablaDestino = comando.BandaCalificacion is not null
            ? "cre_matriz_calificacion"
            : comando.PoliticaProvision is not null
                ? "cre_politica_provision"
                : "reg_regla_cumplimiento";

        return ejecutor.EjecutarParaServicio(
            new EstrategiaFijarPolitica(this, comando, actorId, tablaDestino),
            ct);
    }

    /// <summary>Consulta bandas de calificación, políticas de provisión y reglas de cumplimiento registradas.</summary>
    public async Task<RespuestaAplicacion<PoliticasRiesgoCumplimientoConsultaDto>> ConsultarPoliticas(
        ConsultarPoliticasRiesgoCumplimientoConsulta? consulta = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<PoliticasRiesgoCumplimientoConsultaDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar las políticas de riesgo y cumplimiento.");
        }

        var filtro = consulta ?? new ConsultarPoliticasRiesgoCumplimientoConsulta();
        TipoActivoCalificacion? tipoActivo = null;
        if (!string.IsNullOrWhiteSpace(filtro.TipoActivo))
        {
            var tipoRes = MatrizCalificacion.ParsearTipoActivo(filtro.TipoActivo);
            if (tipoRes.EsFallo)
            {
                return RespuestaAplicacion.Desde(Resultado<PoliticasRiesgoCumplimientoConsultaDto>.Fallo(tipoRes.Error));
            }

            tipoActivo = tipoRes.Valor;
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
                    return RespuestaAplicacion.Desde(Resultado<PoliticasRiesgoCumplimientoConsultaDto>.Fallo(autorizado.Error));
                }

                var fechaRef = filtro.FechaReferencia
                    ?? await matrices.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                    ?? DateOnly.FromDateTime(_reloj.GetUtcNow().UtcDateTime);

                var bandas = await matrices.Listar(tx, tipoActivo, filtro.SegmentoId, filtro.SoloVigentes, fechaRef, ct)
                    .ConfigureAwait(false);
                var listaPoliticas = await politicas.Listar(tx, filtro.MatrizCalificacionId, filtro.SoloVigentes, fechaRef, ct)
                    .ConfigureAwait(false);
                var listaReglas = await reglas.Listar(tx, filtro.GrupoId, ct).ConfigureAwait(false);

                await tx.Deshacer(ct).ConfigureAwait(false);

                return RespuestaAplicacion.Exito(new PoliticasRiesgoCumplimientoConsultaDto(
                    fechaRef,
                    [.. bandas.Select(static b => ProyectarMatriz(b, null))],
                    [.. listaPoliticas.Select(static p => ProyectarPolitica(p, null))],
                    [.. listaReglas.Select(ProyectarRegla)]));
            }
            catch (DbException ex)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<PoliticasRiesgoCumplimientoConsultaDto>.Fallo(traductorErrores.Traducir(ex)));
            }
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<PoliticasRiesgoCumplimientoConsultaDto>.Fallo(traductorErrores.Traducir(ex)));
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
                "Debe iniciar sesión para fijar políticas de riesgo y cumplimiento.");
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
            !rolesYPermisos.Permisos.Contains(PermisoFijarPoliticas, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para fijar políticas de riesgo y cumplimiento.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<PoliticaRiesgoCumplimientoDto>>> EjecutarFijarAsync(
        ITransaccionUnidadDeTrabajo tx,
        FijarPoliticaRiesgoCumplimientoComando comando,
        CancellationToken ct)
    {
        if (comando.ResolucionId == Guid.Empty ||
            !await matrices.EsResolucionDeOrganoDirectivoCompetente(tx, comando.ResolucionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "Fijar políticas de riesgo y cumplimiento requiere una resolución aprobada con cuórum y materia CREDITO o REGLAMENTO del Órgano directivo en sesión no informativa.");
        }

        var ahoraUtc = _reloj.GetUtcNow();

        if (comando.BandaCalificacion is { } bandaEntrada)
        {
            return await FijarBandaAsync(tx, comando.ResolucionId, bandaEntrada, ahoraUtc, ct).ConfigureAwait(false);
        }

        if (comando.PoliticaProvision is { } politicaEntrada)
        {
            return await FijarPoliticaProvisionAsync(tx, comando.ResolucionId, politicaEntrada, ahoraUtc, ct).ConfigureAwait(false);
        }

        return await FijarReglaCumplimientoAsync(tx, comando.ResolucionId, comando.ReglaCumplimiento!, ct).ConfigureAwait(false);
    }

    private async Task<Resultado<SalidaComando<PoliticaRiesgoCumplimientoDto>>> FijarBandaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        MatrizCalificacionEntrada entrada,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var tipoRes = MatrizCalificacion.ParsearTipoActivo(entrada.TipoActivo);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        var metodoRes = MatrizCalificacion.ParsearMetodo(entrada.Metodo);
        if (metodoRes.EsFallo)
        {
            return metodoRes.Error;
        }

        if (entrada.ArticuloId == Guid.Empty ||
            !await matrices.ExisteArticuloVigente(tx, entrada.ArticuloId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-REG-ARTICULO-NO-VIGENTE",
                "El artículo normativo de respaldo no existe o no está vigente.");
        }

        if (entrada.SegmentoId is { } segmentoId &&
            (segmentoId == Guid.Empty || !await matrices.ExisteSegmentoCredito(tx, segmentoId, ct).ConfigureAwait(false)))
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-INEXISTENTE",
                "El segmento de crédito indicado para la banda de calificación no existe.");
        }

        var bandaRes = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            entrada.ArticuloId,
            tipoRes.Valor,
            entrada.SegmentoId,
            entrada.Categoria,
            metodoRes.Valor,
            entrada.DiasDesde,
            entrada.DiasHasta,
            entrada.PctMinimo,
            entrada.PctMaximo,
            entrada.VigenteDesde,
            entrada.VigenteHasta,
            ahoraUtc);
        if (bandaRes.EsFallo)
        {
            return bandaRes.Error;
        }

        var banda = bandaRes.Valor;
        Guid? versionAnteriorCerradaId = null;

        if (entrada.CerrarVersionAnterior)
        {
            var anterior = await matrices.ObtenerAbierta(tx, banda.TipoActivo, banda.SegmentoId, banda.Categoria, ct)
                .ConfigureAwait(false);
            if (anterior is not null && banda.VigenteDesde > anterior.VigenteDesde)
            {
                var fechaCierre = banda.VigenteDesde.AddDays(-1);
                var cierreRes = anterior.CerrarVigencia(fechaCierre);
                if (cierreRes.EsFallo)
                {
                    return cierreRes.Error;
                }

                await matrices.CerrarVigencia(tx, anterior.MatrizCalificacionId, fechaCierre, ct).ConfigureAwait(false);
                versionAnteriorCerradaId = anterior.MatrizCalificacionId;
            }
        }

        await matrices.Insertar(tx, banda, ct).ConfigureAwait(false);

        var dto = new PoliticaRiesgoCumplimientoDto(
            TipoElementoBanda,
            resolucionId,
            BandaCalificacion: ProyectarMatriz(banda, versionAnteriorCerradaId));

        return new SalidaComando<PoliticaRiesgoCumplimientoDto>(banda.MatrizCalificacionId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<PoliticaRiesgoCumplimientoDto>>> FijarPoliticaProvisionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        PoliticaProvisionEntrada entrada,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        if (entrada.MatrizCalificacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-INEXISTENTE",
                "Debe indicar una banda de calificación válida para la política de provisión.");
        }

        var banda = await matrices.ObtenerPorId(tx, entrada.MatrizCalificacionId, ct).ConfigureAwait(false);
        if (banda is null)
        {
            return Error.Funcional(
                "E-CRE-MATRIZ-INEXISTENTE",
                "La banda de calificación referenciada no existe.");
        }

        var politicaRes = PoliticaProvision.Crear(
            Guid.CreateVersion7(),
            banda,
            entrada.PctProvision,
            resolucionId,
            entrada.VigenteDesde,
            entrada.VigenteHasta,
            ahoraUtc);
        if (politicaRes.EsFallo)
        {
            return politicaRes.Error;
        }

        var politica = politicaRes.Valor;
        Guid? versionAnteriorCerradaId = null;

        if (entrada.CerrarVersionAnterior)
        {
            var anterior = await politicas.ObtenerAbiertaPorMatriz(tx, politica.MatrizCalificacionId, ct)
                .ConfigureAwait(false);
            if (anterior is not null && politica.VigenteDesde > anterior.VigenteDesde)
            {
                var fechaCierre = politica.VigenteDesde.AddDays(-1);
                var cierreRes = anterior.CerrarVigencia(fechaCierre);
                if (cierreRes.EsFallo)
                {
                    return cierreRes.Error;
                }

                await politicas.CerrarVigencia(tx, anterior.PoliticaProvisionId, fechaCierre, ct).ConfigureAwait(false);
                versionAnteriorCerradaId = anterior.PoliticaProvisionId;
            }
        }

        await politicas.Insertar(tx, politica, ct).ConfigureAwait(false);

        var dto = new PoliticaRiesgoCumplimientoDto(
            TipoElementoPolitica,
            resolucionId,
            PoliticaProvision: ProyectarPolitica(politica, versionAnteriorCerradaId));

        return new SalidaComando<PoliticaRiesgoCumplimientoDto>(politica.PoliticaProvisionId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<PoliticaRiesgoCumplimientoDto>>> FijarReglaCumplimientoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        ReglaCumplimientoEntrada entrada,
        CancellationToken ct)
    {
        var tipoControlRes = ReglaCumplimiento.ParsearTipoControl(entrada.TipoControl);
        if (tipoControlRes.EsFallo)
        {
            return tipoControlRes.Error;
        }

        var momentoRes = ReglaCumplimiento.ParsearMomento(entrada.Momento);
        if (momentoRes.EsFallo)
        {
            return momentoRes.Error;
        }

        var severidadRes = ReglaCumplimiento.ParsearSeveridad(entrada.Severidad);
        if (severidadRes.EsFallo)
        {
            return severidadRes.Error;
        }

        if (entrada.ArticuloId == Guid.Empty ||
            !await matrices.ExisteArticuloVigente(tx, entrada.ArticuloId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-REG-ARTICULO-NO-VIGENTE",
                "El artículo normativo de la regla de cumplimiento no existe o no está vigente.");
        }

        if (entrada.ParametroId == Guid.Empty ||
            !await reglas.ExisteParametroNormativo(tx, entrada.ParametroId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-INEXISTENTE",
                "El parámetro normativo asociado a la regla de cumplimiento no existe.");
        }

        if (entrada.GrupoId is { } grupoId &&
            (grupoId == Guid.Empty || !await reglas.ExisteGrupoCaja(tx, grupoId, ct).ConfigureAwait(false)))
        {
            return Error.Funcional(
                "E-REG-GRUPO-INEXISTENTE",
                "El grupo de caja asociado a la regla de cumplimiento no existe.");
        }

        var reglaRes = ReglaCumplimiento.Crear(
            Guid.CreateVersion7(),
            entrada.ArticuloId,
            entrada.ParametroId,
            entrada.GrupoId,
            entrada.Codigo,
            entrada.Descripcion,
            tipoControlRes.Valor,
            momentoRes.Valor,
            entrada.Expresion,
            severidadRes.Valor);
        if (reglaRes.EsFallo)
        {
            return reglaRes.Error;
        }

        var regla = reglaRes.Valor;
        var existente = await reglas.ObtenerPorCodigo(tx, regla.Codigo, ct).ConfigureAwait(false);
        if (existente is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaDuplicado,
                "Ya existe una regla de cumplimiento registrada con el mismo código.");
        }

        await reglas.Insertar(tx, regla, ct).ConfigureAwait(false);

        var dto = new PoliticaRiesgoCumplimientoDto(
            TipoElementoRegla,
            resolucionId,
            ReglaCumplimiento: ProyectarRegla(regla));

        return new SalidaComando<PoliticaRiesgoCumplimientoDto>(regla.ReglaId.ToString("D"), dto);
    }

    private static MatrizCalificacionDto ProyectarMatriz(
        MatrizCalificacion m,
        Guid? versionAnteriorCerradaId) =>
        new(
            m.MatrizCalificacionId,
            m.ArticuloId,
            m.TipoActivoComoTexto(),
            m.SegmentoId,
            m.Categoria,
            m.MetodoComoTexto(),
            m.DiasDesde,
            m.DiasHasta,
            m.PctMinimo,
            m.PctMaximo,
            m.VigenteDesde,
            m.VigenteHasta,
            m.RegistradoEnUtc,
            versionAnteriorCerradaId);

    private static PoliticaProvisionDto ProyectarPolitica(
        PoliticaProvision p,
        Guid? versionAnteriorCerradaId) =>
        new(
            p.PoliticaProvisionId,
            p.MatrizCalificacionId,
            p.PctProvision,
            p.ResolucionId,
            p.VigenteDesde,
            p.VigenteHasta,
            p.RegistradoEnUtc,
            versionAnteriorCerradaId);

    private static ReglaCumplimientoDto ProyectarRegla(ReglaCumplimiento r) =>
        new(
            r.ReglaId,
            r.ArticuloId,
            r.ParametroId,
            r.GrupoId,
            r.Codigo,
            r.Descripcion,
            r.TipoControlComoTexto(),
            r.MomentoComoTexto(),
            r.Expresion,
            r.SeveridadComoTexto());

    private sealed class EstrategiaFijarPolitica(
        ServicioFijarPoliticasDeRiesgoYCumplimiento servicio,
        FijarPoliticaRiesgoCumplimientoComando comando,
        Guid actorId,
        string entidadTabla) : IEstrategiaComandoIdempotente<PoliticaRiesgoCumplimientoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "FIJAR_POLITICA_RIESGO_CUMPLIMIENTO";
        public string EntidadTabla => entidadTabla;
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PoliticaRiesgoCumplimientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarFijarAsync(transaccion, comando, ct);
    }
}
