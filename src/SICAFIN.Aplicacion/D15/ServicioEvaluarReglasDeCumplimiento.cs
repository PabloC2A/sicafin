using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.D15;

/// <summary>Comando para evaluar las reglas de cumplimiento normativo vigentes (<c>CU-D15.6</c>, <c>SCRUM-117</c>).</summary>
public sealed record EvaluarReglasDeCumplimientoComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    string? Momento = null,
    Guid? ResponsableAlertaId = null,
    IReadOnlyDictionary<string, long>? ValoresMedidos = null);

/// <summary>Detalle individual de una regla de cumplimiento evaluada (<c>SCRUM-117</c>).</summary>
public sealed record EvaluacionReglaResultadoDto(
    Guid EvaluacionId,
    Guid ReglaId,
    string CodigoRegla,
    long ValorMedido,
    long ValorLimite,
    string Resultado,
    Guid? AlertaCumplimientoId);

/// <summary>Resumen consolidado de la evaluación mensual de reglas de cumplimiento (<c>CU-D15.6</c>, <c>SCRUM-117</c>).</summary>
public sealed record EvaluarReglasDeCumplimientoDto(
    DateOnly FechaCorte,
    int ReglasEvaluadas,
    int ReglasCumplidas,
    int ReglasIncumplidas,
    int AlertasGeneradas,
    IReadOnlyList<EvaluacionReglaResultadoDto> Detalle);

