using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Tipo de cálculo permitido por <c>per_concepto_cargo.tipo_valor</c> (<c>SCRUM-43</c>).</summary>
public enum TipoValorCargo
{
    /// <summary>Valor fijo en centavos de dólar.</summary>
    Fijo,

    /// <summary>Porcentaje expresado en millonésimas (<c>1_000_000</c> = 100 %).</summary>
    Porcentaje,
}

/// <summary>
/// Concepto de cargo parametrizado por resolución de órgano (<c>per_concepto_cargo</c>;
/// <c>SCRUM-43 / CU-D4.3 CA-5</c>).
/// </summary>
public sealed class ConceptoCargo
{
    /// <summary>Longitud máxima del código de concepto.</summary>
    public const int LongitudMaximaCodigo = 30;

    /// <summary>Valor monetario máximo permitido por el esquema SQLite en centavos.</summary>
    public const long ValorMaximoCentavos = Dinero.MaximoCentavos;

    /// <summary>Valor máximo de tasa porcentual equivalente al 100 % en millonésimas.</summary>
    public const long ValorMaximoMillonesimas = 1_000_000L;

    private ConceptoCargo(
        Guid conceptoId,
        string codigo,
        TipoValorCargo tipoValor,
        long valor,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid resolucionId)
    {
        ConceptoId = conceptoId;
        Codigo = codigo;
        TipoValor = tipoValor;
        Valor = valor;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        ResolucionId = resolucionId;
    }

    /// <summary>Identificador único del concepto de cargo (<c>per_concepto_cargo.concepto_id</c>).</summary>
    public Guid ConceptoId { get; }

    /// <summary>Código institucional normalizado del concepto.</summary>
    public string Codigo { get; }

    /// <summary>Tipo de valor aplicado (fijo o porcentaje).</summary>
    public TipoValorCargo TipoValor { get; }

    /// <summary>Valor en centavos (si es fijo) o en millonésimas (si es porcentaje).</summary>
    public long Valor { get; }

    /// <summary>Fecha de inicio de vigencia alineada con <c>ADR-036</c>.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de fin de vigencia cuando el concepto expira.</summary>
    public DateOnly? VigenteHasta { get; }

    /// <summary>Resolución del órgano que aprobó el concepto.</summary>
    public Guid ResolucionId { get; }

    /// <summary>
    /// Crea un concepto de cargo validando monto o porcentaje sin punto flotante y garantizando
    /// vigencia no retroactiva respecto a la fecha operativa (<c>ADR-036</c>).
    /// </summary>
    public static Resultado<ConceptoCargo> Crear(
        Guid conceptoId,
        string codigo,
        TipoValorCargo tipoValor,
        long valor,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateOnly fechaOperativa,
        Guid resolucionId)
    {
        if (conceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El identificador del concepto de cargo es obligatorio.");
        }

        var codigoLimpio = codigo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(codigoLimpio) || codigoLimpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional(
                "E-GOB-CONCEPTO-CODIGO",
                "El código del concepto de cargo es obligatorio y no debe superar 30 caracteres.");
        }

        if (!Enum.IsDefined(tipoValor))
        {
            return Error.Funcional("E-GOB-TIPO-VALOR-CARGO", "El tipo de valor del concepto de cargo no es válido.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-REQUERIDA",
                "El concepto de cargo debe vincularse a una resolución adoptada.");
        }

        if (tipoValor == TipoValorCargo.Fijo)
        {
            var monto = Dinero.DeCentavos(valor);
            if (monto.Centavos <= 0 || monto.Centavos > ValorMaximoCentavos)
            {
                return Error.Funcional(
                    "E-GOB-CONCEPTO-VALOR-INVALIDO",
                    "El monto fijo del concepto de cargo debe ser mayor a cero centavos.");
            }
        }
        else
        {
            var tasa = Tasa.DeMillonesimas(valor);
            if (tasa.Millonesimas <= 0 || tasa.Millonesimas > ValorMaximoMillonesimas)
            {
                return Error.Funcional(
                    "E-GOB-CONCEPTO-VALOR-INVALIDO",
                    "El porcentaje del concepto de cargo debe ubicarse entre 1 y 1 000 000 millonésimas.");
            }
        }

