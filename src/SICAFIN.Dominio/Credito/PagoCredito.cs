using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Credito;

/// <summary>
/// Recargos vigentes por tramos de días de retraso para liquidar interés de mora sobre capital
/// vencido (<c>reg_parametro_normativo</c>, Libro I Cap. XI Art. 37).
/// </summary>
public sealed record TramosRecargoMora(
    Tasa Recargo1A15Dias,
    Tasa Recargo16A30Dias,
    Tasa Recargo31A60Dias,
    Tasa RecargoMasDe60Dias)
{
    /// <summary>Obtiene el recargo aplicable según los días de retraso de la cuota.</summary>
    public Tasa RecargoParaDias(int diasRetraso) => diasRetraso switch
    {
        <= 0 => Tasa.Cero,
        <= 15 => Recargo1A15Dias,
        <= 30 => Recargo16A30Dias,
        <= 60 => Recargo31A60Dias,
        _ => RecargoMasDe60Dias,
    };
}

/// <summary>
/// Cargo de mora liquidado sobre el capital vencido de una cuota (<c>cre_cargo_credito</c>;
/// ). Nunca se calcula sobre intereses (<c>COMYF Art. 130</c>).
/// </summary>
public sealed class CargoCredito
{
    private CargoCredito(
        Guid cargoId,
        Guid cuotaId,
        Dinero baseCapitalVencido,
        Dinero valor,
        Dinero pagado,
        Dinero condonado,
        Guid? resolucionId)
    {
        CargoId = cargoId;
        CuotaId = cuotaId;
        BaseCapitalVencido = baseCapitalVencido;
        Valor = valor;
        Pagado = pagado;
        Condonado = condonado;
        ResolucionId = resolucionId;
    }

    public Guid CargoId { get; }
    public Guid CuotaId { get; }
    public const string TipoCargoMora = "MORA";
    public Dinero BaseCapitalVencido { get; }
    public Dinero Valor { get; }
    public Dinero Pagado { get; private set; }
    public Dinero Condonado { get; }
    public Guid? ResolucionId { get; }

    /// <summary>Saldo pendiente por cobrar del cargo de mora.</summary>
    public Dinero SaldoPendiente =>
        Dinero.DeCentavos(Math.Max(0L, checked(Valor.Centavos - Pagado.Centavos - Condonado.Centavos)));

    /// <summary>Crea un nuevo cargo de mora verificado contra el capital vencido de la cuota.</summary>
    public static Resultado<CargoCredito> CrearMora(
        Guid cargoId,
        Guid cuotaId,
        Dinero baseCapitalVencido,
        Dinero capitalPendienteCuota,
        Dinero valor)
    {
        if (cargoId == Guid.Empty || cuotaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-CARGO-ID",
                "Los identificadores del cargo y de la cuota son obligatorios.");
        }

        if (baseCapitalVencido.Centavos < 0 || baseCapitalVencido > capitalPendienteCuota)
        {
            return Error.Funcional(
                CodigosError.Cre003,
                "La mora se liquida solo sobre el capital vencido de la cuota, nunca sobre intereses.");
        }

        if (valor.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-CARGO-VALOR",
                "El valor del cargo de mora debe ser positivo y estar dentro del límite permitido.");
        }

        return new CargoCredito(
            cargoId,
            cuotaId,
            baseCapitalVencido,
            valor,
            Dinero.Cero,
            Dinero.Cero,
            resolucionId: null);
    }

    /// <summary>Reconstruye un cargo de mora desde almacenamiento confiable.</summary>
    public static CargoCredito Reconstruir(
        Guid cargoId,
        Guid cuotaId,
        Dinero baseCapitalVencido,
        Dinero valor,
        Dinero pagado,
        Dinero condonado,
        Guid? resolucionId) =>
        new(cargoId, cuotaId, baseCapitalVencido, valor, pagado, condonado, resolucionId);

    /// <summary>Registra un abono parcial o total al cargo de mora.</summary>
    internal Resultado AplicarAbono(Dinero abono)
    {
        if (abono.Centavos <= 0 || abono > SaldoPendiente)
        {
            return Error.Funcional(
                "E-CRE-CARGO-ABONO",
                "El abono al cargo de mora debe ser positivo y no superar su saldo pendiente.");
        }

        Pagado += abono;
        return Resultado.Exito();
    }

    /// <summary>Revierte un abono previamente aplicado al cargo de mora.</summary>
    internal Resultado RevertirAbono(Dinero monto)
    {
        if (monto.Centavos <= 0 || monto > Pagado)
        {
            return Error.Funcional(
                "E-CRE-CARGO-REVERSO",
                "El monto a revertir del cargo de mora debe ser positivo y no superar lo pagado.");
        }

        Pagado = Dinero.DeCentavos(checked(Pagado.Centavos - monto.Centavos));
        return Resultado.Exito();
    }
}

