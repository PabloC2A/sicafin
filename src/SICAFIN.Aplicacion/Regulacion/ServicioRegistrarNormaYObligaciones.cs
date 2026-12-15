using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Reportes;


namespace SICAFIN.Aplicacion.Regulacion;

/// <summary>Entrada para registrar un artículo perteneciente a la norma (<c>reg_articulo_norma</c>).</summary>
public sealed record ArticuloNormaEntrada(
    string Numero,
    string TextoResumen,
    string Ambito,
    string EstadoVigencia = "VIGENTE",
    DateOnly? FechaDerogacion = null,
    Guid? NormaDerogatoriaId = null);

/// <summary>Entrada para derogar un artículo existente mediante la nueva norma (Flujo 2a).</summary>
public sealed record DerogacionArticuloEntrada(
    Guid ArticuloId,
    DateOnly FechaDerogacion);

/// <summary>Entrada para registrar un conflicto normativo frente a otra norma ya existente (<c>reg_conflicto_normativo</c>).</summary>
public sealed record ConflictoNormativoEntrada(
    Guid NormaContraparteId,
    string Materia,
    string Criterio,
    string Fundamento,
    Guid? NormaPrevaleceId = null,
    DateOnly? FechaAnalisis = null);

/// <summary>Entrada para registrar una obligación de reporte creada por la norma (<c>rep_obligacion_reporte</c>).</summary>
public sealed record ObligacionReporteEntrada(
    Guid EnteId,
    string Codigo,
    string Periodicidad,
    int? DiaLimite,
    int PlazoDiasEvento,
    string Formato,
    Guid? EstructuraId = null);

/// <summary>
/// Comando idempotente para registrar una norma con sus artículos, derogaciones, conflictos
/// y obligaciones de reporte.
/// </summary>
public sealed record RegistrarNormaComando(
    Guid ComandoId,
    Guid EnteId,
    int NivelJerarquico,
    string TipoNorma,
    Guid? NormaSuperiorId,
    string UbicacionCodificacion,
    string Numero,
    string Titulo,
    DateOnly FechaExpedicion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string RegistroOficial,
    string UrlFuente,
    IReadOnlyList<ArticuloNormaEntrada>? Articulos = null,
    IReadOnlyList<DerogacionArticuloEntrada>? Derogaciones = null,
    IReadOnlyList<ConflictoNormativoEntrada>? Conflictos = null,
    IReadOnlyList<ObligacionReporteEntrada>? Obligaciones = null);

/// <summary>Comando idempotente para derogar un artículo normativo existente (Flujo 2a).</summary>
public sealed record DerogarArticuloComando(
    Guid ComandoId,
    Guid ArticuloId,
    DateOnly FechaDerogacion,
    Guid NormaDerogatoriaId);

/// <summary>Filtros opcionales para consultar normas, artículos, conflictos y obligaciones.</summary>
public sealed record ConsultarNormasConsulta(
    Guid? EnteId = null,
    Guid? NormaId = null,
    bool SoloVigentes = true,
    DateOnly? FechaReferencia = null);

/// <summary>Proyección libre de dominio de <see cref="Norma"/>.</summary>
public sealed record NormaDto(
    Guid NormaId,
    Guid EnteId,
    int NivelJerarquico,
    string TipoNorma,
    Guid? NormaSuperiorId,
    string UbicacionCodificacion,
    string Numero,
    string Titulo,
    DateOnly FechaExpedicion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string RegistroOficial,
    string UrlFuente);

/// <summary>Proyección libre de dominio de <see cref="ArticuloNorma"/>.</summary>
public sealed record ArticuloNormaDto(
    Guid ArticuloId,
    Guid NormaId,
    string Numero,
    string TextoResumen,
    string EstadoVigencia,
    DateOnly? FechaDerogacion,
    Guid? NormaDerogatoriaId,
    string Ambito);

/// <summary>Proyección libre de dominio de <see cref="ConflictoNormativo"/>.</summary>
public sealed record ConflictoNormativoDto(
    Guid ConflictoId,
    Guid NormaAId,
    Guid NormaBId,
    string Materia,
    string Criterio,
    Guid NormaPrevaleceId,
    string Fundamento,
    DateOnly FechaAnalisis,
    Guid AnalizadoPor);

