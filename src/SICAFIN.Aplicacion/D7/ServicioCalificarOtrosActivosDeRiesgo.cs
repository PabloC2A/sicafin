using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RiesgoYProvisiones;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RiesgoYProvisiones;

namespace SICAFIN.Aplicacion.D7;

/// <summary>Comando idempotente para calificar un activo de riesgo distinto de cartera (<c>SCRUM-99 / CU-D7.2</c>).</summary>
public sealed record CalificarOtroActivoComando(
    Guid ComandoId,
    DateOnly FechaCorte,
    string TipoActivo,
    Guid CuentaContableId,
    long SaldoCentavos,
    int DiasMora = 0,
    DateOnly? FechaExigibilidad = null,
    Guid? InversionId = null,
    Guid? DacionId = null,
    string? Referencia = null,
    string? CategoriaCualitativa = null,
    bool Exento = false,
    string? Fundamento = null,
    long? ProvisionConstituidaManualCentavos = null);

/// <summary>Proyección libre de dominio del resultado de calificación de otro activo de riesgo.</summary>
public sealed record CalificacionOtroActivoDto(
    Guid CalificacionActivoId,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    string TipoActivo,
    Guid CuentaContableId,
    Guid? InversionId,
    Guid? DacionId,
    string? Referencia,
    DateOnly? FechaExigibilidad,
    int DiasMora,
    string Categoria,
    Guid PoliticaProvisionId,
    bool Exento,
    string? Fundamento,
    long SaldoCentavos,
    long ProvisionRequeridaCentavos,
    long ProvisionConstituidaCentavos,
    bool CandidataACastigo,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D7.2 Calificar otros activos de riesgo</c> (<c>SCRUM-99</c>):
/// califica inversiones, cuentas por cobrar, bienes adjudicados u otros activos aplicando el método
/// normativo de su tipo y señalando como candidatas a castigo en categoría <c>E</c> con 100 % de provisión
/// a las cuentas por cobrar u otros activos sin vencimiento o con más de <c>DIAS_ALERTA_CASTIGO</c> días.
/// </summary>
public sealed class ServicioCalificarOtrosActivosDeRiesgo(
    EjecutorComandoIdempotente ejecutor,
    IRiesgoYProvisionesRepositorio repositorio,
    IAsientoContableRepositorio asientos,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    public const string RolContador = "CONTADOR";
    public const string PermisoCalificarOtrosActivos = "d7.calificar_otros_activos_de_riesgo";
    public const string OperacionCalificarActivo = "D7.CalificarOtroActivo";

    private const string TablaCalificacionActivo = "cre_calificacion_activo";
    private const string CodigoParametroDiasAlertaCastigo = "DIAS_ALERTA_CASTIGO";

    private readonly IRiesgoYProvisionesRepositorio _repositorio = repositorio;
    private readonly IAsientoContableRepositorio _asientos = asientos;
    private readonly IParametrosVigentes _parametrosVigentes = parametrosVigentes;
    private readonly MotorCalificacion _motor = new();

    /// <summary>Califica y registra la provisión de un activo de riesgo distinto de cartera.</summary>
    public Task<RespuestaAplicacion<CalificacionOtroActivoDto>> CalificarActivo(
        CalificarOtroActivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<CalificacionOtroActivoDto>(actor.Error));
        }

        var huella = CalcularHuella(new
        {
            comando.FechaCorte,
            TipoActivo = comando.TipoActivo?.Trim().ToUpperInvariant(),
            comando.CuentaContableId,
            comando.SaldoCentavos,
            comando.DiasMora,
            comando.FechaExigibilidad,
            comando.InversionId,
            comando.DacionId,
            Referencia = string.IsNullOrWhiteSpace(comando.Referencia) ? null : comando.Referencia.Trim(),
            Categoria = string.IsNullOrWhiteSpace(comando.CategoriaCualitativa) ? null : comando.CategoriaCualitativa.Trim().ToUpperInvariant(),
            comando.Exento,
            Fundamento = string.IsNullOrWhiteSpace(comando.Fundamento) ? null : comando.Fundamento.Trim(),
            comando.ProvisionConstituidaManualCentavos,
        });

        return ejecutor.EjecutarParaServicio(
            new EstrategiaCalificarActivo(this, comando, actor.Valor, huella),
            ct);
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        if (!sesion.Autenticada ||
            sesion.EsSistema ||
            sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para calificar otros activos de riesgo.");
        }

        if (comandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        return actorId;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoCalificarOtrosActivos, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso d7.calificar_otros_activos_de_riesgo para esta operación.");
        }

        return Resultado.Exito();
    }

    private static string CalcularHuella<T>(T carga) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(carga)));

    private sealed class EstrategiaCalificarActivo(
        ServicioCalificarOtrosActivosDeRiesgo padre,
        CalificarOtroActivoComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<CalificacionOtroActivoDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionCalificarActivo;
        public string EntidadTabla => TablaCalificacionActivo;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => padre.AutorizarContadorAsync(tx, actorId, ct);

        public Resultado<CalificacionOtroActivoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<CalificacionOtroActivoDto>();
            if (!string.Equals(previo.Huella, huella, StringComparison.Ordinal))
            {
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para calificar otro activo distinto.");
            }

            return previo;
        }

        public async Task<Resultado<SalidaComando<CalificacionOtroActivoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct = default)
        {
            var periodo = await padre._asientos.ObtenerPeriodoParaFecha(tx, comando.FechaCorte, ct).ConfigureAwait(false);
            if (periodo is null || !periodo.EstaAbierto)
            {
                return Error.Funcional(
                    CodigosError.Con008,
                    "No existe un periodo contable abierto para la fecha de corte indicada.");
            }

            var parametroDias = await padre._parametrosVigentes
                .ObtenerVigente(CodigoParametroDiasAlertaCastigo, comando.FechaCorte, ct)
                .ConfigureAwait(false);
            if (parametroDias is null || parametroDias.Valor <= 0)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    "No existe un valor vigente del parámetro normativo DIAS_ALERTA_CASTIGO para la fecha de corte.");
            }

            var tipoNorm = comando.TipoActivo?.Trim().ToUpperInvariant() ?? string.Empty;
            var bandas = await padre._repositorio
                .ListarBandasVigentes(tx, tipoNorm, comando.FechaCorte, ct)
                .ConfigureAwait(false);

            var entrada = new EntradaCalificacionActivo(
                comando.FechaCorte,
                tipoNorm,
                comando.CuentaContableId,
                comando.InversionId,
                comando.DacionId,
                string.IsNullOrWhiteSpace(comando.Referencia) ? null : comando.Referencia.Trim(),
                comando.FechaExigibilidad,
                comando.DiasMora,
                comando.CategoriaCualitativa,
                comando.Exento,
                string.IsNullOrWhiteSpace(comando.Fundamento) ? null : comando.Fundamento.Trim(),
                Dinero.DeCentavos(comando.SaldoCentavos),
                comando.ProvisionConstituidaManualCentavos is { } manual ? Dinero.DeCentavos(manual) : null);

            var calificacionRes = padre._motor.CalificarActivo(entrada, bandas, checked((int)parametroDias.Valor));
            if (calificacionRes.EsFallo)
            {
                return calificacionRes.Error;
            }

            var cal = calificacionRes.Valor;
            var calificacionId = Guid.CreateVersion7();
            var registro = new CalificacionActivoRegistro(
                calificacionId,
                periodo.PeriodoContableId,
                comando.FechaCorte,
                cal.TipoActivo,
                comando.CuentaContableId,
                comando.InversionId,
                comando.DacionId,
                entrada.Referencia,
                comando.FechaExigibilidad,
                comando.DiasMora,
                cal.Categoria,
                cal.PoliticaProvisionId,
                cal.Exento,
                entrada.Fundamento,
                cal.Saldo.Centavos,
                cal.ProvisionRequerida.Centavos,
                cal.ProvisionConstituida.Centavos);

            await padre._repositorio.InsertarCalificacionActivo(tx, registro, ct).ConfigureAwait(false);

            var dto = new CalificacionOtroActivoDto(
                calificacionId,
                periodo.PeriodoContableId,
                comando.FechaCorte,
                cal.TipoActivo,
                comando.CuentaContableId,
                comando.InversionId,
                comando.DacionId,
                entrada.Referencia,
                comando.FechaExigibilidad,
                comando.DiasMora,
                cal.Categoria,
                cal.PoliticaProvisionId,
                cal.Exento,
                entrada.Fundamento,
                cal.Saldo.Centavos,
                cal.ProvisionRequerida.Centavos,
                cal.ProvisionConstituida.Centavos,
                cal.CandidataACastigo,
                huella);

            return new SalidaComando<CalificacionOtroActivoDto>(calificacionId.ToString("D"), dto);
        }
    }
}
