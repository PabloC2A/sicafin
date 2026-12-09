using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>Dirección del movimiento de efectivo entre la caja de ventanilla y la bóveda (<c>CU-D1.6</c>).</summary>
public enum SentidoMovimientoBoveda
{
    /// <summary>Dotación o fondeo desde la bóveda hacia la caja de ventanilla.</summary>
    Dotacion,

    /// <summary>Devolución o entrega desde la caja de ventanilla hacia la bóveda.</summary>
    Devolucion,
}

/// <summary>
/// Reglas de dominio del movimiento de efectivo entre una caja de ventanilla y la bóveda
/// (<c>CU-D1.6</c>, <c>SCRUM-49</c>).
/// </summary>
public static class MovimientoBoveda
{
    /// <summary>Código de error cuando el sentido de movimiento no es reconocido.</summary>
    public const string CodigoSentidoInvalido = "E-TES-BOVEDA-SENTIDO-INVALIDO";

    /// <summary>Código de error cuando el monto del movimiento es inválido.</summary>
    public const string CodigoMontoInvalido = "E-TES-BOVEDA-MONTO-INVALIDO";

    /// <summary>Convierte un texto de entrada o código de dirección en <see cref="SentidoMovimientoBoveda"/>.</summary>
    public static Resultado<SentidoMovimientoBoveda> ParsearSentido(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "DOTACION" or "DOTACIÓN" or "DESDE_BOVEDA" or "I" => SentidoMovimientoBoveda.Dotacion,
            "DEVOLUCION" or "DEVOLUCIÓN" or "HACIA_BOVEDA" or "ENTREGA" or "E" => SentidoMovimientoBoveda.Devolucion,
            _ => Error.Funcional(
                CodigoSentidoInvalido,
                "El sentido del movimiento debe ser DOTACION (bóveda a caja) o DEVOLUCION (caja a bóveda)."),
        };

    /// <summary>Devuelve el literal canónico para persistencia y contratos de <paramref name="sentido"/>.</summary>
    public static string FormatearSentido(SentidoMovimientoBoveda sentido) => sentido switch
    {
        SentidoMovimientoBoveda.Dotacion => "DOTACION",
        SentidoMovimientoBoveda.Devolucion => "DEVOLUCION",
        _ => throw new ArgumentOutOfRangeException(nameof(sentido), sentido, "Sentido de movimiento no soportado."),
    };

    /// <summary>
    /// Valida las invariantes de dominio del movimiento entre caja y bóveda antes de la
    /// contabilización (<c>CA-1</c>, <c>CA-2</c>, <c>CA-4</c>).
    /// </summary>
    public static Resultado ValidarMovimiento(
        Caja cajaVentanilla,
        TurnoCaja turno,
        SentidoMovimientoBoveda sentido,
        Dinero monto,
        Caja? cajaBoveda = null)
    {
        ArgumentNullException.ThrowIfNull(cajaVentanilla);
        ArgumentNullException.ThrowIfNull(turno);

        if (turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para mover efectivo con la bóveda (R-01).");
        }

        if (turno.CajaId != cajaVentanilla.CajaId)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJA-NO-COINCIDE",
                "El turno indicado no corresponde a la caja de ventanilla.");
        }

        if (cajaVentanilla.Tipo != TipoCaja.Ventanilla)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJA-NO-VENTANILLA",
                "El movimiento con bóveda solo puede operarse desde un turno de caja de ventanilla.");
        }

        if (monto.Centavos <= 0 || monto.Centavos > Caja.MontoMaximoCentavos)
        {
            return Error.Funcional(
                CodigoMontoInvalido,
                "El monto del movimiento con bóveda debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (cajaBoveda is not null)
        {
            if (cajaBoveda.Tipo != TipoCaja.Fondo)
            {
                return Error.Funcional(
                    "E-TES-BOVEDA-TIPO-INVALIDO",
                    "La caja de bóveda debe estar configurada con tipo FONDO.");
            }

            if (cajaBoveda.CajaId == cajaVentanilla.CajaId)
            {
                return Error.Funcional(
                    "E-TES-BOVEDA-MISMA-CAJA",
                    "La bóveda origen/destino debe ser distinta de la caja de ventanilla.");
            }

            if (cajaBoveda.OficinaId != cajaVentanilla.OficinaId)
            {
                return Error.Funcional(
                    "E-TES-BOVEDA-OFICINA-DISTINTA",
                    "La bóveda debe pertenecer a la misma oficina que la caja de ventanilla.");
            }
        }

        if (sentido == SentidoMovimientoBoveda.Dotacion)
        {
            return cajaVentanilla.ValidarDotacion(turno.SaldoSistema, monto);
        }

        return turno.SaldoSistema.Centavos < monto.Centavos
            ? Error.Funcional(
                "E-TES-TURNO-SALDO-INSUFICIENTE",
                $"El turno no dispone de saldo suficiente (USD {turno.SaldoSistema}) para devolver USD {monto} a la bóveda.")
            : Resultado.Exito();
    }

    /// <summary>Determina si el tipo de transacción exige doble firma de supervisor para <paramref name="monto"/> (<c>R-03</c>).</summary>
    public static bool RequiereDobleFirma(TipoTransaccionDatos tipo, Dinero monto, Dinero? umbralParametrico = null)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        var porTipo = tipo.RequiereDobleFirma &&
            (tipo.MontoDobleFirma.Centavos == 0 || monto.Centavos >= tipo.MontoDobleFirma.Centavos);
        var porParametro = umbralParametrico is { } umbral && monto.Centavos >= umbral.Centavos;
        return porTipo || porParametro;
    }
}