/// <summary>
/// Renglón individual de imputación de un pago de crédito (<c>cre_pago_detalle</c>;
/// ).
/// </summary>
public sealed class PagoDetalleCredito
{
    private PagoDetalleCredito(
        Guid pagoDetalleId,
        Guid pagoId,
        Guid cuotaId,
        int numeroCuota,
        Guid? cargoId,
        ComponentePago componente,
        Dinero valor)
    {
        PagoDetalleId = pagoDetalleId;
        PagoId = pagoId;
        CuotaId = cuotaId;
        NumeroCuota = numeroCuota;
        CargoId = cargoId;
        Componente = componente;
        Valor = valor;
    }

    public EstadoCarteraCredito? EstadoCarteraAnterior { get; private init; }
    public Guid PagoDetalleId { get; }
    public Guid PagoId { get; }
    public Guid CuotaId { get; }
    public int NumeroCuota { get; }
    public Guid? CargoId { get; }
    public ComponentePago Componente { get; }
    public Dinero Valor { get; }

    /// <summary>Devuelve el literal canónico persistido en <c>cre_pago_detalle.componente</c>.</summary>
    public string ComponenteComoTexto() => Componente switch
    {
        ComponentePago.Mora => "MORA",
        ComponentePago.Interes => "INTERES",
        ComponentePago.Capital => "CAPITAL",
        _ => throw new InvalidOperationException("Componente de pago no soportado."),
    };

    /// <summary>Crea un renglón validado del detalle de imputación.</summary>
    public static Resultado<PagoDetalleCredito> Crear(
        Guid pagoDetalleId,
        Guid pagoId,
        Guid cuotaId,
        int numeroCuota,
        Guid? cargoId,
        ComponentePago componente,
        Dinero valor,
        EstadoCarteraCredito? estadoCarteraAnterior = null)
    {
        if (pagoDetalleId == Guid.Empty || pagoId == Guid.Empty || cuotaId == Guid.Empty || numeroCuota <= 0)
        {
            return Error.Funcional(
                "E-CRE-PAGO-DETALLE-ID",
                "El detalle de pago requiere identificadores válidos.");
        }

        if (valor.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-PAGO-DETALLE-VALOR",
                "Cada componente imputado del pago debe ser mayor que cero.");
        }

        if (!Enum.IsDefined(componente) || (componente != ComponentePago.Mora && cargoId.HasValue))
        {
            return Error.Funcional("E-CRE-PAGO-COMPONENTE", "Solo un componente de mora puede referenciar un cargo.");
        }

        if (componente == ComponentePago.Mora && (cargoId is null || cargoId == Guid.Empty))
        {
            return Error.Funcional(
                "E-CRE-PAGO-CARGO-MORA",
                "La imputación de mora debe referenciar un cargo de mora válido.");
        }

        return new PagoDetalleCredito(
            pagoDetalleId,
            pagoId,
            cuotaId,
            numeroCuota,
            cargoId,
            componente,
            valor);
    }
}

/// <summary>Origen económico de una porción del pago de crédito (<c>cre_pago_fuente.tipo_fuente</c>).</summary>
public enum TipoFuentePagoCredito
{
    /// <summary>Efectivo entregado en ventanilla.</summary>
    Efectivo,

    /// <summary>Débito desde una cuenta de ahorro del socio.</summary>
    CuentaAhorro,

    /// <summary>Transferencia o depósito en cuenta bancaria institucional.</summary>
    TransferenciaBancaria,

    /// <summary>Aplicación autorizada desde certificados de aportación.</summary>
    CertificadoAportacion,
}