/// <summary>Proyección libre de dominio de <see cref="ObligacionReporte"/>.</summary>
public sealed record ObligacionReporteDto(
    Guid ObligacionId,
    Guid EnteId,
    Guid NormaId,
    Guid? EstructuraId,
    string Codigo,
    string Periodicidad,
    int? DiaLimite,
    int PlazoDiasEvento,
    string Formato);

/// <summary>Resultado libre de dominio de <see cref="ServicioRegistrarNormaYObligaciones.RegistrarNorma"/>.</summary>
public sealed record RegistroNormaDto(
    NormaDto Norma,
    IReadOnlyList<ArticuloNormaDto> Articulos,
    IReadOnlyList<ArticuloNormaDto> ArticulosDerogados,
    IReadOnlyList<ConflictoNormativoDto> Conflictos,
    IReadOnlyList<ObligacionReporteDto> Obligaciones);

/// <summary>Resultado libre de dominio de la consulta de normas y obligaciones.</summary>
public sealed record NormasYObligacionesConsultaDto(
    DateOnly FechaReferencia,
    IReadOnlyList<NormaDto> Normas,
    IReadOnlyList<ArticuloNormaDto> Articulos,
    IReadOnlyList<ConflictoNormativoDto> Conflictos,
    IReadOnlyList<ObligacionReporteDto> Obligaciones);

