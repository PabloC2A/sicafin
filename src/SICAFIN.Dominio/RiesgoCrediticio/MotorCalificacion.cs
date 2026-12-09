using System.Diagnostics.CodeAnalysis;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.RiesgoCrediticio;

/// <summary>
/// Banda versionada vigente de <c>cre_matriz_calificacion</c> acoplada con su política interna
/// aprobada en <c>cre_politica_provision</c> (<c>N-02</c>; sin bandas fijas en el código).
/// </summary>
public sealed record BandaProvisionVigente(
    Guid MatrizCalificacionId,
    Guid PoliticaProvisionId,
    string TipoActivo,
    Guid? SegmentoId,
    string Categoria,
    string Metodo,
    int? DiasDesde,
    int? DiasHasta,
    long PctMinimo,
    long PctMaximo,
    long PctProvision,
    Guid? ResolucionId,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta)
{
    /// <summary>Indica si la política cuenta con resolución aprobatoria del órgano directivo (<c>N-02</c>).</summary>
    public bool EstaAprobadaPorDirectivo => ResolucionId is { } res && res != Guid.Empty;

    /// <summary>Indica si la banda y su política están vigentes en la fecha de corte indicada.</summary>
    public bool EstaVigenteEn(DateOnly fechaCorte) =>
        fechaCorte >= VigenteDesde && (VigenteHasta is null || fechaCorte <= VigenteHasta.Value);

    /// <summary>Indica si los días de mora caen dentro del intervalo cerrado [DiasDesde, DiasHasta].</summary>
    public bool ContieneDiasMora(int diasMora)
    {
        if (!string.Equals(Metodo, "DIAS_MORA", StringComparison.Ordinal))
        {
            return false;
        }

        if (DiasDesde is null || diasMora < DiasDesde.Value)
        {
            return false;
        }

        return DiasHasta is null || diasMora <= DiasHasta.Value;
    }
}

/// <summary>Datos de entrada de un crédito vigente para el motor de calificación trimestral (<c>SCRUM-97</c>).</summary>
public sealed record EntradaCalificacionCredito(
    Guid CreditoId,
    Guid SegmentoId,
    DateOnly FechaCorte,
    int DiasMora,
    Dinero PorVencer,
    Dinero NoDevenga,
    Dinero Vencido,
    Dinero CoberturaAutoliquidable,
    Dinero CoberturaHipotecaria,
    Dinero ProvisionPrevia);

/// <summary>Resultado determinista de la calificación de un crédito (<c>SCRUM-97</c>).</summary>
public sealed record ResultadoCalificacionCredito(
    Guid CreditoId,
    Guid SegmentoId,
    string Categoria,
    Guid PoliticaProvisionId,
    long PctProvision,
    Dinero SaldoTotal,
    Dinero CoberturaAutoliquidable,
    Dinero BaseProvision,
    Dinero ProvisionRequerida,
    Dinero ProvisionConstituida,
    Dinero ProvisionAdicionalRequerida,
    bool PoliticaAprobadaPorDirectivo);

/// <summary>Datos de entrada para calificar otro activo de riesgo (<c>SCRUM-99</c>).</summary>
public sealed record EntradaCalificacionActivo(
    DateOnly FechaCorte,
    string TipoActivo,
    Guid CuentaContableId,
    Guid? InversionId,
    Guid? DacionId,
    string? Referencia,
    DateOnly? FechaExigibilidad,
    int DiasMora,
    string? CategoriaCualitativa,
    bool Exento,
    string? Fundamento,
    Dinero Saldo,
    Dinero? ProvisionConstituidaManual = null);

/// <summary>Resultado determinista de la calificación de otro activo de riesgo (<c>SCRUM-99</c>).</summary>
public sealed record ResultadoCalificacionActivo(
    string TipoActivo,
    string Categoria,
    Guid PoliticaProvisionId,
    long PctProvision,
    Dinero Saldo,
    Dinero ProvisionRequerida,
    Dinero ProvisionConstituida,
    bool Exento,
    bool CandidataACastigo);

/// <summary>
/// Motor de dominio puro para calificar cartera de créditos y otros activos de riesgo a partir
/// únicamente de las bandas versionadas de <c>cre_matriz_calificacion</c> y <c>cre_politica_provision</c>
/// (<c>N-02</c>, <c>SCRUM-97</c>, <c>SCRUM-99</c>).
/// </summary>
public sealed class MotorCalificacion
{
    public const string TipoActivoCartera = "CARTERA";
    public const string TipoActivoCuentaPorCobrar = "CUENTA_POR_COBRAR";
    public const string TipoActivoOtroActivo = "OTRO_ACTIVO";
    public const string TipoActivoInversion = "INVERSION";
    public const string TipoActivoBienAdjudicado = "BIEN_ADJUDICADO";

    public const string MetodoDiasMora = "DIAS_MORA";
    public const string MetodoCualitativo = "CUALITATIVO";
    public const string MetodoDoceavos = "DOCEAVOS";

