using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Registro vigente de <c>reg_parametro_normativo</c> a una fecha operativa.</summary>
public sealed record ParametroVigente(
    Guid ParametroId,
    string Codigo,
    long Valor,
    string Unidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>
/// Puerto de consulta de parámetros regulatorios parametrizados en <c>reg_parametro_normativo</c>
/// según fecha de negocio.
/// </summary>
public interface IParametrosVigentes
{
    /// <summary>Devuelve el parámetro vigente para <paramref name="codigo"/> y <paramref name="fecha"/>, o <c>null</c>.</summary>
    Task<ParametroVigente?> ObtenerVigente(string codigo, DateOnly fecha, CancellationToken ct = default);

    /// <summary>Tope de activos permitido para el grupo de la caja, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Dinero?>> TopeActivos(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Porcentaje máximo de crédito por socio, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Tasa?>> PctMaxCreditoSocio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Porcentaje máximo de ahorro por socio, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Tasa?>> PctMaxAhorroSocio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Umbral monetario del reporte RESU, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Dinero?>> UmbralResu(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Umbral de licitud de fondos en efectivo, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Dinero?>> UmbralLicitud(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Monto máximo en efectivo permitido en ventanilla, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<Dinero?>> EfectivoMaximo(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Ventana en días para acumulados de umbrales PLA/RESU, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<int?>> DiasAcumuladoUmbral(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Indica si la comparación del tope RESU incluye la igualdad (<c>&gt;=</c>), éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<bool?>> TopeResuInclusivo(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Base de días del año para devengamiento de intereses, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<int?>> BaseDiasAnio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Meses sin movimiento para declarar inactividad de cuenta, éxito con <c>null</c> sin vigencia o error técnico ante unidad incompatible.</summary>
    Task<Resultado<int?>> MesesInactividad(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Indica si está activo el régimen de arranque del límite de ahorro por socio (<c>LIM5_REGIMEN_ARRANQUE</c>).</summary>
    Task<Resultado<bool?>> Lim5RegimenArranque(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<bool?>.Exito(null));

    /// <summary>Mínimo de socios con saldo exigido para salir del régimen de arranque (<c>LIM5_MIN_SOCIOS_CON_SALDO</c>).</summary>
    Task<Resultado<int?>> Lim5MinSociosConSaldo(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<int?>.Exito(null));

    /// <summary>Mínimo de depósitos totales exigido para salir del régimen de arranque (<c>LIM5_MIN_TOTAL_DEPOSITOS</c>).</summary>
    Task<Resultado<Dinero?>> Lim5MinTotalDepositos(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Dinero?>.Exito(null));

    /// <summary>Días de mora para iniciar la etapa judicial de cobranza (<c>DIAS_MORA_JUDICIAL</c>).</summary>
    Task<Resultado<int?>> DiasMoraJudicial(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<int?>.Exito(null));

    /// <summary>Plazo máximo en días para atender solicitudes de suspensión de datos personales (<c>PLAZO_SUSPENSION_DATOS</c>).</summary>
    Task<Resultado<int?>> PlazoSuspensionDatos(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<int?>.Exito(null));

    /// <summary>Porcentaje mínimo de reserva legal sobre excedentes (<c>RESERVA_EXCEDENTES_PCT</c>).</summary>
    Task<Resultado<Tasa?>> ReservaExcedentesPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Porcentaje de aporte personal al IESS (<c>IESS_APORTE_PERSONAL_PCT</c>).</summary>
    Task<Resultado<Tasa?>> IessAportePersonalPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Porcentaje de aporte patronal al IESS (<c>IESS_APORTE_PATRONAL_PCT</c>).</summary>
    Task<Resultado<Tasa?>> IessAportePatronalPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Salario básico unificado vigente (<c>SALARIO_BASICO_UNIFICADO</c>).</summary>
    Task<Resultado<Dinero?>> SalarioBasicoUnificado(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Dinero?>.Exito(null));

    /// <summary>Porcentaje mensual de provisión del décimo tercer sueldo (<c>DECIMO_TERCERO_PCT</c>).</summary>
    Task<Resultado<Tasa?>> DecimoTerceroPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Porcentaje mensual de fondos de reserva (<c>FONDO_RESERVA_PCT</c>).</summary>
    Task<Resultado<Tasa?>> FondoReservaPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Meses de servicio requeridos para percibir fondos de reserva (<c>MESES_CARENCIA_FONDO_RESERVA</c>).</summary>
    Task<Resultado<int?>> MesesCarenciaFondoReserva(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<int?>.Exito(null));

    /// <summary>Porcentaje mensual de provisión de vacaciones (<c>PROVISION_VACACIONES_PCT</c>).</summary>
    Task<Resultado<Tasa?>> ProvisionVacacionesPct(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>Porcentaje máximo de descuento permitido en rol de pagos (<c>PCT_MAX_DESCUENTO_ROL</c>).</summary>
    Task<Resultado<Tasa?>> PctMaxDescuentoRol(DateOnly fecha, CancellationToken ct = default) =>
        Task.FromResult(Resultado<Tasa?>.Exito(null));

    /// <summary>
    /// Resuelve <c>BASE_DIAS_ANIO</c> y los 4 tramos de recargo de mora vigentes para <paramref name="fecha"/>.
    /// </summary>
    async Task<Resultado<(TramosRecargoMora Tramos, int BaseDiasAnio)>> ObtenerParametrosMora(
        DateOnly fecha,
        CancellationToken ct = default)
    {
        var baseDiasRes = await BaseDiasAnio(fecha, ct).ConfigureAwait(false);
        if (baseDiasRes.EsFallo)
        {
            return baseDiasRes.Error;
        }

        if (baseDiasRes.Valor is not { } baseDias || baseDias <= 0)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-BASE-DIAS",
                "No existe el parámetro vigente BASE_DIAS_ANIO para liquidar mora.");
        }

        var t1Res = await LeerTasaMoraAsync("RECARGO_MORA_1_15", fecha, ct).ConfigureAwait(false);
        if (t1Res.EsFallo)
        {
            return t1Res.Error;
        }

        var t2Res = await LeerTasaMoraAsync("RECARGO_MORA_16_30", fecha, ct).ConfigureAwait(false);
        if (t2Res.EsFallo)
        {
            return t2Res.Error;
        }

        var t3Res = await LeerTasaMoraAsync("RECARGO_MORA_31_60", fecha, ct).ConfigureAwait(false);
        if (t3Res.EsFallo)
        {
            return t3Res.Error;
        }

        var t4Res = await LeerTasaMoraAsync("RECARGO_MORA_MAS_60", fecha, ct).ConfigureAwait(false);
        if (t4Res.EsFallo)
        {
            return t4Res.Error;
        }

        return (new TramosRecargoMora(t1Res.Valor, t2Res.Valor, t3Res.Valor, t4Res.Valor), baseDias);
    }

    private async Task<Resultado<Tasa>> LeerTasaMoraAsync(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Error.Tecnico(
                "E-REG-PARAMETRO-MORA",
                $"No existe el parámetro normativo vigente «{codigo}» para liquidar interés de mora.");
        }

        return parametro.Unidad switch
        {
            "PORCENTAJE_CENTESIMAS" => Tasa.DeCentesimasDePorcentaje(parametro.Valor),
            "MILLONESIMAS" => Tasa.DeMillonesimas(parametro.Valor),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{codigo}» tiene unidad «{parametro.Unidad}» incompatible."),
        };
    }
}
