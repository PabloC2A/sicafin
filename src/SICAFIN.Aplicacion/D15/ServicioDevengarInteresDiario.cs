using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ProcesosProgramados;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Ahorro;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.D15;

/// <summary>Comando para devengar interés diario de ahorro (<c>CU-D15.1</c>, <c>SCRUM-59</c>).</summary>
public sealed record DevengarInteresDiarioComando(
    Guid ComandoId,
    DateOnly Fecha);

/// <summary>Resultado consolidado del devengamiento diario (<c>CU-D15.1</c>, <c>SCRUM-59</c>).</summary>
public sealed record DevengarInteresDiarioDto(
    DateOnly Fecha,
    int BaseDiasAnio,
    int CuentasEvaluadas,
    int DevengosRegistrados,
    int DevengosOmitidosYaExistentes,
    long TotalInteresMillonesimasCentavo);

/// <summary>
/// Caso de uso <c>CU-D15.1 Devengar interés diario</c> (<c>SCRUM-59</c>, JPRF L. I Cap. X Art. 45):
/// calcula el interés diario en millonésimas de centavo usando <c>BASE_DIAS_ANIO</c> vigente en
/// <c>reg_parametro_normativo</c>, evita sesgo de redondeo diario (CA-4) y es idempotente por día (CA-2, CA-7).
/// </summary>
public sealed class ServicioDevengarInteresDiario(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IParametrosVigentes parametros,
    IProcesosFinancierosRepositorio financieros)
{
    public const string PermisoDevengarInteres = "d15.devengar_interes_diario";
    private const string Operacion = "D15.DevengarInteresDiario";
    private const string TablaEntidad = "aho_interes_ahorro_diario";

    /// <summary>Ejecuta el devengamiento diario de intereses para todas las cuentas activas.</summary>
    public Task<RespuestaAplicacion<DevengarInteresDiarioDto>> DevengarDia(
        DevengarInteresDiarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada o del reloj del sistema para devengar interés diario."));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7."));
        }

        if (comando.Fecha == default)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<DevengarInteresDiarioDto>(
                "E-AHO-DEVENGO-FECHA",
                "La fecha del devengamiento diario es obligatoria."));
        }

        return ejecutor.EjecutarParaServicio(
            new EstrategiaDevengar(this, comando, actorId),
            ct);
    }

    private async Task<Resultado<SalidaComando<DevengarInteresDiarioDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        DevengarInteresDiarioComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (!sesion.EsSistema)
        {
            var ryp = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            if (!ryp.Permisos.Contains(PermisoDevengarInteres, StringComparer.Ordinal))
            {
                return Error.Funcional("E-SEG-PERMISO-DENEGADO", $"El usuario no cuenta con el permiso {PermisoDevengarInteres}.");
            }
        }

        var baseRes = await parametros.BaseDiasAnio(comando.Fecha, ct).ConfigureAwait(false);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        if (baseRes.Valor is not { } baseDias || baseDias <= 0)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                "No existe un parámetro BASE_DIAS_ANIO vigente y positivo para la fecha indicada.");
        }

        var cuentas = await financieros.ListarCuentasActivasConTasaVigente(tx, comando.Fecha, ct).ConfigureAwait(false);
        var registrados = 0;
        var omitidos = 0;
        long totalMillonesimas = 0;
        Guid? primerId = null;

        foreach (var cuenta in cuentas)
        {
            if (await financieros.ExisteDevengoDiario(tx, cuenta.CuentaAhorroId, comando.Fecha, ct).ConfigureAwait(false))
            {
                omitidos++;
                continue;
            }

            if (cuenta.TasaNominalAnualMillonesimas <= 0)
            {
                continue;
            }

            var calc = MotorInteres.DevengarDia(
                Dinero.DeCentavos(cuenta.SaldoContableCentavos),
                Tasa.DeMillonesimas(cuenta.TasaNominalAnualMillonesimas),
                baseDias);
            if (calc.EsFallo)
            {
                return calc.Error;
            }

            var devengoId = Guid.CreateVersion7();
            primerId ??= devengoId;
            await financieros.InsertarDevengoDiario(
                tx,
                new DevengoDiarioEntrada(
                    devengoId,
                    cuenta.CuentaAhorroId,
                    comando.Fecha,
                    cuenta.SaldoContableCentavos,
                    cuenta.TasaNominalAnualMillonesimas,
                    baseDias,
                    calc.Valor.InteresMillonesimasCentavo),
                ct).ConfigureAwait(false);

            registrados++;
            totalMillonesimas += calc.Valor.InteresMillonesimasCentavo;
        }

        var dto = new DevengarInteresDiarioDto(
            comando.Fecha,
            baseDias,
            cuentas.Count,
            registrados,
            omitidos,
            totalMillonesimas);
        return new SalidaComando<DevengarInteresDiarioDto>((primerId ?? comando.ComandoId).ToString("D"), dto);
    }

    private sealed class EstrategiaDevengar(
        ServicioDevengarInteresDiario dueño,
        DevengarInteresDiarioComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<DevengarInteresDiarioDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => ServicioDevengarInteresDiario.Operacion;
        public string EntidadTabla => TablaEntidad;

        public Task<Resultado<SalidaComando<DevengarInteresDiarioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo tx,
            CancellationToken ct) =>
            dueño.EjecutarEnTransaccionAsync(tx, comando, actorId, ct);
    }
}