    private static readonly HashSet<string> TiposOtrosActivos =
    [
        TipoActivoCuentaPorCobrar,
        TipoActivoOtroActivo,
        TipoActivoInversion,
        TipoActivoBienAdjudicado,
    ];

    private static readonly HashSet<string> CategoriasOtrosActivos = ["A", "B", "C", "D", "E"];

    /// <summary>Indica si una fecha corresponde a un cierre trimestral SEPS (03-31, 06-30, 09-30 o 12-31).</summary>
    public static bool EsFinDeTrimestre(DateOnly fecha) =>
        (fecha.Month == 3 && fecha.Day == 31) ||
        (fecha.Month == 6 && fecha.Day == 30) ||
        (fecha.Month == 9 && fecha.Day == 30) ||
        (fecha.Month == 12 && fecha.Day == 31);

    /// <summary>
    /// Califica un crédito vigente aplicando la matriz única del segmento con que fue concedido y
    /// calcula su base de provisión y provisión requerida (<c>SCRUM-97 CA-1/CA-2/CA-3</c>).
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Servicio de dominio inyectable según el contrato de SCRUM-97 y SCRUM-99.")]
    public Resultado<ResultadoCalificacionCredito> CalificarCredito(
        EntradaCalificacionCredito entrada,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(bandasVigentes);

        if (entrada.CreditoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CALIFICACION-CREDITO", "El identificador del crédito es obligatorio.");
        }

        if (entrada.SegmentoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CALIFICACION-SEGMENTO", "El segmento del crédito es obligatorio.");
        }

        if (entrada.DiasMora < 0)
        {
            return Error.Funcional("E-CRE-CALIFICACION-MORA", "Los días de mora no pueden ser negativos.");
        }

        if (entrada.PorVencer.Centavos < 0 || entrada.NoDevenga.Centavos < 0 || entrada.Vencido.Centavos < 0)
        {
            return Error.Funcional("E-CRE-CALIFICACION-SALDO", "Los componentes del saldo del crédito no pueden ser negativos.");
        }

        if (entrada.ProvisionPrevia.Centavos < 0)
        {
            return Error.Funcional("E-CRE-CALIFICACION-PROVISION", "La provisión previa constituida no puede ser negativa.");
        }

        var saldoTotal = Dinero.DeCentavos(
            checked(entrada.PorVencer.Centavos + entrada.NoDevenga.Centavos + entrada.Vencido.Centavos));
        var coberturaEfectiva = entrada.CoberturaAutoliquidable.Centavos > saldoTotal.Centavos
            ? saldoTotal
            : entrada.CoberturaAutoliquidable;

        var banda = bandasVigentes.FirstOrDefault(b =>
            string.Equals(b.TipoActivo, TipoActivoCartera, StringComparison.Ordinal) &&
            b.SegmentoId == entrada.SegmentoId &&
            b.EstaVigenteEn(entrada.FechaCorte) &&
            b.ContieneDiasMora(entrada.DiasMora));

        if (banda is null)
        {
            return Error.Funcional(
                CodigosError.Cre006,
                "La categoría no corresponde al segmento y a los días de mora, o no existe una política de provisión vigente para el segmento.");
        }

        var baseRes = CalculadorProvision.Base(saldoTotal, coberturaEfectiva);
        if (baseRes.EsFallo)
        {
            return baseRes.Error;
        }

        var requeridaRes = CalculadorProvision.Requerida(baseRes.Valor, banda.PctProvision);
        if (requeridaRes.EsFallo)
        {
            return requeridaRes.Error;
        }

        var requerida = requeridaRes.Valor;
        var constituida = banda.EstaAprobadaPorDirectivo
            ? requerida
            : Dinero.DeCentavos(Math.Min(Math.Max(0L, entrada.ProvisionPrevia.Centavos), saldoTotal.Centavos));
        var adicional = CalculadorProvision.AjusteRequerido(requerida, entrada.ProvisionPrevia);

        return new ResultadoCalificacionCredito(
            entrada.CreditoId,
            entrada.SegmentoId,
            banda.Categoria,
            banda.PoliticaProvisionId,
            banda.PctProvision,
            saldoTotal,
            coberturaEfectiva,
            baseRes.Valor,
            requerida,
            constituida,
            adicional,
            banda.EstaAprobadaPorDirectivo);
    }

    /// <summary>
    /// Devuelve la severidad ordinal de una categoría de riesgo de cartera (<c>A1..E</c>).
    /// Valores mayores representan mayor deterioro crediticio.
    /// </summary>
    public static int SeveridadCategoriaCartera(string? categoria) =>
        (categoria?.Trim().ToUpperInvariant()) switch
        {
            "A1" => 1,
            "A2" => 2,
            "A3" => 3,
            "B1" => 4,
            "B2" => 5,
            "C1" => 6,
            "C2" => 7,
            "D" => 8,
            "E" => 9,
            _ => 0,
        };