/// <summary>Fuente de fondeo individual de un pago de crédito (<c>cre_pago_fuente</c>).</summary>
public sealed class FuentePagoCredito
{
    public const int LongitudMaximaReferencia = 100;

    private FuentePagoCredito(
        Guid pagoFuenteId,
        Guid pagoId,
        TipoFuentePagoCredito tipo,
        Dinero valor,
        Guid? cuentaAhorroId,
        Guid? cuentaInstitucionalId,
        string? referencia)
    {
        PagoFuenteId = pagoFuenteId;
        PagoId = pagoId;
        Tipo = tipo;
        Valor = valor;
        CuentaAhorroId = cuentaAhorroId;
        CuentaInstitucionalId = cuentaInstitucionalId;
        Referencia = referencia;
    }

    public Guid PagoFuenteId { get; }
    public Guid PagoId { get; }
    public TipoFuentePagoCredito Tipo { get; }
    public Dinero Valor { get; }
    public Guid? CuentaAhorroId { get; }
    public Guid? CuentaInstitucionalId { get; }
    public string? Referencia { get; }

    public string TipoComoTexto() => Tipo switch
    {
        TipoFuentePagoCredito.Efectivo => "EFECTIVO",
        TipoFuentePagoCredito.CuentaAhorro => "CUENTA_AHORRO",
        TipoFuentePagoCredito.TransferenciaBancaria => "TRANSFERENCIA_BANCARIA",
        TipoFuentePagoCredito.CertificadoAportacion => "CERTIFICADO_APORTACION",
        _ => throw new InvalidOperationException($"Tipo de fuente no soportado: {Tipo}"),
    };

    public string ComponenteContable() => Tipo switch
    {
        TipoFuentePagoCredito.Efectivo => "FONDEO_EFECTIVO",
        TipoFuentePagoCredito.CuentaAhorro => "FONDEO_AHORRO",
        TipoFuentePagoCredito.TransferenciaBancaria => "FONDEO_BANCO",
        TipoFuentePagoCredito.CertificadoAportacion => "FONDEO_APORTACION",
        _ => throw new InvalidOperationException($"Tipo de fuente no soportado: {Tipo}"),
    };

    public static Resultado<TipoFuentePagoCredito> ParsearTipo(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-CRE-FUENTE-TIPO", "El tipo de fuente de pago es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "EFECTIVO" => TipoFuentePagoCredito.Efectivo,
            "CUENTA_AHORRO" => TipoFuentePagoCredito.CuentaAhorro,
            "TRANSFERENCIA_BANCARIA" => TipoFuentePagoCredito.TransferenciaBancaria,
            "CERTIFICADO_APORTACION" => TipoFuentePagoCredito.CertificadoAportacion,
            _ => Error.Funcional("E-CRE-FUENTE-TIPO", $"Tipo de fuente de pago no reconocido: {texto}."),
        };
    }

    public static Resultado<FuentePagoCredito> Crear(
        Guid pagoFuenteId,
        Guid pagoId,
        TipoFuentePagoCredito tipo,
        Dinero valor,
        Guid? cuentaAhorroId = null,
        Guid? cuentaInstitucionalId = null,
        string? referencia = null)
    {
        if (pagoFuenteId == Guid.Empty || pagoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-FUENTE-ID", "La fuente de pago requiere identificadores válidos.");
        }

        if (valor.Centavos is <= 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-CRE-FUENTE-MONTO", "El monto de cada fuente de pago debe ser mayor que cero.");
        }

        var tieneAhorro = cuentaAhorroId is Guid aho && aho != Guid.Empty;
        var tieneBanco = cuentaInstitucionalId is Guid bco && bco != Guid.Empty;

        if ((tipo == TipoFuentePagoCredito.CuentaAhorro) != tieneAhorro)
        {
            return Error.Funcional("E-CRE-FUENTE-AHORRO", "Las fuentes de cuenta de ahorro exigen exactamente una cuenta de ahorro válida.");
        }

        if ((tipo == TipoFuentePagoCredito.TransferenciaBancaria) != tieneBanco)
        {
            return Error.Funcional("E-CRE-FUENTE-BANCO", "Las fuentes de transferencia bancaria exigen exactamente una cuenta institucional válida.");
        }

        string? refLimpia = null;
        if (!string.IsNullOrWhiteSpace(referencia))
        {
            refLimpia = referencia.Trim();
            if (refLimpia.Length > LongitudMaximaReferencia)
            {
                return Error.Funcional("E-CRE-FUENTE-REFERENCIA", $"La referencia no puede superar {LongitudMaximaReferencia} caracteres.");
            }
        }

        return new FuentePagoCredito(
            pagoFuenteId,
            pagoId,
            tipo,
            valor,
            tieneAhorro ? cuentaAhorroId : null,
            tieneBanco ? cuentaInstitucionalId : null,
            refLimpia);
    }
}

