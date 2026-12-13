using System.Globalization;
using SICAFIN.Dominio.Ahorro;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Credito;


namespace SICAFIN.Dominio.Garantias;

/// <summary>
/// Clasificación regulatoria de garantías reales y autoliquidables (<c>cre_garantia_real.tipo</c>;
/// Tabla 25 SEPS).
/// </summary>
public enum TipoGarantiaReal
{
    /// <summary>Garantía prendaria (<c>A12</c>).</summary>
    Prendaria,

    /// <summary>Garantía hipotecaria (<c>A13</c>).</summary>
    Hipotecaria,

    /// <summary>Garantía autoliquidable (<c>A22</c>).</summary>
    Autoliquidable,
}

/// <summary>
/// Entidad de dominio <c>GarantiaReal</c> (<c>cre_garantia_real</c>):
/// modela garantías prendarias, hipotecarias y autoliquidables con avalúo y valor de realización
/// expresados en <see cref="Dinero"/> (centavos enteros <c>long</c>).
/// </summary>
public sealed class GarantiaReal
{
    public const int LongitudMaximaTexto = 200;
    public const int LongitudMaximaDescripcion = 2000;

    private GarantiaReal(
        Guid garantiaId,
        TipoGarantiaReal tipo,
        string numeroRegistro,
        Guid personaPropietariaId,
        string descripcion,
        Dinero valorAvaluo,
        Dinero valorRealizacion,
        DateOnly fechaAvaluo,
        string? perito)
    {
        GarantiaId = garantiaId;
        Tipo = tipo;
        NumeroRegistro = numeroRegistro;
        PersonaPropietariaId = personaPropietariaId;
        Descripcion = descripcion;
        ValorAvaluo = valorAvaluo;
        ValorRealizacion = valorRealizacion;
        FechaAvaluo = fechaAvaluo;
        Perito = perito;
    }

    public Guid GarantiaId { get; }
    public TipoGarantiaReal Tipo { get; }
    public string NumeroRegistro { get; }
    public Guid PersonaPropietariaId { get; }
    public string Descripcion { get; }
    public Dinero ValorAvaluo { get; private set; }
    public Dinero ValorRealizacion { get; private set; }
    public DateOnly FechaAvaluo { get; private set; }
    public string? Perito { get; private set; }