    /// <summary>
    /// Aplica el efecto arrastre (homologación) por socio sobre un conjunto de créditos ya calificados:
    /// todas las operaciones vigentes del mismo socio adoptan su peor categoría de riesgo, recalculando
    /// su provisión requerida y ajuste sobre la banda correspondiente de su segmento.
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Servicio de dominio inyectable según el contrato de calificación de cartera.")]
    public Resultado<IReadOnlyList<ResultadoCalificacionCredito>> AplicarArrastrePorSocio(
        IReadOnlyList<(Guid SocioId, EntradaCalificacionCredito Entrada, ResultadoCalificacionCredito Calificacion)> operaciones,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes)
    {
        ArgumentNullException.ThrowIfNull(operaciones);
        ArgumentNullException.ThrowIfNull(bandasVigentes);

        if (operaciones.Count == 0)
        {
            return Array.Empty<ResultadoCalificacionCredito>();
        }

        var peorCategoriaPorSocio = new Dictionary<Guid, (string Categoria, int Severidad)>();
        foreach (var (socioId, _, calificacion) in operaciones)
        {
            if (socioId == Guid.Empty)
            {
                return Error.Funcional("E-CRE-CALIFICACION-SOCIO", "El identificador del socio es obligatorio para aplicar el efecto arrastre.");
            }

            var severidad = SeveridadCategoriaCartera(calificacion.Categoria);
            if (!peorCategoriaPorSocio.TryGetValue(socioId, out var actual) || severidad > actual.Severidad)
            {
                peorCategoriaPorSocio[socioId] = (calificacion.Categoria, severidad);
            }
        }

        var resultados = new List<ResultadoCalificacionCredito>(operaciones.Count);
        foreach (var (socioId, entrada, calificacion) in operaciones)
        {
            var (peorCategoria, peorSeveridad) = peorCategoriaPorSocio[socioId];
            var severidadPropia = SeveridadCategoriaCartera(calificacion.Categoria);
            if (peorSeveridad <= severidadPropia)
            {
                resultados.Add(calificacion);
                continue;
            }

            var bandaArrastrada = bandasVigentes.FirstOrDefault(b =>
                string.Equals(b.TipoActivo, TipoActivoCartera, StringComparison.Ordinal) &&
                b.SegmentoId == entrada.SegmentoId &&
                b.EstaVigenteEn(entrada.FechaCorte) &&
                string.Equals(b.Categoria, peorCategoria, StringComparison.OrdinalIgnoreCase));

            if (bandaArrastrada is null)
            {
                return Error.Funcional(
                    CodigosError.Cre006,
                    $"No existe una banda vigente para homologar el segmento a la categoría arrastrada '{peorCategoria}'.");
            }

            var requeridaRes = CalculadorProvision.Requerida(calificacion.BaseProvision, bandaArrastrada.PctProvision);
            if (requeridaRes.EsFallo)
            {
                return requeridaRes.Error;
            }

            var requerida = requeridaRes.Valor;
            var constituida = bandaArrastrada.EstaAprobadaPorDirectivo
                ? requerida
                : Dinero.DeCentavos(Math.Min(entrada.ProvisionPrevia.Centavos, calificacion.SaldoTotal.Centavos));
            var adicional = CalculadorProvision.AjusteRequerido(requerida, entrada.ProvisionPrevia);

            resultados.Add(calificacion with
            {
                Categoria = bandaArrastrada.Categoria,
                PoliticaProvisionId = bandaArrastrada.PoliticaProvisionId,
                PctProvision = bandaArrastrada.PctProvision,
                ProvisionRequerida = requerida,
                ProvisionConstituida = constituida,
                ProvisionAdicionalRequerida = adicional,
                PoliticaAprobadaPorDirectivo = bandaArrastrada.EstaAprobadaPorDirectivo,
            });
        }

        return resultados.AsReadOnly();
    }

    /// <summary>
    /// Califica una inversión, cuenta por cobrar, bien adjudicado u otro activo de riesgo según el
    /// método normativo de su tipo (<c>SCRUM-99 CA-1/CA-2</c>, <c>E-CRE-007</c>, <c>E-CRE-015</c>).
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Servicio de dominio inyectable según el contrato de SCRUM-99.")]
    public Resultado<ResultadoCalificacionActivo> CalificarActivo(
        EntradaCalificacionActivo entrada,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes,
        int diasAlertaCastigo)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(bandasVigentes);

