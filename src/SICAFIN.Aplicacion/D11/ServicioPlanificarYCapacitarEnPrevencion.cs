using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.D11;

/// <summary>Datos para registrar o renovar la calificación del oficial de cumplimiento (Flujo 1a, <c>SCRUM-112</c>).</summary>
public sealed record DatosOficialRegistroEntrada(
    Guid? ContraparteId,
    Guid? PersonaId,
    string? Modalidad,
    string? Calidad,
    Guid ResolucionDesignacionId,
    string? NumeroCalificacionSeps,
    DateOnly FechaCalificacion,
    string? CodigoUafe,
    int HorasCapacitacionPla = 0,
    DateOnly? FechaVerificacionImpedimentos = null,
    bool SepararOficialAnterior = false,
    DateOnly? FechaSeparacionAnterior = null);

/// <summary>Comando idempotente para registrar o renovar al oficial de cumplimiento (<c>CU-D11.5</c> Flujo 1a, <c>SCRUM-112</c>).</summary>
public sealed record RegistrarOficialCumplimientoComando(
    Guid ComandoId,
    DatosOficialRegistroEntrada Oficial);

/// <summary>Comando idempotente para registrar el plan anual de prevención (<c>CU-D11.5</c>, <c>SCRUM-112</c>).</summary>
public sealed record PlanificarAnioComando(
    Guid ComandoId,
    int Anio,
    Guid? ResolucionAprobacionId = null,
    Guid? ArchivoInformeAnualId = null,
    DatosOficialRegistroEntrada? OficialNuevo = null);

/// <summary>Asistente registrado en una capacitación de prevención (<c>SCRUM-112</c>).</summary>
public sealed record AsistenteCapacitacionEntrada(
    Guid ContraparteId,
    bool Aprobada);

/// <summary>Comando idempotente para registrar una capacitación en prevención y sus asistentes (<c>CU-D11.5</c>, <c>SCRUM-112</c>).</summary>
public sealed record CapacitarPrevencionComando(
    Guid ComandoId,
    Guid PlanPlaId,
    string? Tema,
    DateOnly Fecha,
    int Horas,
    IReadOnlyList<AsistenteCapacitacionEntrada>? Asistentes = null);

/// <summary>Consulta de solo lectura para listar planes anuales y capacitaciones PLA (<c>SCRUM-112</c>).</summary>
public sealed record ConsultarPlanesPrevencionConsulta(
    int? Anio = null,
    int Limite = 100);

/// <summary>Resultado confirmado de registrar o renovar al oficial de cumplimiento (<c>SCRUM-112</c>).</summary>
public sealed record OficialRegistradoDto(
    Guid OficialId,
    Guid ContraparteId,
    string Modalidad,
    string Calidad,
    Guid ResolucionDesignacionId,
    string NumeroCalificacionSeps,
    DateOnly FechaCalificacion,
    DateOnly VigenciaHasta,
    string CodigoUafe,
    int HorasCapacitacionPla,
    int MesesVigenciaAplicados,
    string Huella);

/// <summary>Resultado confirmado de registrar el plan anual de prevención (<c>SCRUM-112</c>).</summary>
public sealed record PlanAnualPlaDto(
    Guid PlanPlaId,
    int Anio,
    Guid OficialId,
    Guid? ResolucionAprobacionId,
    Guid? ArchivoInformeAnualId,
    bool OficialRegistradoEnFlujo,
    DateOnly? VigenciaCalificacionHasta,
    DateOnly? FechaProximaRevisionManual,
    string? RecordatorioNormativo,
    string Huella);

/// <summary>Detalle de asistencia registrada a una capacitación PLA (<c>SCRUM-112</c>).</summary>
public sealed record AsistenciaCapacitacionDto(
    Guid ContraparteId,
    bool Aprobada);

