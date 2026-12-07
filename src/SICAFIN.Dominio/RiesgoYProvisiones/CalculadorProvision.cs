using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RiesgoYProvisiones;

/// <summary>
/// Renglón resumido de cobertura de provisión por categoría o agrupación de activos de riesgo
/// (<c>SCRUM-100</c>, <c>CU-D7.3</c>).
/// </summary>
public sealed record RenglonCoberturaProvision(
    string TipoActivo,
    string? Categoria,
    string Agrupacion,
    Dinero ProvisionRequerida,
    Dinero ProvisionMinima,
    Dinero ProvisionConstituida)
{
    /// <summary>Ajuste mínimo faltante en el renglón sin compensar excedentes de otras bandas.</summary>
    public Dinero AjusteRequerido => CalculadorProvision.AjusteRequerido(ProvisionMinima, ProvisionConstituida);

    /// <summary>Diferencia algebraica entre la provisión constituida y la requerida.</summary>
    public Dinero Diferencia => ProvisionConstituida - ProvisionRequerida;
}

/// <summary>
/// Calculadora exacta de base de provisión, provisión requerida, provisión mínima y ajustes por banda
/// en aritmética entera (<c>long</c> centavos y millonésimas de porcentaje con
/// <see cref="MidpointRounding.AwayFromZero"/>; <c>SCRUM-97</c>, <c>SCRUM-99</c>, <c>SCRUM-100</c>).
/// </summary>
public static class CalculadorProvision
{
    /// <summary>Escala de 100 % en <c>cre_matriz_calificacion</c> y <c>cre_politica_provision</c> (<c>1_000_000</c> = 1 %).</summary>
    public const long EscalaCienPorCiento = 100_000_000L;

    /// <summary>Escala de 100 % en <c>reg_parametro_normativo</c> con unidad <c>PORCENTAJE_CENTESIMAS</c> (<c>10_000</c> = 100 %).</summary>
    public const long EscalaCentesimasCienPorCiento = 10_000L;

    /// <summary>
    /// Calcula la base de provisión de un crédito: <c>saldo_total - cobertura_autoliquidable</c>
    /// (<c>SCRUM-97 CA-3</c>).
    /// </summary>
    public static Resultado<Dinero> Base(Dinero saldoTotal, Dinero coberturaAutoliquidable)
    {
        if (saldoTotal.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-BASE",
                "El saldo total del crédito no puede ser negativo para calcular la base de provisión.");
        }

