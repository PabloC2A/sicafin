using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.D15;

/// <summary>Comando para reclasificar el grupo normativo de la caja al cierre del ejercicio (<c>CU-D15.5</c>, <c>SCRUM-115</c>).</summary>
public sealed record ReclasificarGrupoDeLaCajaComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    long? ActivosTotalesCentavos = null,
    Guid? AsientoCierreId = null,
    string? SegmentoSfps = null);

/// <summary>Resultado confirmado de la reclasificación del grupo de la caja (<c>CU-D15.5</c>, <c>SCRUM-115</c>).</summary>
public sealed record ReclasificacionGrupoDto(
    Guid InstitucionId,
    DateOnly FechaCorte,
    Guid GrupoId,
    string CodigoGrupo,
    long ActivosTotalesCentavos,
    long TopeActivosVigenteCentavos,
    bool SuperaTopeActivos,
    Guid? AlertaId,
    string? MensajeAlerta);

/// <summary>
/// Caso de uso <c>CU-D15.5 Reclasificar grupo de la caja</c> (<c>SCRUM-115</c>, SEPS-2025-0148, JPRF Art. 316):
/// verifica <c>TOPE_ACTIVOS</c> vigente en <c>reg_parametro_normativo</c>, calcula el grupo SEPS (<c>G1</c>/<c>G2</c>/<c>G3</c>),
/// actualiza <c>reg_historial_grupo</c> y genera alerta en <c>pla_alerta_lavado</c> cuando los activos superan el tope
/// para decisión humana del contador y representante legal (<c>DEC-43</c>, <c>N-09</c>).
/// </summary>
public sealed class ServicioReclasificarGrupoDeLaCaja(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    IProcesosProgramadosRepositorio procesos,
    IAlertaLavadoRepositorio alertasLavado)
{
    /// <summary>Permiso funcional asignado a <c>CU-D15.5</c>.</summary>
    public const string PermisoReclasificarGrupo = "d15.reclasificar_grupo_de_la_caja";

    private const string Operacion = "D15.ReclasificarGrupoDeLaCaja";
    private const string TablaEntidad = "reg_historial_grupo";

    /// <summary>Ejecuta la reclasificación del grupo de la caja en una unidad de trabajo idempotente.</summary>
    public Task<RespuestaAplicacion<ReclasificacionGrupoDto>> Reclasificar(
        ReclasificarGrupoDeLaCajaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ReclasificacionGrupoDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para reclasificar el grupo de la caja."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ReclasificacionGrupoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.FechaCorte == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ReclasificacionGrupoDto>(
                "E-REG-FECHA-CORTE",
                "La fecha de corte es obligatoria para reclasificar el grupo de la caja."));
        }

        if (comando.ActivosTotalesCentavos is < 0)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ReclasificacionGrupoDto>(
                "E-REG-ACTIVOS-INVALIDOS",
                "Los activos totales no pueden ser negativos."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaReclasificar(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<ReclasificacionGrupoDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        ReclasificarGrupoDeLaCajaComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoReclasificarGrupo, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    $"El usuario no cuenta con el permiso {PermisoReclasificarGrupo}.");
            }
        }

        var institucionId = await procesos.ObtenerInstitucionUnicaId(tx, ct).ConfigureAwait(false);
        if (institucionId is null)
        {
            return Error.Funcional(
                "E-REG-INSTITUCION-NO-CONFIGURADA",
                "No existe una institución configurada para reclasificar el grupo de la caja.");
        }

        var topeRes = await parametros.TopeActivos(comando.FechaCorte, ct).ConfigureAwait(false);
        if (topeRes.EsFallo)
        {
            return topeRes.Error;
        }

        if (topeRes.Valor is not { } topeActivos)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe un parámetro TOPE_ACTIVOS vigente en reg_parametro_normativo para la fecha de corte.");
        }

        var activosCentavos = comando.ActivosTotalesCentavos
            ?? await procesos.CalcularActivosTotalesAlCorte(tx, comando.FechaCorte, ct).ConfigureAwait(false);
        var activosTotales = Dinero.DeCentavos(activosCentavos);

        var evalTope = ValidadorLimites.VerificarTopeActivos(activosTotales, topeActivos);
        if (evalTope.EsFallo)
        {
            return evalTope.Error;
        }

        var grupos = await procesos.ListarGruposCaja(tx, ct).ConfigureAwait(false);
        var grupoCorrespondiente = grupos.FirstOrDefault(g => g.Corresponde(activosTotales));
        if (grupoCorrespondiente is null)
        {
            return Error.Funcional(
                "E-REG-GRUPO-NO-CONFIGURADO",
                "No existe un grupo normativo en reg_grupo_caja que cubra el total de activos informado.");
        }

        await procesos.RegistrarHistorialGrupo(
            tx,
            new HistorialGrupoEntrada(
                institucionId.Value,
                comando.FechaCorte,
                grupoCorrespondiente.GrupoId,
                activosTotales.Centavos,
                string.IsNullOrWhiteSpace(comando.SegmentoSfps) ? null : comando.SegmentoSfps.Trim(),
                comando.AsientoCierreId),
            ct).ConfigureAwait(false);

        var superaTope = evalTope.Valor.Nivel == NivelEvaluacionLimite.Bloqueado;
        Guid? alertaId = null;
        string? mensajeAlerta = null;

        if (superaTope)
        {
            mensajeAlerta =
                $"Alerta para contador y representante legal (JPRF Art. 316): los activos totales (USD {activosTotales}) "
                + $"superan el TOPE_ACTIVOS vigente (USD {topeActivos}); corresponde evaluar la adecuación de la caja.";

            var oficialId = await alertasLavado.ObtenerOficialCumplimientoVigente(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            if (oficialId is null)
            {
                return Error.Funcional(
                    "E-PLA-OFICIAL-NO-VIGENTE",
                    "No existe un oficial de cumplimiento vigente para registrar la alerta por superación de TOPE_ACTIVOS.");
            }

            var senalId = await procesos.ObtenerSenalAlertaParaTopeActivos(tx, ct).ConfigureAwait(false);
            if (senalId is null)
            {
                return Error.Tecnico(
                    "E-PLA-SENAL-NO-CONFIGURADA",
                    "No existe una señal de alerta configurada en pla_senal_alerta.");
            }

            var alerta = AlertaLavado.CrearPendiente(
                Guid.CreateVersion7(),
                contraparteId: null,
                senalId.Value,
                transaccionId: null,
                comando.FechaCorte,
                activosTotales,
                mensajeAlerta,
                oficialId.Value);
            if (alerta.EsFallo)
            {
                return alerta.Error;
            }

            await alertasLavado.Insertar(tx, alerta.Valor, ct).ConfigureAwait(false);
            alertaId = alerta.Valor.AlertaLavadoId;
        }

        var dto = new ReclasificacionGrupoDto(
            institucionId.Value,
            comando.FechaCorte,
            grupoCorrespondiente.GrupoId,
            grupoCorrespondiente.Codigo,
            activosTotales.Centavos,
            topeActivos.Centavos,
            superaTope,
            alertaId,
            mensajeAlerta);

        return new SalidaComando<ReclasificacionGrupoDto>(institucionId.Value.ToString("D"), dto);
    }

    private sealed class EstrategiaReclasificar(
        ServicioReclasificarGrupoDeLaCaja dueño,
        ReclasificarGrupoDeLaCajaComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<ReclasificacionGrupoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioReclasificarGrupoDeLaCaja.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<ReclasificacionGrupoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueño.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
