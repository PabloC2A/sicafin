using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Reportes;

/// <summary>Tipo de renglón dentro de un reporte emitido (<c>rep_reporte_emitido_linea.tipo</c>).</summary>
public enum TipoLineaReporteEmitido
{
    Cuenta,
    Indicador,
    Operacion,
    Cuadre,
}

/// <summary>Resultado de una verificación de cuadre contable (<c>rep_reporte_emitido_linea.resultado</c>).</summary>
public enum ResultadoCuadreLinea
{
    Cuadra,
    NoCuadra,
}

/// <summary>Renglón inmutable de un reporte emitido (<c>rep_reporte_emitido_linea</c>).</summary>
public sealed record LineaReporteEmitido(
    Guid ReporteEmitidoId,
    int Linea,
    TipoLineaReporteEmitido Tipo,
    Guid? CuentaContableId,
    Guid? IndicadorId,
    Guid? ReglaCuadreId,
    Guid? TransaccionId,
    Guid? SocioId,
    long ValorCentavos,
    long? Numerador,
    long? Denominador,
    long? TasaMillonesimas,
    long? ValorContableCentavos,
    long DiferenciaCentavos,
    long? UmbralAplicadoCentavos,
    ResultadoCuadreLinea? ResultadoCuadre)
{
    public static Resultado<LineaReporteEmitido> CrearCuenta(
        Guid reporteEmitidoId,
        int linea,
        Guid cuentaContableId,
        long valorCentavos)
    {
        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (linea < 0)
        {
            return Error.Funcional("E-REP-LINEA-ORDEN", "El número de línea debe ser mayor o igual a cero.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-CUENTA", "La cuenta contable es obligatoria para un renglón de cuenta.");
        }

        return new LineaReporteEmitido(
            reporteEmitidoId,
            linea,
            TipoLineaReporteEmitido.Cuenta,
            cuentaContableId,
            null,
            null,
            null,
            null,
            valorCentavos,
            null,
            null,
            null,
            null,
            0L,
            null,
            null);
    }

    public static Resultado<LineaReporteEmitido> CrearCuadre(
        Guid reporteEmitidoId,
        int linea,
        Guid reglaCuadreId,
        long valorReportadoCentavos,
        long valorContableCentavos,
        long toleranciaCentavos)
    {
        if (reporteEmitidoId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-ID", "El identificador del reporte emitido es obligatorio.");
        }

        if (linea < 0)
        {
            return Error.Funcional("E-REP-LINEA-ORDEN", "El número de línea debe ser mayor o igual a cero.");
        }

        if (reglaCuadreId == Guid.Empty)
        {
            return Error.Funcional("E-REP-LINEA-REGLA", "La regla de cuadre es obligatoria para un renglón de cuadre.");
        }

        var diferenciaExacta = (Int128)valorReportadoCentavos - valorContableCentavos;
        if (toleranciaCentavos is < 0 or > Dinero.MaximoCentavos
            || !Dinero.DeCentavos(valorReportadoCentavos).EstaEnRangoPermitido
            || !Dinero.DeCentavos(valorContableCentavos).EstaEnRangoPermitido
            || Int128.Abs(diferenciaExacta) > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-REP-LINEA-RANGO", "Indique importes en rango y una tolerancia no negativa.");
        }

        var diferencia = checked((long)diferenciaExacta);
        var cuadra = Int128.Abs(diferenciaExacta) <= toleranciaCentavos;

        return new LineaReporteEmitido(
            reporteEmitidoId,
            linea,
            TipoLineaReporteEmitido.Cuadre,
            null,
            null,
            reglaCuadreId,
            null,
            null,
            valorReportadoCentavos,
            null,
            null,
            null,
            valorContableCentavos,
            diferencia,
            null,
            cuadra ? ResultadoCuadreLinea.Cuadra : ResultadoCuadreLinea.NoCuadra);
    }

    public string TipoComoTexto() => Tipo switch
    {
        TipoLineaReporteEmitido.Cuenta => "CUENTA",
        TipoLineaReporteEmitido.Indicador => "INDICADOR",
        TipoLineaReporteEmitido.Operacion => "OPERACION",
        TipoLineaReporteEmitido.Cuadre => "CUADRE",
        _ => throw new InvalidOperationException($"Tipo de línea no soportado: {Tipo}."),
    };

    public string? ResultadoComoTexto() => ResultadoCuadre switch
    {
        ResultadoCuadreLinea.Cuadra => "CUADRA",
        ResultadoCuadreLinea.NoCuadra => "NO_CUADRA",
        null => null,
        _ => throw new InvalidOperationException($"Resultado de cuadre no soportado: {ResultadoCuadre}."),
    };
}