/// <summary>
/// Orquestador de Registrar norma y obligaciones:
/// registra normas (<c>reg_norma</c>), artículos con vigencia y ámbito (<c>reg_articulo_norma</c>),
/// derogaciones, conflictos normativos con prelación jerárquica (<c>reg_conflicto_normativo</c>)
/// y obligaciones de reporte (<c>rep_obligacion_reporte</c>) en una única unidad de trabajo idempotente
/// (<c>BEGIN IMMEDIATE … COMMIT</c>).
/// </summary>
public sealed class ServicioRegistrarNormaYObligaciones(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    INormaRepositorio normas,
    IArticuloNormaRepositorio articulos,
    IConflictoNormativoRepositorio conflictos,
    IObligacionReporteRepositorio obligaciones,
    ITraductorErrores traductorErrores,
    TimeProvider? reloj = null)
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    public const string RolPermitido = "REPRESENTANTE_LEGAL";
    public const string PermisoRegistrarNorma = "d12.registrar_norma_y_obligaciones";

    /// <summary>
    /// Registra una norma publicada junto con sus artículos, derogaciones, conflictos y obligaciones
    /// (<c>ServicioRegistrarNormaYObligaciones.registrarNorma</c>).
    /// </summary>
    public Task<RespuestaAplicacion<RegistroNormaDto>> RegistrarNorma(
        RegistrarNormaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<RegistroNormaDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarNorma(this, comando, actorId),
            ct);
    }

    /// <summary>
    /// Deroga un artículo normativo registrado indicando fecha de derogación y norma derogatoria
    /// (Flujo 2a).
    /// </summary>
    public Task<RespuestaAplicacion<ArticuloNormaDto>> DerogarArticulo(
        DerogarArticuloComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando<ArticuloNormaDto>(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(fallo);
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaDerogarArticulo(this, comando, actorId),
            ct);
    }

    /// <summary>Consulta normas registradas, sus artículos, conflictos normativos y obligaciones de reporte.</summary>
    public async Task<RespuestaAplicacion<NormasYObligacionesConsultaDto>> ConsultarNormas(
        ConsultarNormasConsulta? consulta = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<NormasYObligacionesConsultaDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para consultar las normas y obligaciones registradas.");
        }

        var filtro = consulta ?? new ConsultarNormasConsulta();

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            try
            {
                var autorizado = await AutorizarLecturaNormasAsync(tx, usuarioId, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return RespuestaAplicacion.Desde(Resultado<NormasYObligacionesConsultaDto>.Fallo(autorizado.Error));
                }

                var fechaRef = filtro.FechaReferencia
                    ?? await normas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                    ?? RelojNegocio.FechaActual(_reloj);

                IReadOnlyList<Norma> listaNormas;
                if (filtro.NormaId is { } normaId && normaId != Guid.Empty)
                {
                    var encontrada = await normas.ObtenerPorId(tx, normaId, ct).ConfigureAwait(false);
                    listaNormas = encontrada is null ? [] : [encontrada];
                }
                else
                {
                    listaNormas = await normas.Listar(tx, filtro.EnteId, filtro.SoloVigentes, fechaRef, ct)
                        .ConfigureAwait(false);
                }

                var listaArticulos = new List<ArticuloNormaDto>();
                if (filtro.NormaId is { } normaArtId && normaArtId != Guid.Empty)
                {
                    var arts = await articulos.ListarPorNorma(tx, normaArtId, ct).ConfigureAwait(false);
                    listaArticulos.AddRange(arts.Select(ProyectarArticulo));
                }

                var listaConflictos = await conflictos.ListarPorNorma(tx, filtro.NormaId, ct).ConfigureAwait(false);
                var listaObligaciones = await obligaciones.ListarPorNorma(tx, filtro.NormaId, ct).ConfigureAwait(false);

                await tx.Deshacer(ct).ConfigureAwait(false);

                return RespuestaAplicacion.Exito(new NormasYObligacionesConsultaDto(
                    fechaRef,
                    [.. listaNormas.Select(ProyectarNorma)],
                    listaArticulos,
                    [.. listaConflictos.Select(ProyectarConflicto)],
                    [.. listaObligaciones.Select(ProyectarObligacion)]));
            }
            catch (DbException ex)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Desde(Resultado<NormasYObligacionesConsultaDto>.Fallo(traductorErrores.Traducir(ex)));
            }
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde(Resultado<NormasYObligacionesConsultaDto>.Fallo(traductorErrores.Traducir(ex)));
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
                "Debe iniciar sesión para registrar normas y obligaciones.");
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
            !rolesYPermisos.Permisos.Contains(PermisoRegistrarNorma, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Se requieren el rol Representante Legal y el permiso para registrar normas y obligaciones.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> AutorizarLecturaNormasAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var autorizado = rolesYPermisos.Roles.Contains("AUDITOR", StringComparer.Ordinal)
            || rolesYPermisos.Roles.Contains("ADMINISTRADOR_SISTEMA", StringComparer.Ordinal)
            || rolesYPermisos.Permisos.Any(static p =>
                p == PermisoRegistrarNorma
                || p.StartsWith("d8.", StringComparison.Ordinal)
                || p.StartsWith("d10.", StringComparison.Ordinal)
                || p.StartsWith("d11.", StringComparison.Ordinal)
                || p.StartsWith("d12.", StringComparison.Ordinal)
                || p.StartsWith("d13.", StringComparison.Ordinal)
                || p.StartsWith("d14.", StringComparison.Ordinal)
                || p.StartsWith("contabilidad.", StringComparison.Ordinal)
                || p.StartsWith("reportes.", StringComparison.Ordinal)
                || p.StartsWith("auditoria.", StringComparison.Ordinal)
                || p.StartsWith("seguridad.", StringComparison.Ordinal));

        return autorizado
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "No cuenta con permiso vigente para consultar normas y obligaciones de reporte.");
    }

    private async Task<Resultado<SalidaComando<RegistroNormaDto>>> EjecutarRegistrarNormaAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarNormaComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var tipoRes = Norma.ParsearTipoNorma(comando.TipoNorma);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        var normaRes = Norma.Crear(
            comando.EnteId,
            comando.NivelJerarquico,
            tipoRes.Valor,
            comando.NormaSuperiorId,
            comando.UbicacionCodificacion,
            comando.Numero,
            comando.Titulo,
            comando.FechaExpedicion,
            comando.VigenteDesde,
            comando.VigenteHasta,
            comando.RegistroOficial,
            comando.UrlFuente);
        if (normaRes.EsFallo)
        {
            return normaRes.Error;
        }

        var norma = normaRes.Valor;
        await normas.Insertar(tx, norma, ct).ConfigureAwait(false);

        var articulosCreados = new List<ArticuloNormaDto>();
        if (comando.Articulos is { Count: > 0 })
        {
            foreach (var entrada in comando.Articulos)
            {
                var estadoRes = ArticuloNorma.ParsearEstadoVigencia(entrada.EstadoVigencia);
                if (estadoRes.EsFallo)
                {
                    return estadoRes.Error;
                }

                var ambitoRes = ArticuloNorma.ParsearAmbito(entrada.Ambito);
                if (ambitoRes.EsFallo)
                {
                    return ambitoRes.Error;
                }

                var articuloRes = ArticuloNorma.Crear(
                    norma.NormaId,
                    entrada.Numero,
                    entrada.TextoResumen,
                    estadoRes.Valor,
                    ambitoRes.Valor,
                    entrada.FechaDerogacion,
                    entrada.NormaDerogatoriaId);
                if (articuloRes.EsFallo)
                {
                    return articuloRes.Error;
                }

                await articulos.Insertar(tx, articuloRes.Valor, ct).ConfigureAwait(false);
                articulosCreados.Add(ProyectarArticulo(articuloRes.Valor));
            }
        }

        var articulosDerogados = new List<ArticuloNormaDto>();
        if (comando.Derogaciones is { Count: > 0 })
        {
            foreach (var der in comando.Derogaciones)
            {
                var articulo = await articulos.ObtenerPorId(tx, der.ArticuloId, ct).ConfigureAwait(false);
                if (articulo is null)
                {
                    return Error.Funcional("E-REG-ART-NO-ENCONTRADO", "El artículo indicado para derogar no existe.");
                }

                var resDerogar = articulo.Derogar(der.FechaDerogacion, norma.NormaId);
                if (resDerogar.EsFallo)
                {
                    return resDerogar.Error;
                }

                await articulos.ActualizarDerogacion(tx, articulo, ct).ConfigureAwait(false);
                articulosDerogados.Add(ProyectarArticulo(articulo));
            }
        }

        var conflictosCreados = new List<ConflictoNormativoDto>();
        if (comando.Conflictos is { Count: > 0 })
        {
            var fechaOperativa = await normas.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
                ?? RelojNegocio.FechaActual(_reloj);

            foreach (var conf in comando.Conflictos)
            {
                var contraparte = await normas.ObtenerPorId(tx, conf.NormaContraparteId, ct).ConfigureAwait(false);
                if (contraparte is null)
                {
                    return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma en conflicto indicada no existe.");
                }

                var criterioRes = ConflictoNormativo.ParsearCriterio(conf.Criterio);
                if (criterioRes.EsFallo)
                {
                    return criterioRes.Error;
                }

                var conflictoRes = ConflictoNormativo.Crear(
                    norma,
                    contraparte,
                    conf.Materia,
                    criterioRes.Valor,
                    conf.NormaPrevaleceId,
                    conf.Fundamento,
                    conf.FechaAnalisis ?? fechaOperativa,
                    actorId);
                if (conflictoRes.EsFallo)
                {
                    return conflictoRes.Error;
                }

                await conflictos.Insertar(tx, conflictoRes.Valor, ct).ConfigureAwait(false);
                conflictosCreados.Add(ProyectarConflicto(conflictoRes.Valor));
            }
        }

        var obligacionesCreadas = new List<ObligacionReporteDto>();
        if (comando.Obligaciones is { Count: > 0 })
        {
            foreach (var obl in comando.Obligaciones)
            {
                var perRes = ObligacionReporte.ParsearPeriodicidad(obl.Periodicidad);
                if (perRes.EsFallo)
                {
                    return perRes.Error;
                }

                var fmtRes = ObligacionReporte.ParsearFormato(obl.Formato);
                if (fmtRes.EsFallo)
                {
                    return fmtRes.Error;
                }

                var obligacionRes = ObligacionReporte.Crear(
                    obl.EnteId,
                    norma.NormaId,
                    obl.EstructuraId,
                    obl.Codigo,
                    perRes.Valor,
                    obl.DiaLimite,
                    obl.PlazoDiasEvento,
                    fmtRes.Valor);
                if (obligacionRes.EsFallo)
                {
                    return obligacionRes.Error;
                }

                await obligaciones.Insertar(tx, obligacionRes.Valor, ct).ConfigureAwait(false);
                obligacionesCreadas.Add(ProyectarObligacion(obligacionRes.Valor));
            }
        }

        var dto = new RegistroNormaDto(
            ProyectarNorma(norma),
            articulosCreados,
            articulosDerogados,
            conflictosCreados,
            obligacionesCreadas);

        return new SalidaComando<RegistroNormaDto>(norma.NormaId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<ArticuloNormaDto>>> EjecutarDerogarArticuloAsync(
        ITransaccionUnidadDeTrabajo tx,
        DerogarArticuloComando comando,
        CancellationToken ct)
    {
        var articulo = await articulos.ObtenerPorId(tx, comando.ArticuloId, ct).ConfigureAwait(false);
        if (articulo is null)
        {
            return Error.Funcional("E-REG-ART-NO-ENCONTRADO", "El artículo indicado no existe.");
        }

        var normaDerogatoria = await normas.ObtenerPorId(tx, comando.NormaDerogatoriaId, ct).ConfigureAwait(false);
        if (normaDerogatoria is null)
        {
            return Error.Funcional("E-REG-NORMA-NO-ENCONTRADA", "La norma derogatoria indicada no existe.");
        }

        var resDerogar = articulo.Derogar(comando.FechaDerogacion, normaDerogatoria.NormaId);
        if (resDerogar.EsFallo)
        {
            return resDerogar.Error;
        }

        await articulos.ActualizarDerogacion(tx, articulo, ct).ConfigureAwait(false);

        return new SalidaComando<ArticuloNormaDto>(
            articulo.ArticuloId.ToString("D"),
            ProyectarArticulo(articulo));
    }

    private static NormaDto ProyectarNorma(Norma n) => new(
        n.NormaId,
        n.EnteId,
        n.NivelJerarquico,
        n.TipoNormaComoTexto(),
        n.NormaSuperiorId,
        n.UbicacionCodificacion,
        n.Numero,
        n.Titulo,
        n.FechaExpedicion,
        n.VigenteDesde,
        n.VigenteHasta,
        n.RegistroOficial,
        n.UrlFuente);

    private static ArticuloNormaDto ProyectarArticulo(ArticuloNorma a) => new(
        a.ArticuloId,
        a.NormaId,
        a.Numero,
        a.TextoResumen,
        a.EstadoVigenciaComoTexto(),
        a.FechaDerogacion,
        a.NormaDerogatoriaId,
        a.AmbitoComoTexto());

    private static ConflictoNormativoDto ProyectarConflicto(ConflictoNormativo c) => new(
        c.ConflictoId,
        c.NormaAId,
        c.NormaBId,
        c.Materia,
        c.CriterioComoTexto(),
        c.NormaPrevaleceId,
        c.Fundamento,
        c.FechaAnalisis,
        c.AnalizadoPor);

    private static ObligacionReporteDto ProyectarObligacion(ObligacionReporte o) => new(
        o.ObligacionId,
        o.EnteId,
        o.NormaId,
        o.EstructuraId,
        o.Codigo,
        o.PeriodicidadComoTexto(),
        o.DiaLimite,
        o.PlazoDiasEvento,
        o.FormatoComoTexto());

    private sealed class EstrategiaRegistrarNorma(
        ServicioRegistrarNormaYObligaciones servicio,
        RegistrarNormaComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<RegistroNormaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "REGISTRAR_NORMA_Y_OBLIGACIONES";
        public string EntidadTabla => "reg_norma";
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<RegistroNormaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistrarNormaAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaDerogarArticulo(
        ServicioRegistrarNormaYObligaciones servicio,
        DerogarArticuloComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ArticuloNormaDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => "DEROGAR_ARTICULO_NORMA";
        public string EntidadTabla => "reg_articulo_norma";
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ArticuloNormaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarDerogarArticuloAsync(transaccion, comando, ct);
    }
}