        if (!EsFinDeTrimestre(entrada.FechaCorte))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La fecha de corte de calificación de otros activos debe corresponder a un cierre trimestral (03-31, 06-30, 09-30 o 12-31).");
        }

        var tipoNorm = entrada.TipoActivo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!TiposOtrosActivos.Contains(tipoNorm))
        {
            return Error.Funcional(
                "E-CRE-ACTIVO-TIPO",
                "El tipo de activo debe ser CUENTA_POR_COBRAR, OTRO_ACTIVO, INVERSION o BIEN_ADJUDICADO.");
        }

        if (entrada.CuentaContableId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-ACTIVO-CUENTA", "La cuenta contable del activo es obligatoria.");
        }

        if (entrada.Saldo.Centavos < 0)
        {
            return Error.Funcional("E-CRE-ACTIVO-SALDO", "El saldo del activo no puede ser negativo.");
        }

        if (entrada.DiasMora < 0)
        {
            return Error.Funcional("E-CRE-ACTIVO-MORA", "Los días de mora del activo no pueden ser negativos.");
        }

        if (diasAlertaCastigo <= 0)
        {
            return Error.Funcional("E-REG-PARAMETRO-NO-VIGENTE", "El parámetro DIAS_ALERTA_CASTIGO debe ser positivo.");
        }

        return tipoNorm switch
        {
            TipoActivoCuentaPorCobrar or TipoActivoOtroActivo =>
                CalificarPorDiasMora(tipoNorm, entrada, bandasVigentes, diasAlertaCastigo),
            TipoActivoInversion =>
                CalificarInversion(entrada, bandasVigentes),
            TipoActivoBienAdjudicado =>
                CalificarBienAdjudicado(entrada, bandasVigentes),
            _ => Error.Funcional("E-CRE-ACTIVO-TIPO", "Tipo de activo no soportado."),
        };
    }

    private static Resultado<ResultadoCalificacionActivo> CalificarPorDiasMora(
        string tipoNorm,
        EntradaCalificacionActivo entrada,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes,
        int diasAlertaCastigo)
    {
        if (entrada.InversionId is not null || entrada.DacionId is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Las cuentas por cobrar y otros activos no deben vincularse a inversiones ni a daciones en pago.");
        }

        if (entrada.Exento)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Solo las inversiones en categoría A pueden marcarse como exentas de provisión.");
        }

        var esAntiguoOSinVencimiento = entrada.FechaExigibilidad is null || entrada.DiasMora > diasAlertaCastigo;
        if (esAntiguoOSinVencimiento)
        {
            var bandaE = bandasVigentes.FirstOrDefault(b =>
                string.Equals(b.TipoActivo, tipoNorm, StringComparison.Ordinal) &&
                string.Equals(b.Categoria, "E", StringComparison.Ordinal) &&
                b.EstaVigenteEn(entrada.FechaCorte));

            if (bandaE is null)
            {
                return Error.Funcional(
                    CodigosError.Cre007,
                    "No existe una política de provisión vigente para la categoría E de este tipo de activo.");
            }

            return new ResultadoCalificacionActivo(
                tipoNorm,
                "E",
                bandaE.PoliticaProvisionId,
                CalculadorProvision.EscalaCienPorCiento,
                entrada.Saldo,
                entrada.Saldo,
                entrada.Saldo,
                Exento: false,
                CandidataACastigo: true);
        }

        var banda = bandasVigentes.FirstOrDefault(b =>
            string.Equals(b.TipoActivo, tipoNorm, StringComparison.Ordinal) &&
            b.EstaVigenteEn(entrada.FechaCorte) &&
            b.ContieneDiasMora(entrada.DiasMora));

        if (banda is null)
        {
            return Error.Funcional(
                CodigosError.Cre007,
                "La categoría no corresponde al tipo de activo y a los días de mora, o la política no está vigente.");
        }

        var requeridaRes = CalculadorProvision.Requerida(entrada.Saldo, banda.PctProvision);
        if (requeridaRes.EsFallo)
        {
            return requeridaRes.Error;
        }

        var constituida = ResolverProvisionConstituida(entrada.Saldo, requeridaRes.Valor, entrada.ProvisionConstituidaManual);
        if (constituida.EsFallo)
        {
            return constituida.Error;
        }

        return new ResultadoCalificacionActivo(
            tipoNorm,
            banda.Categoria,
            banda.PoliticaProvisionId,
            banda.PctProvision,
            entrada.Saldo,
            requeridaRes.Valor,
            constituida.Valor,
            Exento: false,
            CandidataACastigo: false);
    }

    private static Resultado<ResultadoCalificacionActivo> CalificarInversion(
        EntradaCalificacionActivo entrada,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes)
    {
        if (entrada.InversionId is null || entrada.InversionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La calificación de una inversión requiere el identificador de la inversión.");
        }

        if (entrada.DacionId is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Una inversión no puede asociarse a una dación en pago.");
        }

        if (string.IsNullOrWhiteSpace(entrada.Fundamento))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La calificación cualitativa de inversiones exige un fundamento técnico documentado.");
        }

        var categoria = entrada.Exento
            ? "A"
            : (entrada.CategoriaCualitativa?.Trim().ToUpperInvariant() ?? string.Empty);

        if (!CategoriasOtrosActivos.Contains(categoria))
        {
            return Error.Funcional(
                CodigosError.Cre007,
                "La categoría cualitativa de la inversión debe ser A, B, C, D o E.");
        }

        var banda = bandasVigentes.FirstOrDefault(b =>
            string.Equals(b.TipoActivo, TipoActivoInversion, StringComparison.Ordinal) &&
            string.Equals(b.Categoria, categoria, StringComparison.Ordinal) &&
            b.EstaVigenteEn(entrada.FechaCorte));

        if (banda is null)
        {
            return Error.Funcional(
                CodigosError.Cre007,
                "No existe una política de provisión vigente para la categoría cualitativa de inversión.");
        }

        if (entrada.Exento)
        {
            return new ResultadoCalificacionActivo(
                TipoActivoInversion,
                "A",
                banda.PoliticaProvisionId,
                0L,
                entrada.Saldo,
                Dinero.Cero,
                Dinero.Cero,
                Exento: true,
                CandidataACastigo: false);
        }

        var requeridaRes = CalculadorProvision.Requerida(entrada.Saldo, banda.PctProvision);
        if (requeridaRes.EsFallo)
        {
            return requeridaRes.Error;
        }

        var constituida = ResolverProvisionConstituida(entrada.Saldo, requeridaRes.Valor, entrada.ProvisionConstituidaManual);
        if (constituida.EsFallo)
        {
            return constituida.Error;
        }

        return new ResultadoCalificacionActivo(
            TipoActivoInversion,
            banda.Categoria,
            banda.PoliticaProvisionId,
            banda.PctProvision,
            entrada.Saldo,
            requeridaRes.Valor,
            constituida.Valor,
            Exento: false,
            CandidataACastigo: string.Equals(banda.Categoria, "E", StringComparison.Ordinal));
    }

    private static Resultado<ResultadoCalificacionActivo> CalificarBienAdjudicado(
        EntradaCalificacionActivo entrada,
        IReadOnlyList<BandaProvisionVigente> bandasVigentes)
    {
        if (entrada.DacionId is null || entrada.DacionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La calificación de un bien adjudicado requiere el identificador de la dación en pago.");
        }

        if (entrada.InversionId is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Un bien adjudicado no puede asociarse a una inversión.");
        }

        if (entrada.Exento)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los bienes adjudicados no admiten exención de provisión.");
        }

        var mesesTenencia = entrada.DiasMora <= 365
            ? entrada.DiasMora / 30
            : 12 + ((entrada.DiasMora - 365 + 29) / 30);
        var categoria = mesesTenencia <= 12 ? "A" : "E";
        var banda = bandasVigentes.FirstOrDefault(b =>
            string.Equals(b.TipoActivo, TipoActivoBienAdjudicado, StringComparison.Ordinal) &&
            string.Equals(b.Categoria, categoria, StringComparison.Ordinal) &&
            b.EstaVigenteEn(entrada.FechaCorte));

        if (banda is null)
        {
            return Error.Funcional(
                CodigosError.Cre007,
                "No existe una política de provisión vigente para el bien adjudicado.");
        }

        var requeridaRes = CalculadorProvision.PorDoceavos(entrada.Saldo, mesesTenencia);
        if (requeridaRes.EsFallo)
        {
            return requeridaRes.Error;
        }

        var constituida = ResolverProvisionConstituida(entrada.Saldo, requeridaRes.Valor, entrada.ProvisionConstituidaManual);
        if (constituida.EsFallo)
        {
            return constituida.Error;
        }

        return new ResultadoCalificacionActivo(
            TipoActivoBienAdjudicado,
            banda.Categoria,
            banda.PoliticaProvisionId,
            banda.PctProvision,
            entrada.Saldo,
            requeridaRes.Valor,
            constituida.Valor,
            Exento: false,
            CandidataACastigo: string.Equals(banda.Categoria, "E", StringComparison.Ordinal) &&
                requeridaRes.Valor.Centavos >= entrada.Saldo.Centavos);
    }

    private static Resultado<Dinero> ResolverProvisionConstituida(
        Dinero saldo,
        Dinero provisionRequerida,
        Dinero? provisionManual)
    {
        var valor = provisionManual ?? provisionRequerida;
        if (valor.Centavos < 0 || valor.Centavos > saldo.Centavos)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La provisión constituida debe encontrarse entre cero y el saldo del activo.");
        }

        return valor;
    }
}

