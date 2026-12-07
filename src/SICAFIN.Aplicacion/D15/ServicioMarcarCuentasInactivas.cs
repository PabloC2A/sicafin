using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.D15;

/// <summary>Comando para marcar cuentas de ahorro inactivas al cierre del mes (<c>CU-D15.8</c>, <c>SCRUM-143</c>).</summary>
public sealed record MarcarCuentasInactivasComando(
    Guid ComandoId,
    DateOnly? FechaCorte = null);

/// <summary>Resultado de la marcación de cuentas inactivas (<c>CU-D15.8</c>, <c>SCRUM-143</c>).</summary>
public sealed record MarcarCuentasInactivasDto(
    DateOnly FechaCorte,
    int MesesInactividadVigentes,
    int CuentasEvaluadas,
    int CuentasInactivadas,
    IReadOnlyList<Guid> CuentasInactivadasIds);

/// <summary>
/// Caso de uso <c>CU-D15.8 Marcar cuentas inactivas</c> (<c>SCRUM-143</c>, <c>ES-02</c>, SEPS Tabla 58):
/// lee el plazo vigente <c>MESES_INACTIVIDAD_CUENTA</c> vía <see cref="IParametrosVigentes"/> y marca
/// <c>INACTIVA</c> toda cuenta <c>ACTIVA</c> sin movimientos en ese plazo.
/// </summary>
public sealed class ServicioMarcarCuentasInactivas(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    IProcesosProgramadosRepositorio procesos,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional asignado a <c>CU-D15.8</c>.</summary>
    public const string PermisoMarcarCuentasInactivas = "d15.marcar_cuentas_inactivas";

    private const string Operacion = "D15.MarcarCuentasInactivas";
    private const string TablaEntidad = "aho_cuenta_ahorro";

    /// <summary>Ejecuta la marcación de cuentas inactivas en una sola unidad de trabajo idempotente.</summary>
    public Task<RespuestaAplicacion<MarcarCuentasInactivasDto>> MarcarInactivas(
        MarcarCuentasInactivasComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<MarcarCuentasInactivasDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para marcar cuentas inactivas."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<MarcarCuentasInactivasDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaMarcarInactivas(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<MarcarCuentasInactivasDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        MarcarCuentasInactivasComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!rolesYPermisos.Permisos.Contains(PermisoMarcarCuentasInactivas, StringComparer.Ordinal))
            {
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    $"El usuario no cuenta con el permiso {PermisoMarcarCuentasInactivas}.");
            }
        }

        var fechaCorte = comando.FechaCorte ?? DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);
        var mesesRes = await parametros.MesesInactividad(fechaCorte, ct).ConfigureAwait(false);
        if (mesesRes.EsFallo)
        {
            return mesesRes.Error;
        }

        if (mesesRes.Valor is not { } mesesInactividad || mesesInactividad <= 0)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe un parámetro MESES_INACTIVIDAD_CUENTA vigente y positivo para la fecha de corte.");
        }

        var cuentasActivas = await procesos.ListarCuentasActivasParaInactivacion(tx, ct).ConfigureAwait(false);
        var inactivadas = new List<Guid>();

        foreach (var cuenta in cuentasActivas)
        {
            var resultado = cuenta.Inactivar(fechaCorte, mesesInactividad);
            if (resultado.EsExito)
            {
                await procesos.ActualizarEstadoCuentaAhorro(tx, cuenta.CuentaAhorroId, "INACTIVA", ct).ConfigureAwait(false);
                inactivadas.Add(cuenta.CuentaAhorroId);
            }
        }

        var registroId = inactivadas.Count > 0 ? inactivadas[0].ToString("D") : comando.ComandoId.ToString("D");
        var dto = new MarcarCuentasInactivasDto(
            fechaCorte,
            mesesInactividad,
            cuentasActivas.Count,
            inactivadas.Count,
            inactivadas);

        return new SalidaComando<MarcarCuentasInactivasDto>(registroId, dto);
    }

    private sealed class EstrategiaMarcarInactivas(
        ServicioMarcarCuentasInactivas dueño,
        MarcarCuentasInactivasComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<MarcarCuentasInactivasDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioMarcarCuentasInactivas.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<MarcarCuentasInactivasDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueño.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