    /// <summary>Crea y valida una garantía real o autoliquidable con su avalúo inicial en centavos.</summary>
    public static Resultado<GarantiaReal> Crear(
        Guid garantiaId,
        TipoGarantiaReal tipo,
        string numeroRegistro,
        Guid personaPropietariaId,
        string descripcion,
        Dinero valorAvaluo,
        Dinero valorRealizacion,
        DateOnly fechaAvaluo,
        string? perito = null)
    {
        if (garantiaId == Guid.Empty || personaPropietariaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-ID",
                "Los identificadores de la garantía y de la persona propietaria son obligatorios.");
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-TIPO",
                "El tipo de garantía real debe ser A12 (prendaria), A13 (hipotecaria) o A22 (autoliquidable).");
        }

        var registroLimpio = (numeroRegistro ?? string.Empty).Trim();
        if (registroLimpio.Length == 0 || registroLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-REGISTRO",
                $"El número de registro de la garantía es obligatorio y no supera {LongitudMaximaTexto} caracteres.");
        }

        var descripcionLimpia = (descripcion ?? string.Empty).Trim();
        if (descripcionLimpia.Length == 0 || descripcionLimpia.Length > LongitudMaximaDescripcion)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-DESCRIPCION",
                $"La descripción de la garantía es obligatoria y no supera {LongitudMaximaDescripcion} caracteres.");
        }

        var validacionAvaluo = ValidarAvaluo(valorAvaluo, valorRealizacion, fechaAvaluo, perito);
        if (validacionAvaluo.EsFallo)
        {
            return validacionAvaluo.Error;
        }

        return new GarantiaReal(
            garantiaId,
            tipo,
            registroLimpio,
            personaPropietariaId,
            descripcionLimpia,
            valorAvaluo,
            valorRealizacion,
            fechaAvaluo,
            NormalizarPerito(perito));
    }

    /// <summary>
    /// Registra un nuevo avalúo vigente sobre la garantía real (<c>GarantiaReal.revaluar</c>;
    /// ).
    /// </summary>
    public Resultado Revaluar(
        Dinero nuevoValorAvaluo,
        Dinero nuevoValorRealizacion,
        DateOnly nuevaFechaAvaluo,
        string? nuevoPerito = null)
    {
        var validacionAvaluo = ValidarAvaluo(nuevoValorAvaluo, nuevoValorRealizacion, nuevaFechaAvaluo, nuevoPerito);
        if (validacionAvaluo.EsFallo)
        {
            return validacionAvaluo.Error;
        }

        if (nuevaFechaAvaluo < FechaAvaluo)
        {
            return Error.Funcional(
                "E-CRE-AVALUO-FECHA",
                "La fecha del nuevo avalúo no puede ser anterior a la del último avalúo registrado.");
        }

        ValorAvaluo = nuevoValorAvaluo;
        ValorRealizacion = nuevoValorRealizacion;
        FechaAvaluo = nuevaFechaAvaluo;
        Perito = NormalizarPerito(nuevoPerito);
        return Resultado.Exito();
    }

    /// <summary>Reconstruye una garantía real desde persistencia confiable.</summary>
    public static GarantiaReal Reconstruir(
        Guid garantiaId,
        TipoGarantiaReal tipo,
        string numeroRegistro,
        Guid personaPropietariaId,
        string descripcion,
        Dinero valorAvaluo,
        Dinero valorRealizacion,
        DateOnly fechaAvaluo,
        string? perito) =>
        new(
            garantiaId,
            tipo,
            numeroRegistro,
            personaPropietariaId,
            descripcion,
            valorAvaluo,
            valorRealizacion,
            fechaAvaluo,
            perito);

    /// <summary>Convierte un texto de catálogo en <see cref="TipoGarantiaReal"/>.</summary>
    public static Resultado<TipoGarantiaReal> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpper(CultureInfo.InvariantCulture)) switch
        {
            "A12" or "PRENDARIA" => TipoGarantiaReal.Prendaria,
            "A13" or "HIPOTECARIA" => TipoGarantiaReal.Hipotecaria,
            "A22" or "AUTOLIQUIDABLE" => TipoGarantiaReal.Autoliquidable,
            _ => Error.Funcional(
                "E-CRE-GARANTIA-TIPO",
                "El tipo de garantía real debe ser A12 (prendaria), A13 (hipotecaria) o A22 (autoliquidable)."),
        };

    /// <summary>Devuelve el código normativo almacenado en <c>cre_garantia_real.tipo</c>.</summary>
    public string TipoComoTexto() => Tipo switch
    {
        TipoGarantiaReal.Prendaria => "A12",
        TipoGarantiaReal.Hipotecaria => "A13",
        TipoGarantiaReal.Autoliquidable => "A22",
        _ => throw new InvalidOperationException("Tipo de garantía real no soportado."),
    };

    private static Resultado ValidarAvaluo(
        Dinero valorAvaluo,
        Dinero valorRealizacion,
        DateOnly fechaAvaluo,
        string? perito)
    {
        if (valorAvaluo.Centavos <= 0 || valorAvaluo.Centavos > Dinero.MaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-AVALUO-INVALIDO",
                "El valor de avalúo debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (valorRealizacion.Centavos <= 0 || valorRealizacion.Centavos > valorAvaluo.Centavos)
        {
            return Error.Funcional(
                "E-CRE-REALIZACION-INVALIDO",
                "El valor de realización debe ser mayor que cero y no superar el valor del avalúo.");
        }

        if (fechaAvaluo == default)
        {
            return Error.Funcional(
                "E-CRE-AVALUO-FECHA",
                "La fecha del avalúo de la garantía es obligatoria.");
        }

        if (perito is not null && perito.Trim().Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-AVALUO-PERITO",
                $"El nombre del perito no debe superar {LongitudMaximaTexto} caracteres.");
        }

        return Resultado.Exito();
    }

    private static string? NormalizarPerito(string? perito) =>
        string.IsNullOrWhiteSpace(perito) ? null : perito.Trim();
}