/// <summary>Estados de la máquina de estados <c>ES-15</c> del informe de calificación.</summary>
public enum EstadoInformeCalificacion
{
    Borrador,
    Aprobado,
    Presentado,
}

/// <summary>Renglón inmutable del informe trimestral de calificación (<c>cre_informe_calificacion_linea</c>).</summary>
public sealed record LineaInformeCalificacion(
    int Renglon,
    string TipoActivo,
    Guid? SegmentoId,
    string? Categoria,
    string Agrupacion,
    Dinero Saldo,
    Dinero ProvisionRequerida,
    Dinero ProvisionMinima,
    Dinero ProvisionConstituida,
    Dinero AjusteRequerido,
    Dinero Diferencia);

/// <summary>
/// Raíz de agregado del informe trimestral de calificación de activos de riesgo
/// (<c>cre_informe_calificacion</c>; <c>SCRUM-100</c>, <c>ES-15</c>).
/// </summary>
public sealed class InformeCalificacion
{
    public const string AgrupacionCategoria = "CATEGORIA";
    public const string AgrupacionGarantiaAutoliquidable = "GARANTIA_AUTOLIQUIDABLE";
    public const string AgrupacionGarantiaHipotecaria = "GARANTIA_HIPOTECARIA";
    public const string AgrupacionMasDe1080Dias = "MAS_DE_1080_DIAS";