/// <summary>
/// Cabecera de un pago aplicado a un crédito vigente (<c>cre_pago_credito</c>).
/// </summary>
public sealed class PagoCredito
{
    private PagoCredito(
        Guid pagoId,
        Guid transaccionId,
        Guid creditoId,
        Guid canalId,
        Dinero valor,
        IReadOnlyList<PagoDetalleCredito> detalles,
        IReadOnlyList<FuentePagoCredito> fuentes)
    {
        PagoId = pagoId;
        TransaccionId = transaccionId;
        CreditoId = creditoId;
        CanalId = canalId;
        Valor = valor;
        Detalles = Array.AsReadOnly([.. detalles]);
        Fuentes = Array.AsReadOnly([.. fuentes]);
    }

    public Guid PagoId { get; }
    public Guid TransaccionId { get; }
    public Guid CreditoId { get; }
    public Guid CanalId { get; }
    public Dinero Valor { get; }
    public IReadOnlyList<PagoDetalleCredito> Detalles { get; }
    public IReadOnlyList<FuentePagoCredito> Fuentes { get; }

    public Dinero TotalMora => SumarPor(ComponentePago.Mora);
    public Dinero TotalInteres => SumarPor(ComponentePago.Interes);
    public Dinero TotalCapital => SumarPor(ComponentePago.Capital);

    /// <summary>Construye y valida la cabecera de pago garantizando (suma de detalles = valor recibido).</summary>
    public static Resultado<PagoCredito> Crear(
        Guid pagoId,
        Guid transaccionId,
        Guid creditoId,
        Guid canalId,
        Dinero valor,
        IReadOnlyList<PagoDetalleCredito> detalles,
        IReadOnlyList<FuentePagoCredito>? fuentes = null)
    {
        ArgumentNullException.ThrowIfNull(detalles);

        if (pagoId == Guid.Empty || transaccionId == Guid.Empty || creditoId == Guid.Empty || canalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-PAGO-ID",
                "El pago de crédito requiere identificadores válidos.");
        }