/// <summary>
/// Vinculación de cobertura de una <see cref="GarantiaReal"/> sobre un crédito
/// (<c>cre_credito_garantia</c>).
/// </summary>
public sealed class VinculoGarantiaCredito
{
    private VinculoGarantiaCredito(
        Guid creditoId,
        Guid garantiaId,
        Dinero valorCubierto,
        DateOnly desde,
        DateOnly? hasta)
    {
        CreditoId = creditoId;
        GarantiaId = garantiaId;
        ValorCubierto = valorCubierto;
        Desde = desde;
        Hasta = hasta;
    }

    public Guid CreditoId { get; }
    public Guid GarantiaId { get; }
    public Dinero ValorCubierto { get; }
    public DateOnly Desde { get; }
    public DateOnly? Hasta { get; private set; }

    /// <summary>Crea un vínculo vigente de cobertura real sobre un crédito.</summary>
    public static Resultado<VinculoGarantiaCredito> Crear(
        Guid creditoId,
        Guid garantiaId,
        Dinero valorCubierto,
        DateOnly desde,
        Dinero valorRealizacionDisponible,
        DateOnly? hasta = null)
    {
        if (creditoId == Guid.Empty || garantiaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-ID",
                "Los identificadores del crédito y de la garantía real son obligatorios.");
        }

        if (valorCubierto.Centavos <= 0 || valorCubierto.Centavos > Dinero.MaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-COBERTURA-INVALIDA",
                "El valor cubierto por la garantía debe ser mayor que cero.");
        }

        if (valorCubierto.Centavos > valorRealizacionDisponible.Centavos)
        {
            return Error.Funcional(
                "E-CRE-COBERTURA-EXCEDIDA",
                "El valor cubierto supera el valor de realización disponible de la garantía real.");
        }

        if (desde == default)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-FECHA",
                "La fecha de inicio de cobertura de la garantía es obligatoria.");
        }

        if (hasta is { } fechaFin && fechaFin < desde)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-FECHA",
                "La fecha de liberación de la garantía no puede ser anterior a la fecha de inicio.");
        }

        return new VinculoGarantiaCredito(creditoId, garantiaId, valorCubierto, desde, hasta);
    }

    /// <summary>Libera la cobertura real cuando el crédito ha sido cancelado.</summary>
    public Resultado Liberar(DateOnly fechaLiberacion)
    {
        if (Hasta.HasValue)
        {
            return Resultado.Exito();
        }

        if (fechaLiberacion == default || fechaLiberacion < Desde)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-FECHA",
                "La fecha de liberación de la garantía no puede ser anterior a su vigencia.");
        }

        Hasta = fechaLiberacion;
        return Resultado.Exito();
    }

    /// <summary>Reconstruye un vínculo crédito-garantía desde persistencia confiable.</summary>
    public static VinculoGarantiaCredito Reconstruir(
        Guid creditoId,
        Guid garantiaId,
        Dinero valorCubierto,
        DateOnly desde,
        DateOnly? hasta) =>
        new(creditoId, garantiaId, valorCubierto, desde, hasta);
}

/// <summary>Resultado de dominio al vincular un garante personal y bloquear su ahorro.</summary>
public sealed record ResultadoBloqueoGarante(
    GaranteCredito Garante,
    BloqueoAhorro Bloqueo,
    CuentaAhorro CuentaGarante);

/// <summary>Resultado de dominio al liberar garantías reales y bloqueos de garantes tras cancelar un crédito.</summary>
public sealed record ResultadoLiberacionGarantias(
    IReadOnlyList<VinculoGarantiaCredito> VinculosLiberados,
    IReadOnlyList<BloqueoAhorro> BloqueosLiberados,
    IReadOnlyList<CuentaAhorro> CuentasActualizadas);