    private readonly List<LineaInformeCalificacion> _renglones = [];

    private InformeCalificacion(
        Guid informeCalificacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        EstadoInformeCalificacion estado,
        Guid? firmadoRepresentante,
        Guid? resolucionDirectivoId,
        Guid? resolucionControlId,
        Guid? archivoId,
        Guid? asientoId,
        DateOnly? fechaPresentacion,
        string? recomendaciones,
        IEnumerable<LineaInformeCalificacion> renglones)
    {
        InformeCalificacionId = informeCalificacionId;
        PeriodoContableId = periodoContableId;
        FechaCorte = fechaCorte;
        ElaboradoPor = elaboradoPor;
        Estado = estado;
        FirmadoRepresentante = firmadoRepresentante;
        ResolucionDirectivoId = resolucionDirectivoId;
        ResolucionControlId = resolucionControlId;
        ArchivoId = archivoId;
        AsientoId = asientoId;
        FechaPresentacion = fechaPresentacion;
        Recomendaciones = recomendaciones;
        _renglones.AddRange(renglones);
    }

    public Guid InformeCalificacionId { get; }
    public Guid PeriodoContableId { get; }
    public DateOnly FechaCorte { get; }
    public Guid ElaboradoPor { get; }
    public EstadoInformeCalificacion Estado { get; private set; }
    public Guid? FirmadoRepresentante { get; private set; }
    public Guid? ResolucionDirectivoId { get; private set; }
    public Guid? ResolucionControlId { get; private set; }
    public Guid? ArchivoId { get; private set; }
    public Guid? AsientoId { get; private set; }
    public DateOnly? FechaPresentacion { get; private set; }
    public string? Recomendaciones { get; private set; }
    public IReadOnlyList<LineaInformeCalificacion> Renglones => _renglones.AsReadOnly();

    /// <summary>Suma de los ajustes requeridos de todos los renglones sin compensar excedentes.</summary>
    public Dinero TotalAjusteRequerido =>
        Dinero.DeCentavos(_renglones.Aggregate(0L, static (acc, r) => checked(acc + r.AjusteRequerido.Centavos)));

    /// <summary>Crea un nuevo informe trimestral en estado <c>BORRADOR</c> (<c>E-CRE-010</c>).</summary>
    public static Resultado<InformeCalificacion> CrearBorrador(
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        Guid? informeCalificacionId = null)
    {
        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El periodo contable es obligatorio.");
        }