/// <summary>Resultado confirmado de registrar una capacitación PLA y sus asistentes (<c>SCRUM-112</c>).</summary>
public sealed record CapacitacionPlaDto(
    Guid CapacitacionId,
    Guid PlanPlaId,
    string Tema,
    DateOnly Fecha,
    int Horas,
    IReadOnlyList<AsistenciaCapacitacionDto> Asistentes,
    string Huella);

/// <summary>Resumen de solo lectura de una capacitación PLA (<c>SCRUM-112</c>).</summary>
public sealed record CapacitacionResumenDto(
    Guid CapacitacionId,
    string Tema,
    DateOnly Fecha,
    int Horas,
    int TotalAsistentes,
    int AsistentesAprobados);

/// <summary>Resumen de solo lectura de un plan anual PLA con sus capacitaciones (<c>SCRUM-112</c>).</summary>
public sealed record PlanPrevencionResumenDto(
    Guid PlanPlaId,
    int Anio,
    Guid OficialId,
    Guid? ResolucionAprobacionId,
    Guid? ArchivoInformeAnualId,
    IReadOnlyList<CapacitacionResumenDto> Capacitaciones);

/// <summary>
/// Caso de uso <c>CU-D11.5 Planificar y capacitar en prevención</c> (<c>SD-D11.5</c>, <c>SCRUM-112</c>):
/// registra al oficial de cumplimiento cuando aún no consta o renueva su calificación (Flujo 1a),
/// registra el plan anual PLA y sus capacitaciones con asistentes como hechos clase B sin bloqueos
/// operativos por horas (<c>SEPS-2025-0174</c> Art. 25-26, <c>JPRF-T-2025-0158</c> Art. 30, <c>DEC-94</c>).
/// </summary>
public sealed class ServicioPlanificarYCapacitarEnPrevencion(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IOficialCumplimientoRepositorio oficiales,
    IPlanPrevencionRepositorio planes,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";
    public const string RolAuditor = "AUDITOR";
    public const string PermisoPlanificarYCapacitar = "d11.planificar_y_capacitar_en_prevencion";

    public const string OperacionRegistrarOficial = "D11.RegistrarOficialCumplimiento";
    public const string OperacionPlanificar = "D11.PlanificarPrevencion";
    public const string OperacionCapacitar = "D11.CapacitarPrevencion";

    public const string CodigoErrorAuditorSoloLectura = "E-SEG-AUDITOR-SOLO-LECTURA";
    public const string CodigoErrorPermiso = "E-SEG-PERMISO";
    public const string CodigoErrorSesion = "E-SEG-SESION";
    public const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    public const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    public const string CodigoErrorOficialNoVigente = "E-PLA-OC-NO-VIGENTE";
    public const string CodigoErrorContraparteNoEncontrada = "E-PLA-CONTRAPARTE-NO-ENCONTRADA";
    public const string CodigoErrorResolucionNoEncontrada = "E-PLA-RESOLUCION-NO-ENCONTRADA";
    public const string CodigoErrorArchivoNoEncontrado = "E-PLA-ARCHIVO-NO-ENCONTRADO";
    public const string CodigoErrorPlanNoEncontrado = "E-PLA-PLAN-NO-ENCONTRADO";
    public const string CodigoErrorPlanDuplicado = "E-PLA-PLAN-DUPLICADO";
    public const string CodigoErrorParametroFaltante = "E-REG-PARAMETRO-NO-ENCONTRADO";

    private const string TablaOficialCumplimiento = "pla_oficial_cumplimiento";
    private const string TablaPlanAnual = "pla_plan_anual_pla";
    private const string TablaCapacitacion = "pla_capacitacion_pla";
    private const string CodigoParametroVigenciaOc = "VIGENCIA_CALIFICACION_OC";
    private const string CodigoParametroMesesManual = "MESES_REVISION_MANUAL";

    /// <summary>Registra o renueva la designación del oficial de cumplimiento (Flujo 1a).</summary>
    public Task<Resultado<OficialRegistradoDto>> RegistrarOficial(
        RegistrarOficialCumplimientoComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarOficial(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<OficialRegistradoDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<OficialRegistradoDto>> RegistrarOficialParaServicio(
        RegistrarOficialCumplimientoComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaRegistrarOficial(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<OficialRegistradoDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra el plan anual de prevención de lavado de activos (y opcionalmente el oficial en Flujo 1a).</summary>
    public Task<Resultado<PlanAnualPlaDto>> Planificar(
        PlanificarAnioComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaPlanificar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<PlanAnualPlaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<PlanAnualPlaDto>> PlanificarParaServicio(
        PlanificarAnioComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaPlanificar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<PlanAnualPlaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Registra una capacitación en prevención y su lista de asistentes bajo un plan anual.</summary>
    public Task<Resultado<CapacitacionPlaDto>> Capacitar(
        CapacitarPrevencionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaCapacitar(comando);
        return estrategia.EsFallo
            ? Task.FromResult<Resultado<CapacitacionPlaDto>>(estrategia.Error)
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public Task<RespuestaAplicacion<CapacitacionPlaDto>> CapacitarParaServicio(
        CapacitarPrevencionComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaCapacitar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Desde<CapacitacionPlaDto>(estrategia.Error))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    /// <summary>Consulta en solo lectura los planes anuales PLA y el resumen de sus capacitaciones.</summary>
    public async Task<Resultado<IReadOnlyList<PlanPrevencionResumenDto>>> ConsultarPlanes(
        ConsultarPlanesPrevencionConsulta? consulta = null,
        CancellationToken ct = default)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var filtro = consulta ?? new ConsultarPlanesPrevencionConsulta();
        if (filtro.Anio is int anio && (anio < PlanAnualPla.AnioMinimo || anio > PlanAnualPla.AnioMaximo))
        {
            return Error.Funcional(
                PlanAnualPla.CodigoErrorAnio,
                $"El año consultado debe estar entre {PlanAnualPla.AnioMinimo} y {PlanAnualPla.AnioMaximo}.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarLectura(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            var listaPlanes = await planes.ListarPlanes(tx, filtro.Anio, filtro.Limite, ct).ConfigureAwait(false);
            var salida = new List<PlanPrevencionResumenDto>(listaPlanes.Count);
            foreach (var plan in listaPlanes)
            {
                var caps = await planes.ListarCapacitacionesPorPlan(tx, plan.PlanPlaId, ct).ConfigureAwait(false);
                var resumenCaps = caps.Select(static c => new CapacitacionResumenDto(
                    c.CapacitacionId,
                    c.Tema,
                    c.Fecha,
                    c.Horas,
                    c.Asistentes.Count,
                    c.Asistentes.Count(static a => a.Aprobada))).ToArray();

                salida.Add(new PlanPrevencionResumenDto(
                    plan.PlanPlaId,
                    plan.Anio,
                    plan.OficialId,
                    plan.ResolucionAprobacionId,
                    plan.ArchivoInformeAnualId,
                    resumenCaps));
            }

            await tx.Deshacer(ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<PlanPrevencionResumenDto>>.Exito(salida);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>Versión adaptada para el servicio gRPC sin tipos de dominio en la respuesta.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<PlanPrevencionResumenDto>>> ConsultarPlanesParaServicio(
        ConsultarPlanesPrevencionConsulta? consulta = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarPlanes(consulta, ct).ConfigureAwait(false));

    private Resultado<EstrategiaRegistrarOficial> PrepararEstrategiaRegistrarOficial(RegistrarOficialCumplimientoComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.Oficial is null)
        {
            return Error.Funcional("E-PLA-OC-DATOS", "Los datos del oficial de cumplimiento son obligatorios.");
        }

        var huella = CalcularHuella(NormalizarOficialParaHuella(comando.Oficial));
        return new EstrategiaRegistrarOficial(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaPlanificar> PrepararEstrategiaPlanificar(PlanificarAnioComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var huella = CalcularHuella(new
        {
            comando.Anio,
            comando.ResolucionAprobacionId,
            comando.ArchivoInformeAnualId,
            OficialNuevo = comando.OficialNuevo is null ? null : NormalizarOficialParaHuella(comando.OficialNuevo),
        });

        return new EstrategiaPlanificar(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaCapacitar> PrepararEstrategiaCapacitar(CapacitarPrevencionComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        var huella = CalcularHuella(new
        {
            comando.PlanPlaId,
            Tema = comando.Tema?.Trim(),
            comando.Fecha,
            comando.Horas,
            Asistentes = comando.Asistentes?
                .Select(static a => new { a.ContraparteId, a.Aprobada })
                .OrderBy(static a => a.ContraparteId)
                .ToArray(),
        });

        return new EstrategiaCapacitar(this, comando, actor.Valor, huella);
    }

    private static object NormalizarOficialParaHuella(DatosOficialRegistroEntrada datos) => new
    {
        datos.ContraparteId,
        datos.PersonaId,
        Modalidad = datos.Modalidad?.Trim().ToUpperInvariant(),
        Calidad = datos.Calidad?.Trim().ToUpperInvariant(),
        datos.ResolucionDesignacionId,
        NumeroCalificacionSeps = datos.NumeroCalificacionSeps?.Trim(),
        datos.FechaCalificacion,
        CodigoUafe = datos.CodigoUafe?.Trim(),
        datos.HorasCapacitacionPla,
        datos.FechaVerificacionImpedimentos,
        datos.SepararOficialAnterior,
        datos.FechaSeparacionAnterior,
    };

    private Resultado<Guid> ValidarSesion()
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional(CodigoErrorSesion, "Se requiere una sesión de usuario autenticada.");
        }

        return actorId;
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        var actor = ValidarSesion();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        return actor.Valor;
    }

    private async Task<Resultado> AutorizarEscritura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (actor.Roles.Contains(RolAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorAuditorSoloLectura,
                "El rol Auditor tiene acceso exclusivo de solo lectura y no puede registrar planes ni capacitaciones PLA.");
        }

        return actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            && actor.Permisos.Contains(PermisoPlanificarYCapacitar, StringComparer.Ordinal)
                ? Resultado.Exito()
                : Error.Funcional(
                    CodigoErrorPermiso,
                    "Se requieren el rol Oficial de cumplimiento y el permiso d11.planificar_y_capacitar_en_prevencion.");
    }

    private async Task<Resultado> AutorizarLectura(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var rolHabilitado = actor.Roles.Contains(RolOficialCumplimiento, StringComparer.Ordinal)
            || actor.Roles.Contains(RolAuditor, StringComparer.Ordinal);

        return rolHabilitado && actor.Permisos.Contains(PermisoPlanificarYCapacitar, StringComparer.Ordinal)
            ? Resultado.Exito()
            : Error.Funcional(
                CodigoErrorPermiso,
                "Se requiere el rol Oficial de cumplimiento o Auditor con permiso d11.planificar_y_capacitar_en_prevencion.");
    }

    private async Task<Resultado<SalidaComando<OficialRegistradoDto>>> EjecutarRegistrarOficial(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarOficialCumplimientoComando comando,
        string huella,
        CancellationToken ct)
    {
        var fechaOperativa = await planes.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para registrar al oficial.");
        }

        var registro = await RegistrarOficialInterno(tx, comando.Oficial, fechaOperativa.Value, ct).ConfigureAwait(false);
        if (registro.EsFallo)
        {
            return registro.Error;
        }

        var (oficial, mesesVigencia) = registro.Valor;
        var dto = new OficialRegistradoDto(
            oficial.OficialId,
            oficial.ContraparteId,
            oficial.Modalidad,
            oficial.Calidad,
            oficial.ResolucionDesignacionId,
            oficial.NumeroCalificacionSeps,
            oficial.FechaCalificacion,
            oficial.VigenciaHasta!.Value,
            oficial.CodigoUafe,
            oficial.HorasCapacitacionPla,
            mesesVigencia,
            huella);

        return new SalidaComando<OficialRegistradoDto>(oficial.OficialId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<PlanAnualPlaDto>>> EjecutarPlanificar(
        ITransaccionUnidadDeTrabajo tx,
        PlanificarAnioComando comando,
        string huella,
        CancellationToken ct)
    {
        var fechaOperativa = await planes.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para planificar prevención.");
        }

        var oficialRegistradoEnFlujo = false;
        OficialCumplimiento? oficial;

        if (comando.OficialNuevo is not null)
        {
            var registro = await RegistrarOficialInterno(tx, comando.OficialNuevo, fechaOperativa.Value, ct).ConfigureAwait(false);
            if (registro.EsFallo)
            {
                return registro.Error;
            }

            oficial = registro.Valor.Oficial;
            oficialRegistradoEnFlujo = true;
        }
        else
        {
            oficial = await oficiales.ObtenerVigente(tx, ct).ConfigureAwait(false);
            if (oficial is null)
            {
                return Error.Funcional(
                    CodigoErrorOficialNoVigente,
                    "No existe un oficial de cumplimiento vigente registrado; registre primero al oficial (Flujo 1a).");
            }
        }

        if (comando.ResolucionAprobacionId is { } resolucionId)
        {
            if (resolucionId == Guid.Empty)
            {
                return Error.Funcional(PlanAnualPla.CodigoErrorDatos, "El identificador de la resolución de aprobación no puede ser vacío.");
            }

            if (!await planes.ExisteResolucion(tx, resolucionId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorResolucionNoEncontrada, "La resolución de aprobación indicada no existe.");
            }
        }

        if (comando.ArchivoInformeAnualId is { } archivoId)
        {
            if (archivoId == Guid.Empty)
            {
                return Error.Funcional(PlanAnualPla.CodigoErrorDatos, "El identificador del archivo de informe anual no puede ser vacío.");
            }

            if (!await oficiales.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorArchivoNoEncontrado, "El archivo de informe anual indicado no existe.");
            }
        }

        var planExistente = await planes.ObtenerPlanPorAnio(tx, comando.Anio, ct).ConfigureAwait(false);
        if (planExistente is not null)
        {
            return Error.Funcional(
                CodigoErrorPlanDuplicado,
                $"Ya existe un plan anual de prevención registrado para el año {comando.Anio}.");
        }

        var planCreado = oficial.PlanificarAnio(
            Guid.CreateVersion7(),
            comando.Anio,
            comando.ResolucionAprobacionId,
            comando.ArchivoInformeAnualId);
        if (planCreado.EsFallo)
        {
            return planCreado.Error;
        }

        await planes.InsertarPlan(tx, planCreado.Valor, ct).ConfigureAwait(false);

        var (fechaProximaRevision, recordatorio) = await ConstruirRecordatorioNormativo(
            tx,
            oficial,
            fechaOperativa.Value,
            ct).ConfigureAwait(false);

        var dto = new PlanAnualPlaDto(
            planCreado.Valor.PlanPlaId,
            planCreado.Valor.Anio,
            planCreado.Valor.OficialId,
            planCreado.Valor.ResolucionAprobacionId,
            planCreado.Valor.ArchivoInformeAnualId,
            oficialRegistradoEnFlujo,
            oficial.VigenciaHasta,
            fechaProximaRevision,
            recordatorio,
            huella);

        return new SalidaComando<PlanAnualPlaDto>(planCreado.Valor.PlanPlaId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<CapacitacionPlaDto>>> EjecutarCapacitar(
        ITransaccionUnidadDeTrabajo tx,
        CapacitarPrevencionComando comando,
        string huella,
        CancellationToken ct)
    {
        var oficial = await oficiales.ObtenerVigente(tx, ct).ConfigureAwait(false);
        if (oficial is null)
        {
            return Error.Funcional(
                CodigoErrorOficialNoVigente,
                "No existe un oficial de cumplimiento vigente para registrar capacitaciones.");
        }

        if (comando.PlanPlaId == Guid.Empty)
        {
            return Error.Funcional(PlanAnualPla.CodigoErrorDatos, "El identificador del plan anual es obligatorio.");
        }

        var plan = await planes.ObtenerPlanPorId(tx, comando.PlanPlaId, ct).ConfigureAwait(false);
        if (plan is null)
        {
            return Error.Funcional(CodigoErrorPlanNoEncontrado, "El plan anual de prevención indicado no existe.");
        }

        var asistentesTuplas = comando.Asistentes?
            .Select(static a => (a.ContraparteId, a.Aprobada))
            .ToArray();

        var capacitacion = oficial.Capacitar(
            plan,
            Guid.CreateVersion7(),
            comando.Tema,
            comando.Fecha,
            comando.Horas,
            asistentesTuplas);
        if (capacitacion.EsFallo)
        {
            return capacitacion.Error;
        }

        foreach (var asistente in capacitacion.Valor.Asistentes)
        {
            if (!await planes.ExisteContraparte(tx, asistente.ContraparteId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorContraparteNoEncontrada,
                    "Una de las contrapartes registradas como asistente no existe.");
            }
        }

        await planes.InsertarCapacitacion(tx, capacitacion.Valor, ct).ConfigureAwait(false);

        var dto = new CapacitacionPlaDto(
            capacitacion.Valor.CapacitacionId,
            capacitacion.Valor.PlanPlaId,
            capacitacion.Valor.Tema,
            capacitacion.Valor.Fecha,
            capacitacion.Valor.Horas,
            capacitacion.Valor.Asistentes
                .Select(static a => new AsistenciaCapacitacionDto(a.ContraparteId, a.Aprobada))
                .ToArray(),
            huella);

        return new SalidaComando<CapacitacionPlaDto>(capacitacion.Valor.CapacitacionId.ToString("D"), dto);
    }

    private async Task<Resultado<(OficialCumplimiento Oficial, int MesesVigencia)>> RegistrarOficialInterno(
        ITransaccionUnidadDeTrabajo tx,
        DatosOficialRegistroEntrada datos,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        Guid contraparteId;
        if (datos.ContraparteId is { } cid && cid != Guid.Empty)
        {
            if (!await planes.ExisteContraparte(tx, cid, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorContraparteNoEncontrada, "La contraparte indicada para el oficial no existe.");
            }

            contraparteId = cid;
        }
        else if (datos.PersonaId is { } personaId && personaId != Guid.Empty)
        {
            var resuelta = await oficiales.ObtenerContraparteActivaPorPersona(tx, personaId, ct).ConfigureAwait(false);
            if (resuelta is null)
            {
                return Error.Funcional(
                    CodigoErrorContraparteNoEncontrada,
                    "La persona indicada no tiene una contraparte activa registrada.");
            }

            contraparteId = resuelta.Value;
        }
        else
        {
            return Error.Funcional(
                "E-PLA-OC-DATOS",
                "Debe indicar el identificador de contraparte o persona para registrar al oficial.");
        }

        if (datos.ResolucionDesignacionId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-OC-RESOLUCION", "La resolución de designación del oficial es obligatoria.");
        }

        if (!await planes.ExisteResolucion(tx, datos.ResolucionDesignacionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(CodigoErrorResolucionNoEncontrada, "La resolución de designación indicada no existe.");
        }

        var parametroVigencia = await parametrosVigentes
            .ObtenerVigente(CodigoParametroVigenciaOc, fechaOperativa, ct)
            .ConfigureAwait(false);
        if (parametroVigencia is null)
        {
            return Error.Funcional(
                CodigoErrorParametroFaltante,
                $"No existe un parámetro normativo vigente para {CodigoParametroVigenciaOc}.");
        }

        var mesesVigencia = checked((int)parametroVigencia.Valor);
        var nuevo = OficialCumplimiento.Designar(
            Guid.CreateVersion7(),
            contraparteId,
            datos.Modalidad,
            datos.Calidad,
            datos.ResolucionDesignacionId,
            datos.NumeroCalificacionSeps,
            datos.FechaCalificacion,
            mesesVigencia,
            datos.CodigoUafe,
            datos.HorasCapacitacionPla,
            datos.FechaVerificacionImpedimentos);
        if (nuevo.EsFallo)
        {
            return nuevo.Error;
        }

        if (datos.SepararOficialAnterior)
        {
            var vigente = await oficiales.ObtenerVigente(tx, ct).ConfigureAwait(false);
            if (vigente is not null)
            {
                var sep = vigente.Separar(datos.FechaSeparacionAnterior ?? fechaOperativa);
                if (sep.EsFallo)
                {
                    return sep.Error;
                }

                await oficiales.ActualizarSeparacion(tx, vigente, ct).ConfigureAwait(false);
            }
        }

        // Si ya existe un oficial vigente y no se solicitó separación previa, el disparador
        // trg_pla_oficial_cumplimiento__uno_vigente protege la invariante devolviendo E-PLA-002.
        await oficiales.Insertar(tx, nuevo.Valor, ct).ConfigureAwait(false);
        return (nuevo.Valor, mesesVigencia);
    }

    private async Task<(DateOnly? FechaProximaRevision, string? Recordatorio)> ConstruirRecordatorioNormativo(
        ITransaccionUnidadDeTrabajo tx,
        OficialCumplimiento oficial,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var avisos = new List<string>();
        if (oficial.VigenciaHasta is { } vigenciaHasta && vigenciaHasta < fechaOperativa)
        {
            avisos.Add($"Recordatorio clase B: la calificación SEPS del oficial venció el {vigenciaHasta:yyyy-MM-dd}.");
        }

        DateOnly? proximaRevision = null;
        var parametroManual = await parametrosVigentes
            .ObtenerVigente(CodigoParametroMesesManual, fechaOperativa, ct)
            .ConfigureAwait(false);
        var ultimaRevision = await planes.ObtenerFechaUltimaRevisionManualPla(tx, ct).ConfigureAwait(false);
        if (parametroManual is not null && ultimaRevision is not null)
        {
            var mesesRevision = checked((int)parametroManual.Valor);
            proximaRevision = ultimaRevision.Value.AddMonths(mesesRevision);
            if (proximaRevision.Value < fechaOperativa)
            {
                avisos.Add($"Recordatorio clase B: corresponde revisar el Manual PLA (última revisión {ultimaRevision.Value:yyyy-MM-dd}, ciclo {mesesRevision} meses).");
            }
        }

        return (proximaRevision, avisos.Count == 0 ? null : string.Join(" ", avisos));
    }

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed class EstrategiaRegistrarOficial(
        ServicioPlanificarYCapacitarEnPrevencion servicio,
        RegistrarOficialCumplimientoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<OficialRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarOficial;

        public string EntidadTabla => TablaOficialCumplimiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<OficialRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistrarOficial(transaccion, comando, huella, ct);

        public Resultado<OficialRegistradoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<OficialRegistradoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaPlanificar(
        ServicioPlanificarYCapacitarEnPrevencion servicio,
        PlanificarAnioComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<PlanAnualPlaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionPlanificar;

        public string EntidadTabla => TablaPlanAnual;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PlanAnualPlaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarPlanificar(transaccion, comando, huella, ct);

        public Resultado<PlanAnualPlaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<PlanAnualPlaDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaCapacitar(
        ServicioPlanificarYCapacitarEnPrevencion servicio,
        CapacitarPrevencionComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<CapacitacionPlaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionCapacitar;

        public string EntidadTabla => TablaCapacitacion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarEscritura(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CapacitacionPlaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCapacitar(transaccion, comando, huella, ct);

        public Resultado<CapacitacionPlaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<CapacitacionPlaDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