/// <summary>
/// Reglas de negocio puras para registro de garantías, bloqueo de ahorro de garantes y liberación
/// al cancelar un crédito.
/// </summary>
public static class ReglasGarantiaCredito
{
    /// <summary>Verifica que el crédito se encuentre en un estado apto para recibir garantías (<c>CONCEDIDO</c> o <c>VIGENTE</c>).</summary>
    public static Resultado ValidarCreditoAdmiteGarantia(Dominio.Credito.Credito credito)
    {
        ArgumentNullException.ThrowIfNull(credito);

        if (credito.Estado is not (EstadoCredito.Concedido or EstadoCredito.Vigente))
        {
            return Error.Funcional(
                "E-CRE-CREDITO-ESTADO",
                "Solo se pueden registrar garantías sobre créditos en estado CONCEDIDO o VIGENTE.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Calcula el bloqueo en centavos del porcentaje pactado sobre el monto del crédito,
    /// valida la cuenta y el saldo disponible del garante y aplica el bloqueo (<c>CuentaAhorro.bloquear</c>).
    /// </summary>
    public static Resultado<ResultadoBloqueoGarante> BloquearAhorroGarante(
        Dominio.Credito.Credito credito,
        Guid socioGaranteId,
        Tasa pctBloqueo,
        CuentaAhorro cuentaGarante,
        Dinero saldoDisponibleGarante,
        DateOnly fechaOperativa)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(cuentaGarante);

        var estadoRes = ValidarCreditoAdmiteGarantia(credito);
        if (estadoRes.EsFallo)
        {
            return estadoRes.Error;
        }

        if (pctBloqueo.Millonesimas <= 0 || pctBloqueo.Millonesimas > Tasa.CienPorCientoMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-BLOQUEO",
                "El porcentaje de bloqueo del garante debe ser mayor que 0 % y no superar el 100 %.");
        }

        var garanteRes = GaranteCredito.Crear(
            Guid.CreateVersion7(),
            credito.CreditoId,
            socioGaranteId,
            credito.SocioId,
            pctBloqueo);
        if (garanteRes.EsFallo)
        {
            return garanteRes.Error;
        }

        if (cuentaGarante.SocioId != socioGaranteId)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-GARANTE",
                "La cuenta de ahorro indicada no pertenece al socio garante.");
        }

        if (cuentaGarante.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta de ahorro del garante está cancelada y no admite bloqueos.");
        }

        if (cuentaGarante.Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional(
                "E-AHO-CUENTA-BLOQUEADA",
                "La cuenta de ahorro del garante se encuentra bloqueada y no puede garantizar la operación.");
        }