        if (!MotorCalificacion.EsFinDeTrimestre(fechaCorte))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La fecha de corte del informe debe corresponder a fin de trimestre (03-31, 06-30, 09-30 o 12-31).");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "El usuario elaborador del informe es obligatorio.");
        }

        var id = informeCalificacionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del informe no es válido.");
        }

        return new InformeCalificacion(
            id,
            periodoContableId,
            fechaCorte,
            elaboradoPor,
            EstadoInformeCalificacion.Borrador,
            firmadoRepresentante: null,
            resolucionDirectivoId: null,
            resolucionControlId: null,
            archivoId: null,
            asientoId: null,
            fechaPresentacion: null,
            recomendaciones: null,
            renglones: []);
    }

    /// <summary>Rehidrata un informe persistido con sus renglones.</summary>
    public static InformeCalificacion Rehidratar(
        Guid informeCalificacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        EstadoInformeCalificacion estado,
        Guid? firmadoRepresentante,
        Guid? resolucionDirectivoId,
        Guid? resolucionControlId,
        Guid? archivoId,
        Guid? asientoId,
        DateOnly? fechaPresentacion,
        string? recomendaciones,
        IEnumerable<LineaInformeCalificacion> renglones) =>
        new(
            informeCalificacionId,
            periodoContableId,
            fechaCorte,
            elaboradoPor,
            estado,
            firmadoRepresentante,
            resolucionDirectivoId,
            resolucionControlId,
            archivoId,
            asientoId,
            fechaPresentacion,
            recomendaciones,
            renglones);

    /// <summary>Agrega un renglón mientras el informe permanece en estado <c>BORRADOR</c> (<c>E-CRE-016</c>).</summary>
    public Resultado<LineaInformeCalificacion> AgregarRenglon(
        string tipoActivo,
        Guid? segmentoId,
        string? categoria,
        string agrupacion,
        Dinero saldo,
        Dinero provisionRequerida,
        Dinero provisionMinima,
        Dinero provisionConstituida)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(
                CodigosError.Cre016,
                "Solo se agregan renglones a un informe de calificación en estado borrador.");
        }

        var tipoNorm = tipoActivo?.Trim().ToUpperInvariant() ?? string.Empty;
        var agrNorm = agrupacion?.Trim().ToUpperInvariant() ?? string.Empty;
        var catNorm = string.IsNullOrWhiteSpace(categoria) ? null : categoria.Trim().ToUpperInvariant();

        if (tipoNorm != MotorCalificacion.TipoActivoCartera && segmentoId is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Solo los renglones de CARTERA pueden tener segmento de crédito.");
        }

        if (agrNorm == AgrupacionCategoria && catNorm is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los renglones agrupados por CATEGORIA requieren la categoría asignada.");
        }

        if (provisionMinima.Centavos > provisionRequerida.Centavos)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La provisión mínima no puede superar la provisión requerida.");
        }

        var ajuste = CalculadorProvision.AjusteRequerido(provisionMinima, provisionConstituida);
        var diferencia = provisionConstituida - provisionRequerida;
        var linea = new LineaInformeCalificacion(
            _renglones.Count + 1,
            tipoNorm,
            segmentoId,
            catNorm,
            agrNorm,
            saldo,
            provisionRequerida,
            provisionMinima,
            provisionConstituida,
            ajuste,
            diferencia);
        _renglones.Add(linea);
        return linea;
    }

    /// <summary>Vincula el asiento de ajuste de provisión antes de aprobar el informe (<c>E-CRE-012</c>).</summary>
    public Resultado RegistrarAjuste(Guid asientoId)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(CodigosError.Cre012, "Un informe aprobado o presentado no se puede modificar.");
        }

        if (asientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del asiento de ajuste es obligatorio.");
        }

        AsientoId = asientoId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Aprueba el informe verificando firmas, resoluciones de órganos directivo y de control, archivo,
    /// recomendaciones y cobertura del 100 % por banda (<c>E-CRE-011</c>, <c>E-CRE-013</c>, <c>E-CRE-014</c>).
    /// </summary>
    public Resultado Aprobar(
        Guid firmadoRepresentante,
        Guid resolucionDirectivoId,
        string? tipoOrganoDirectivo,
        Guid resolucionControlId,
        string? tipoOrganoControl,
        Guid archivoId,
        string recomendaciones,
        Dinero? montoAsientoProvisionAprobado)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(CodigosError.Cre011, "Solo se puede aprobar un informe que se encuentra en estado borrador.");
        }

        if (firmadoRepresentante == Guid.Empty ||
            resolucionDirectivoId == Guid.Empty ||
            resolucionControlId == Guid.Empty ||
            archivoId == Guid.Empty ||
            string.IsNullOrWhiteSpace(recomendaciones))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Para aprobar el informe se requieren la firma del representante legal, ambas resoluciones, el archivo y las recomendaciones.");
        }

        if (resolucionDirectivoId == resolucionControlId)
        {
            return Error.Funcional(
                CodigosError.Cre013,
                "Las resoluciones del órgano directivo y del órgano de control deben ser distintas.");
        }

        if (!string.Equals(tipoOrganoDirectivo, "DIRECTIVO", StringComparison.Ordinal) ||
            !string.Equals(tipoOrganoControl, "CONTROL", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Cre013,
                "Cada resolución debe corresponder al órgano directivo y al órgano de control respectivamente.");
        }

        var renglonesCobertura = _renglones
            .Select(static r => new RenglonCoberturaProvision(
                r.TipoActivo,
                r.Categoria,
                r.Agrupacion,
                r.ProvisionRequerida,
                r.ProvisionMinima,
                r.ProvisionConstituida))
            .ToArray();

        var cobertura = CalculadorProvision.ValidarCoberturaCienPorCiento(renglonesCobertura, montoAsientoProvisionAprobado);
        if (cobertura.EsFallo)
        {
            return cobertura.Error;
        }

        FirmadoRepresentante = firmadoRepresentante;
        ResolucionDirectivoId = resolucionDirectivoId;
        ResolucionControlId = resolucionControlId;
        ArchivoId = archivoId;
        Recomendaciones = recomendaciones.Trim();
        Estado = EstadoInformeCalificacion.Aprobado;
        return Resultado.Exito();
    }

    /// <summary>Marca el informe aprobado como <c>PRESENTADO</c> ante la SEPS (<c>E-CRE-011</c>).</summary>
    public Resultado Presentar(DateOnly fechaPresentacion)
    {
        if (Estado != EstadoInformeCalificacion.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Cre011,
                "Solo se puede presentar ante la SEPS un informe previamente aprobado.");
        }

        if (fechaPresentacion < FechaCorte)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La fecha de presentación no puede ser anterior a la fecha de corte del informe.");
        }

        FechaPresentacion = fechaPresentacion;
        Estado = EstadoInformeCalificacion.Presentado;
        return Resultado.Exito();
    }

    public string EstadoComoTexto() => Estado switch
    {
        EstadoInformeCalificacion.Borrador => "BORRADOR",
        EstadoInformeCalificacion.Aprobado => "APROBADO",
        EstadoInformeCalificacion.Presentado => "PRESENTADO",
        _ => "BORRADOR",
    };

    public static EstadoInformeCalificacion ParsearEstado(string? estado) =>
        (estado?.Trim().ToUpperInvariant()) switch
        {
            "APROBADO" => EstadoInformeCalificacion.Aprobado,
            "PRESENTADO" => EstadoInformeCalificacion.Presentado,
            _ => EstadoInformeCalificacion.Borrador,
        };
}