/// <summary>
/// Caso de uso <c>CU-D15.6 Evaluar reglas de cumplimiento</c> (<c>SCRUM-117</c>, <c>ES-19</c>):
/// evalúa cada regla vigente del grupo actual contra el valor vigente de su parámetro normativo,
/// registra evaluaciones inmutables en <c>reg_evaluacion_cumplimiento</c> y abre alertas en
/// <c>reg_alerta_cumplimiento</c> para el representante legal cuando existe incumplimiento.
/// </summary>
public sealed class ServicioEvaluarReglasDeCumplimiento(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IGrupoCajaRepositorio gruposCaja,
    IProcesosProgramadosRepositorio procesos,
    IAlertaCumplimientoRepositorio alertasCumplimiento,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional asignado a <c>CU-D15.6</c>.</summary>
    public const string PermisoEvaluarReglas = "d15.evaluar_reglas_de_cumplimiento";

    private const string Operacion = "D15.EvaluarReglasDeCumplimiento";
    private const string TablaEntidad = "reg_evaluacion_cumplimiento";

    /// <summary>Ejecuta la evaluación de reglas de cumplimiento en una unidad de trabajo idempotente.</summary>
    public Task<RespuestaAplicacion<EvaluarReglasDeCumplimientoDto>> EvaluarReglas(
        EvaluarReglasDeCumplimientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EvaluarReglasDeCumplimientoDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para evaluar reglas de cumplimiento."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EvaluarReglasDeCumplimientoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.FechaCorte == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EvaluarReglasDeCumplimientoDto>(
                "E-REG-FECHA-CORTE",
                "La fecha de corte es obligatoria para evaluar las reglas de cumplimiento."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaEvaluarReglas(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<EvaluarReglasDeCumplimientoDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        EvaluarReglasDeCumplimientoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoEvaluarReglas, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    $"El usuario no cuenta con el permiso {PermisoEvaluarReglas}.");
            }
        }

        string? momentoFiltro = null;
        if (!string.IsNullOrWhiteSpace(comando.Momento)
            && !string.Equals(comando.Momento.Trim(), "TODOS", StringComparison.OrdinalIgnoreCase))
        {
            var momRes = ReglaCumplimiento.ParsearMomento(comando.Momento);
            if (momRes.EsFallo)
            {
                return momRes.Error;
            }

            momentoFiltro = comando.Momento.Trim().ToUpperInvariant();
        }

        var grupoVigenteRes = await gruposCaja.ObtenerVigente(tx, ct).ConfigureAwait(false);
        Guid? grupoVigenteId = grupoVigenteRes.EsExito ? grupoVigenteRes.Valor?.GrupoId : null;

        var reglas = await procesos.ListarReglasParaEvaluacion(
            tx,
            grupoVigenteId,
            momentoFiltro,
            comando.FechaCorte,
            ct).ConfigureAwait(false);

        long? activosAlCorte = null;
        Guid? responsableResuelto = comando.ResponsableAlertaId;
        var detalle = new List<EvaluacionReglaResultadoDto>(reglas.Count);
        var cumplidas = 0;
        var incumplidas = 0;
        var alertasGeneradas = 0;
        var ahoraUtc = reloj.GetUtcNow();

        foreach (var item in reglas)
        {
            var valorMedido = await ResolverValorMedidoAsync(
                tx,
                item,
                comando.FechaCorte,
                comando.ValoresMedidos,
                () => activosAlCorte,
                v => activosAlCorte = v,
                ct).ConfigureAwait(false);

            var evaluacionRes = item.Regla.Evaluar(valorMedido, item.ValorLimiteVigente);
            if (evaluacionRes.EsFallo)
            {
                return evaluacionRes.Error;
            }

            var eval = evaluacionRes.Valor;
            var evaluacionId = Guid.CreateVersion7();

            await procesos.InsertarEvaluacionCumplimiento(
                tx,
                new EvaluacionCumplimientoEntrada(
                    evaluacionId,
                    item.Regla.ReglaId,
                    TransaccionId: null,
                    comando.FechaCorte,
                    eval.ValorMedido,
                    eval.ValorLimite,
                    eval.ResultadoTexto),
                ct).ConfigureAwait(false);

            Guid? alertaId = null;
            if (eval.Cumple)
            {
                cumplidas++;
            }
            else
            {
                incumplidas++;
                responsableResuelto ??= await procesos.ObtenerResponsableCumplimientoActivo(tx, ct).ConfigureAwait(false)
                    ?? (sesion.EsSistema ? null : actorId);

                if (responsableResuelto is not { } respId || respId == Guid.Empty)
                {
                    return Error.Funcional(
                        "E-REG-RESPONSABLE-CUMPLIMIENTO",
                        "No existe un usuario activo disponible para asignar la alerta de cumplimiento.");
                }

                var alertaRes = AlertaCumplimiento.CrearAbierta(
                    Guid.CreateVersion7(),
                    evaluacionId,
                    ahoraUtc,
                    respId,
                    $"Incumplimiento detectado en regla {item.Regla.Codigo}: valor medido {eval.ValorMedido} frente al límite {eval.ValorLimite}.");
                if (alertaRes.EsFallo)
                {
                    return alertaRes.Error;
                }

                await alertasCumplimiento.Insertar(tx, alertaRes.Valor, ct).ConfigureAwait(false);
                alertaId = alertaRes.Valor.AlertaCumplimientoId;
                alertasGeneradas++;
            }

            detalle.Add(new EvaluacionReglaResultadoDto(
                evaluacionId,
                item.Regla.ReglaId,
                item.Regla.Codigo,
                eval.ValorMedido,
                eval.ValorLimite,
                eval.ResultadoTexto,
                alertaId));
        }

        var registroId = detalle.Count > 0 ? detalle[0].EvaluacionId.ToString("D") : comando.ComandoId.ToString("D");
        var dto = new EvaluarReglasDeCumplimientoDto(
            comando.FechaCorte,
            reglas.Count,
            cumplidas,
            incumplidas,
            alertasGeneradas,
            detalle);

        return new SalidaComando<EvaluarReglasDeCumplimientoDto>(registroId, dto);
    }

    private async Task<long> ResolverValorMedidoAsync(
        ITransaccionUnidadDeTrabajo tx,
        ReglaCumplimientoConParametro item,
        DateOnly fechaCorte,
        IReadOnlyDictionary<string, long>? valoresMedidos,
        Func<long?> obtenerActivosCache,
        Action<long> guardarActivosCache,
        CancellationToken ct)
    {
        if (valoresMedidos is not null)
        {
            if (valoresMedidos.TryGetValue(item.Regla.Codigo, out var porCodigoRegla))
            {
                return porCodigoRegla;
            }

            if (valoresMedidos.TryGetValue(item.CodigoParametro, out var porCodigoParametro))
            {
                return porCodigoParametro;
            }
        }

        if (string.Equals(item.CodigoParametro, "TOPE_ACTIVOS", StringComparison.OrdinalIgnoreCase))
        {
            var cached = obtenerActivosCache();
            if (cached.HasValue)
            {
                return cached.Value;
            }

            var calculado = await procesos.CalcularActivosTotalesAlCorte(tx, fechaCorte, ct).ConfigureAwait(false);
            guardarActivosCache(calculado);
            return calculado;
        }

        return 0L;
    }

    private sealed class EstrategiaEvaluarReglas(
        ServicioEvaluarReglasDeCumplimiento dueño,
        EvaluarReglasDeCumplimientoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<EvaluarReglasDeCumplimientoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioEvaluarReglasDeCumplimiento.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<EvaluarReglasDeCumplimientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueño.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