        if (valor.Centavos is <= 0 or > Dinero.MaximoCentavos || detalles.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-PAGO-MONTO-INVALIDO",
                "El monto del pago de crédito debe ser mayor que cero.");
        }

        var ids = new HashSet<Guid>();
        foreach (var d in detalles)
        {
            if (d is null || d.PagoId != pagoId || !ids.Add(d.PagoDetalleId))
            {
                return Error.Funcional("E-CRE-PAGO-DETALLE-ID", "Cada detalle debe ser único y pertenecer al pago.");
            }
        }

        var conciliacion = ConciliacionCobro.Validar(valor.Centavos, detalles.Select(static d => d.Valor.Centavos));
        if (conciliacion.EsFallo)
        {
            return conciliacion.Error;
        }

        if (fuentes is { Count: > 0 })
        {
            var idsFuentes = new HashSet<Guid>();
            foreach (var f in fuentes)
            {
                if (f is null || f.PagoId != pagoId || !idsFuentes.Add(f.PagoFuenteId))
                {
                    return Error.Funcional("E-CRE-FUENTE-ID", "Cada fuente debe ser única y pertenecer al pago.");
                }
            }

            var conciliacionFuentes = ConciliacionCobro.Validar(valor.Centavos, fuentes.Select(static f => f.Valor.Centavos));
            if (conciliacionFuentes.EsFallo)
            {
                return conciliacionFuentes.Error;
            }
        }

        return new PagoCredito(pagoId, transaccionId, creditoId, canalId, valor, detalles, fuentes ?? []);
    }

    /// <summary>Devuelve una copia validada del pago con sus fuentes de fondeo conciliadas al centavo.</summary>
    public Resultado<PagoCredito> ConFuentes(IReadOnlyList<FuentePagoCredito> fuentes)
    {
        ArgumentNullException.ThrowIfNull(fuentes);
        if (fuentes.Count == 0)
        {
            return Error.Funcional("E-CRE-FUENTE-VACIA", "Se requiere al menos una fuente de fondeo.");
        }

        return Crear(PagoId, TransaccionId, CreditoId, CanalId, Valor, Detalles, fuentes);
    }

    public static Resultado<PagoCredito> CrearDebitoDeCuota(Guid transaccionId, Guid creditoId,
        Guid canalId, Guid cuotaId, int numeroCuota, Dinero total, Dinero capital, Dinero interes,
        IReadOnlyList<CargoCredito> cargosPendientes)
    {
        ArgumentNullException.ThrowIfNull(cargosPendientes);
        var pagoId = Guid.CreateVersion7();
        var detalles = new List<PagoDetalleCredito>(cargosPendientes.Count + 2);
        var identificadores = new HashSet<Guid>();
        foreach (var cargo in cargosPendientes)
        {
            if (cargo.CuotaId != cuotaId || !identificadores.Add(cargo.CargoId))
            {
                return Error.Funcional("E-CRE-PAGO-CARGO-MORA", "La cuota contiene cargos de mora ajenos o duplicados.");
            }

            var mora = PagoDetalleCredito.Crear(Guid.CreateVersion7(), pagoId, cuotaId, numeroCuota,
                cargo.CargoId, ComponentePago.Mora, cargo.SaldoPendiente);
            if (mora.EsFallo)
            {
                return mora.Error;
            }

            detalles.Add(mora.Valor);
        }

        foreach (var (concepto, monto) in new[] { (ComponentePago.Interes, interes), (ComponentePago.Capital, capital) })
        {
            if (monto.EsCero)
            {
                continue;
            }

            var detalle = PagoDetalleCredito.Crear(Guid.CreateVersion7(), pagoId, cuotaId, numeroCuota, null, concepto, monto);
            if (detalle.EsFallo)
            {
                return detalle.Error;
            }

            detalles.Add(detalle.Valor);
        }

        return Crear(pagoId, transaccionId, creditoId, canalId, total, detalles);
    }

    private Dinero SumarPor(ComponentePago componente)
    {
        long suma = 0;
        foreach (var detalle in Detalles)
        {
            if (detalle.Componente == componente)
            {
                suma = checked(suma + detalle.Valor.Centavos);
            }
        }

        return Dinero.DeCentavos(suma);
    }
}

/// <summary>Resultado de generar cargos de mora a la fecha de corte (<c>Credito.generarCargos</c>).</summary>
public sealed record ResultadoGeneracionCargos(
    IReadOnlyList<CargoCredito> CargosTotales,
    IReadOnlyList<CargoCredito> NuevosCargos);

/// <summary>Previsualización exacta de la imputación por componente antes de contabilizar.</summary>
public sealed record PrevisualizacionImputacionPago(
    Dinero MoraTotal,
    Dinero InteresTotal,
    Dinero CapitalTotal,
    EstadoCarteraCredito EstadoCarteraAntesPago);

/// <summary>Resultado de aplicar un pago sobre un crédito vigente (<c>Credito.aplicarPago</c>).</summary>
public sealed record ResultadoPagoCredito(
    PagoCredito Pago,
    IReadOnlyList<CargoCredito> CargosModificados,
    IReadOnlyList<CuotaCredito> CuotasModificadas,
    Dinero SaldoCapitalAnterior,
    Dinero SaldoCapitalResultante);

/// <summary>Resultado de revertir un pago sobre un crédito restaurando cuotas, mora y estado de cartera.</summary>
public sealed record ResultadoReversoPagoCredito(
    IReadOnlyList<CuotaCredito> CuotasRestauradas,
    IReadOnlyList<CargoCredito> CargosRestaurados,
    Dinero SaldoCapitalAnterior,
    Dinero SaldoCapitalResultante,
    EstadoCredito EstadoResultante,
    EstadoCarteraCredito EstadoCarteraResultante,
    int DiasMoraResultantes);