/// <summary>
/// Reglas de dominio para verificar la elegibilidad del castigo contable de un crédito
/// (<c>COMYF Art. 207</c>, <c>CUC-2023</c>, <c>SCRUM-101 CA-1/CA-2</c>).
/// </summary>
public static class ReglasCastigoCredito
{
    public const string CodigoErrorNoElegible = "E-CRE-CASTIGO-NO-ELEGIBLE";
    public const string CodigoErrorResolucionInvalida = "E-CRE-CASTIGO-RESOLUCION";

    /// <summary>
    /// Valida que el crédito se encuentre vigente, en categoría <c>E</c>, con provisión del 100 %
    /// sobre su saldo y cumpla antigüedad mínima (<c>&gt;= DIAS_ALERTA_CASTIGO</c>) o incobrabilidad
    /// expresamente autorizada por el órgano directivo.
    /// </summary>
    public static Resultado ValidarElegibilidad(
        string estadoCredito,
        Dinero saldoCapital,
        string? categoriaUltimoCorte,
        Dinero? provisionConstituidaUltimoCorte,
        Dinero? saldoUltimoCorte,
        int diasMora,
        int diasAlertaCastigo,
        bool porIncobrabilidad,
        string? tipoOrganoResolucion)
    {
        if (!string.Equals(estadoCredito, "VIGENTE", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "Solo se puede castigar un crédito que se encuentra en estado VIGENTE.");
        }

        if (saldoCapital.Centavos <= 0)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito no registra saldo de capital pendiente para castigar.");
        }

        if (!string.Equals(categoriaUltimoCorte, "E", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito debe encontrarse calificado en categoría E antes de ejecutar el castigo.");
        }

        var saldoReferencia = saldoUltimoCorte is { Centavos: > 0 } sCorte ? sCorte.Centavos : saldoCapital.Centavos;
        if (provisionConstituidaUltimoCorte is not { } prov ||
            prov.Centavos < saldoCapital.Centavos ||
            prov.Centavos < saldoReferencia)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                "El crédito debe contar con una provisión constituida del 100 % de su saldo antes del castigo.");
        }

        if (!porIncobrabilidad && diasMora < diasAlertaCastigo)
        {
            return Error.Funcional(
                CodigoErrorNoElegible,
                $"El crédito requiere al menos {diasAlertaCastigo} días de mora o declaración expresa de incobrabilidad para su castigo.");
        }

        if (!string.Equals(tipoOrganoResolucion, "DIRECTIVO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorResolucionInvalida,
                "El castigo de cartera requiere una resolución válida del órgano directivo.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Valida una recuperación parcial o total sobre un crédito castigado (ingreso <c>560405</c> y reverso de orden <c>710310/7203</c>).
    /// </summary>
    public static Resultado<Dinero> ValidarRecuperacion(
        string estadoCredito,
        Dinero montoRecuperado,
        Dinero saldoCastigadoPendiente)
    {
        if (!string.Equals(estadoCredito, "CASTIGADO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-ESTADO",
                "Solo un crédito en estado CASTIGADO admite recuperación de cartera castigada.");
        }

        if (montoRecuperado.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-MONTO",
                "El monto recuperado debe ser mayor que cero.");
        }

        if (saldoCastigadoPendiente.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-SIN-SALDO",
                "El crédito castigado ya no mantiene saldo pendiente en cuentas de orden.");
        }

        if (montoRecuperado.Centavos > saldoCastigadoPendiente.Centavos)
        {
            return Error.Funcional(
                "E-CRE-RECUPERACION-EXCEDE",
                "El monto recuperado supera el saldo pendiente del castigo en cuentas de orden.");
        }

        return Dinero.DeCentavos(checked(saldoCastigadoPendiente.Centavos - montoRecuperado.Centavos));
    }
}