        if (coberturaAutoliquidable.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-BASE",
                "La cobertura autoliquidable no puede ser negativa.");
        }

        if (coberturaAutoliquidable.Centavos > saldoTotal.Centavos)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-BASE",
                "La cobertura autoliquidable no puede superar el saldo total del crédito.");
        }

        return Dinero.DeCentavos(checked(saldoTotal.Centavos - coberturaAutoliquidable.Centavos));
    }

    /// <summary>
    /// Calcula la provisión requerida aplicando el porcentaje de la política en escala de
    /// <c>cre_politica_provision</c> (<c>1_000_000</c> = 1 %, <c>100_000_000</c> = 100 %) con redondeo
    /// <see cref="MidpointRounding.AwayFromZero"/> (<c>SCRUM-97 CA-3</c>).
    /// </summary>
    public static Resultado<Dinero> Requerida(Dinero baseProvision, long pctProvisionMillonesimasPct)
    {
        if (baseProvision.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-BASE",
                "La base de provisión no puede ser negativa.");
        }

        if (pctProvisionMillonesimasPct < 0 || pctProvisionMillonesimasPct > EscalaCienPorCiento)
        {
            return Error.Funcional(
                CodigosError.Cre005,
                "El porcentaje de provisión debe estar entre 0 % y 100 %.");
        }

        if (baseProvision.Centavos == 0 || pctProvisionMillonesimasPct == 0)
        {
            return Dinero.Cero;
        }

        var producto = checked((decimal)baseProvision.Centavos * pctProvisionMillonesimasPct);
        var redondeado = Math.Round(producto / EscalaCienPorCiento, 0, MidpointRounding.AwayFromZero);
        return Dinero.DeCentavos(checked((long)redondeado));
    }

    /// <summary>
    /// Calcula la provisión mínima exigible aplicando el parámetro normativo
    /// <c>PCT_CONSTITUCION_PROVISION</c> expresado en centésimas de porcentaje (<c>10_000</c> = 100 %).
    /// </summary>
    public static Resultado<Dinero> Minima(Dinero provisionRequerida, long pctConstitucionCentesimas)
    {
        if (provisionRequerida.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-MINIMA",
                "La provisión requerida no puede ser negativa.");
        }

        if (pctConstitucionCentesimas < 0 || pctConstitucionCentesimas > EscalaCentesimasCienPorCiento)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-MINIMA",
                "El porcentaje de constitución de provisión debe estar entre 0 % y 100 %.");
        }

        if (provisionRequerida.Centavos == 0 || pctConstitucionCentesimas == 0)
        {
            return Dinero.Cero;
        }

        if (pctConstitucionCentesimas == EscalaCentesimasCienPorCiento)
        {
            return provisionRequerida;
        }

        var tasa = Tasa.DeCentesimasDePorcentaje(pctConstitucionCentesimas);
        return provisionRequerida.AplicarTasa(tasa);
    }

    /// <summary>
    /// Calcula el ajuste requerido por banda sin compensar excesos de otras categorías:
    /// <c>max(0, provisionMinima - provisionConstituida)</c> (<c>SCRUM-100</c>).
    /// </summary>
    public static Dinero AjusteRequerido(Dinero provisionMinima, Dinero provisionConstituida)
    {
        var faltante = checked(provisionMinima.Centavos - provisionConstituida.Centavos);
        return faltante > 0 ? Dinero.DeCentavos(faltante) : Dinero.Cero;
    }

    /// <summary>
    /// Calcula la provisión por doceavos para bienes adjudicados en dación de pago (<c>BIEN_ADJUDICADO</c>):
    /// 0 % durante los primeros 12 meses de tenencia y 1/12 mensual adicional hasta alcanzar el 100 %.
    /// </summary>
    public static Resultado<Dinero> PorDoceavos(Dinero saldo, int mesesTenencia)
    {
        if (saldo.Centavos < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-DOCEAVOS",
                "El saldo del bien adjudicado no puede ser negativo.");
        }

        if (mesesTenencia < 0)
        {
            return Error.Funcional(
                "E-CRE-PROVISION-DOCEAVOS",
                "Los meses de tenencia del bien adjudicado no pueden ser negativos.");
        }

        if (saldo.Centavos == 0 || mesesTenencia <= 12)
        {
            return Dinero.Cero;
        }

        var doceavos = Math.Min(12, mesesTenencia - 12);
        if (doceavos == 12)
        {
            return saldo;
        }

        var producto = checked((decimal)saldo.Centavos * doceavos);
        var redondeado = Math.Round(producto / 12m, 0, MidpointRounding.AwayFromZero);
        return Dinero.DeCentavos(checked((long)redondeado));
    }

    /// <summary>
    /// Verifica la regla normativa de cobertura al 100 % por banda sin compensar excedentes entre categorías
    /// (<c>E-CRE-014</c>, <c>SCRUM-100 CA-1/CA-2</c>).
    /// </summary>
    public static Resultado ValidarCoberturaCienPorCiento(
        IReadOnlyList<RenglonCoberturaProvision> renglones,
        Dinero? montoAsientoProvisionAprobado)
    {
        ArgumentNullException.ThrowIfNull(renglones);

        if (renglones.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-INFORME-VACIO",
                "El informe de calificación requiere al menos un renglón de activos calificados.");
        }

        long totalAjusteRequerido = 0;
        foreach (var renglon in renglones)
        {
            if (renglon.ProvisionMinima.Centavos > renglon.ProvisionRequerida.Centavos)
            {
                return Error.Funcional(
                    "E-CRE-PROVISION-MINIMA",
                    "La provisión mínima de un renglón no puede superar la provisión requerida.");
            }

            totalAjusteRequerido = checked(totalAjusteRequerido + renglon.AjusteRequerido.Centavos);
        }

        if (totalAjusteRequerido == 0)
        {
            return Resultado.Exito();
        }

        if (montoAsientoProvisionAprobado is not { } montoAsiento ||
            montoAsiento.Centavos < totalAjusteRequerido)
        {
            return Error.Funcional(
                CodigosError.Cre014,
                "Cada categoría debe cubrir el 100 % de su provisión mínima; falta el asiento de provisión aprobado por la suma de los ajustes.");
        }

        return Resultado.Exito();
    }
}