        if (vigenteDesde < fechaOperativa)
        {
            return Error.Funcional(
                "E-GOB-VIGENCIA-RETROACTIVA",
                "La fecha de inicio de vigencia del concepto no puede ser anterior a la fecha operativa.");
        }

        if (vigenteHasta.HasValue && vigenteHasta.Value < vigenteDesde)
        {
            return Error.Funcional(
                "E-GOB-VIGENCIA-RANGO-INVALIDO",
                "La fecha fin de vigencia no puede ser anterior a la fecha de inicio.");
        }

        return new ConceptoCargo(
            conceptoId,
            codigoLimpio,
            tipoValor,
            valor,
            vigenteDesde,
            vigenteHasta,
            resolucionId);
    }

    /// <summary>Reconstruye un concepto de cargo desde persistencia confiable.</summary>
    public static ConceptoCargo Reconstruir(
        Guid conceptoId,
        string codigo,
        TipoValorCargo tipoValor,
        long valor,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid resolucionId) =>
        new(conceptoId, codigo, tipoValor, valor, vigenteDesde, vigenteHasta, resolucionId);

    /// <summary>Indica si el concepto de cargo se encuentra vigente en la fecha operativa indicada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha != default
        && VigenteDesde <= fecha
        && (!VigenteHasta.HasValue || VigenteHasta.Value >= fecha);

    /// <summary>
    /// Calcula el valor monetario en centavos aplicable al cargo según sea <see cref="TipoValorCargo.Fijo"/>
    /// o <see cref="TipoValorCargo.Porcentaje"/> (<c>MidpointRounding.AwayFromZero</c>).
    /// </summary>
    public Resultado<Dinero> CalcularMonto(Dinero? baseCalculo = null)
    {
        if (TipoValor == TipoValorCargo.Fijo)
        {
            if (baseCalculo is not null)
            {
                return Error.Funcional(
                    "E-GOB-MONTO-BASE-NO-APLICA",
                    "Un concepto de cargo de valor fijo no admite un monto base de cálculo.");
            }

            if (Valor <= 0 || Valor > ValorMaximoCentavos)
            {
                return Error.Funcional(
                    "E-GOB-CONCEPTO-VALOR-INVALIDO",
                    "El monto fijo del concepto de cargo debe ser mayor a cero centavos.");
            }

            return Dinero.DeCentavos(Valor);
        }

        if (baseCalculo is null || baseCalculo.Value.Centavos <= 0)
        {
            return Error.Funcional(
                "E-GOB-MONTO-BASE-REQUERIDO",
                "Un concepto de cargo porcentual requiere un monto base positivo para calcular la multa.");
        }

        var tasa = Tasa.DeMillonesimas(Valor);
        if (tasa.Millonesimas <= 0 || tasa.Millonesimas > ValorMaximoMillonesimas)
        {
            return Error.Funcional(
                "E-GOB-CONCEPTO-VALOR-INVALIDO",
                "El porcentaje del concepto de cargo debe ubicarse entre 1 y 1 000 000 millonésimas.");
        }

        var calculado = baseCalculo.Value.AplicarTasa(tasa);
        if (calculado.Centavos <= 0 || calculado.Centavos > ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-GOB-CONCEPTO-VALOR-INVALIDO",
                "El monto calculado para el cargo al socio debe ser mayor a cero centavos y estar dentro del rango permitido.");
        }

        return calculado;
    }

    /// <summary>Convierte un literal persistido hacia <see cref="TipoValorCargo"/>.</summary>
    public static Resultado<TipoValorCargo> ParsearTipoValor(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "FIJO" => TipoValorCargo.Fijo,
            "PORCENTAJE" => TipoValorCargo.Porcentaje,
            _ => Error.Funcional("E-GOB-TIPO-VALOR-CARGO", "El tipo de valor del concepto de cargo no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>per_concepto_cargo.tipo_valor</c>.</summary>
    public string TipoValorComoTexto() => TipoValor switch
    {
        TipoValorCargo.Fijo => "FIJO",
        TipoValorCargo.Porcentaje => "PORCENTAJE",
        _ => throw new InvalidOperationException("Tipo de valor de cargo no soportado."),
    };
}