        var montoBloqueo = credito.Monto.AplicarTasa(pctBloqueo);
        if (montoBloqueo.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-GARANTE-BLOQUEO",
                "El monto calculado a bloquear para el garante debe ser mayor que cero centavos.");
        }

        if (saldoDisponibleGarante.Centavos < montoBloqueo.Centavos)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                $"El garante no dispone de saldo suficiente (disponible USD {saldoDisponibleGarante}, requerido USD {montoBloqueo}).");
        }

        var bloqueoRes = BloqueoAhorro.CrearBloqueoCredito(
            Guid.CreateVersion7(),
            cuentaGarante.CuentaAhorroId,
            TipoBloqueoAhorro.Garante,
            credito.CreditoId,
            montoBloqueo,
            fechaOperativa);
        if (bloqueoRes.EsFallo)
        {
            return bloqueoRes.Error;
        }

        var bloqueoCuentaRes = cuentaGarante.Bloquear(montoBloqueo, saldoDisponibleGarante);
        if (bloqueoCuentaRes.EsFallo)
        {
            return bloqueoCuentaRes.Error;
        }

        return new ResultadoBloqueoGarante(garanteRes.Valor, bloqueoRes.Valor, cuentaGarante);
    }

    /// <summary>
    /// Libera las garantías reales vigentes y los bloqueos de ahorro de garantes cuando el crédito
    /// se encuentra en estado <c>CANCELADO</c>.
    /// </summary>
    public static Resultado<ResultadoLiberacionGarantias> LiberarAlCancelarCredito(
        Dominio.Credito.Credito credito,
        DateOnly fechaLiberacion,
        IReadOnlyList<VinculoGarantiaCredito> vinculosReales,
        IReadOnlyList<BloqueoAhorro> bloqueosGarante,
        IReadOnlyDictionary<Guid, CuentaAhorro> cuentasGarantes)
    {
        ArgumentNullException.ThrowIfNull(credito);
        ArgumentNullException.ThrowIfNull(vinculosReales);
        ArgumentNullException.ThrowIfNull(bloqueosGarante);
        ArgumentNullException.ThrowIfNull(cuentasGarantes);

        if (credito.Estado != EstadoCredito.Cancelado)
        {
            return Error.Funcional(
                "E-CRE-CREDITO-NO-CANCELADO",
                "Solo se pueden liberar garantías de un crédito en estado CANCELADO.");
        }

        if (fechaLiberacion == default)
        {
            return Error.Funcional(
                "E-CRE-GARANTIA-FECHA",
                "La fecha de liberación de garantías es obligatoria.");
        }

        // Validar el lote completo, incluidos los importes acumulados de una misma cuenta.
        var vinculos = new List<VinculoGarantiaCredito>();
        var idsGarantias = new HashSet<Guid>();
        foreach (var vinculo in vinculosReales)
        {
            if (vinculo is null || vinculo.CreditoId != credito.CreditoId)
            {
                return Error.Funcional("E-CRE-GARANTIA-ID", "La garantía no pertenece al crédito cancelado.");
            }

            if (vinculo.Hasta.HasValue)
            {
                continue;
            }

            if (fechaLiberacion < vinculo.Desde || !idsGarantias.Add(vinculo.GarantiaId))
            {
                return Error.Funcional("E-CRE-GARANTIA-FECHA", "La garantía se repite o todavía no ha iniciado su vigencia.");
            }

            vinculos.Add(vinculo);
        }

        var bloqueos = new List<BloqueoAhorro>();
        var idsBloqueos = new HashSet<Guid>();
        var liberaciones = new Dictionary<CuentaAhorro, Dinero>();
        foreach (var bloqueo in bloqueosGarante)
        {
            if (bloqueo is null || bloqueo.CreditoId != credito.CreditoId || bloqueo.Tipo != TipoBloqueoAhorro.Garante)
            {
                return Error.Funcional("E-CRE-GARANTIA-ID", "El bloqueo no pertenece a un garante del crédito cancelado.");
            }

            if (bloqueo.Estado != EstadoBloqueoAhorro.Vigente)
            {
                continue;
            }

            if (!idsBloqueos.Add(bloqueo.BloqueoId) || fechaLiberacion < bloqueo.Desde ||
                bloqueo.CuentaAhorroId is not { } id || !cuentasGarantes.TryGetValue(id, out var cuenta) ||
                cuenta is null || cuenta.CuentaAhorroId != id || cuenta.Estado == EstadoCuentaAhorro.Cancelada)
            {
                return Error.Funcional("E-AHO-CUENTA-GARANTE", "El bloqueo se repite o no puede liberarse en la cuenta y fecha indicadas.");
            }

            var acumulado = liberaciones.GetValueOrDefault(cuenta);
            if (bloqueo.Valor.Centavos <= 0 || bloqueo.Valor.Centavos > cuenta.SaldoBloqueado.Centavos - acumulado.Centavos)
            {
                return Error.Funcional("E-AHO-MONTO-INVALIDO", "La liberación excede el saldo bloqueado del garante.");
            }

            liberaciones[cuenta] = acumulado + bloqueo.Valor;
            bloqueos.Add(bloqueo);
        }

        foreach (var vinculo in vinculos)
        {
            vinculo.Liberar(fechaLiberacion);
        }

        foreach (var bloqueo in bloqueos)
        {
            bloqueo.Liberar(levantamientoNumero: null, fechaLiberacion);
        }

        foreach (var (cuenta, monto) in liberaciones)
        {
            cuenta.Liberar(monto);
        }

        return new ResultadoLiberacionGarantias(vinculos, bloqueos, [.. liberaciones.Keys]);
    }
}
