using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>
/// Clasificación operativa admitida para una caja física (<c>tes_caja.tipo</c>; <c>S-06</c>:
/// la versión 1 opera con cajas y turnos, sin entidad separada de ventanillas).
/// </summary>
public enum TipoCaja
{
    Ventanilla,
    Fondo,
}

/// <summary>
/// Caja o fondo operativo asignado a una oficina de la institución (<c>tes_caja</c>;
/// <c>S-06</c>).
/// </summary>
public sealed class Caja
{
    /// <summary>Límite físico superior admitido por <c>tes_caja.limite_efectivo</c> en centavos.</summary>
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private Caja(
        Guid cajaId,
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limiteEfectivo)
    {
        CajaId = cajaId;
        OficinaId = oficinaId;
        Tipo = tipo;
        LimiteEfectivo = limiteEfectivo;
    }

    /// <summary>Identificador único de la caja (<c>tes_caja.caja_id</c>).</summary>
    public Guid CajaId { get; }

    /// <summary>Identificador de la oficina operativa a la que pertenece la caja.</summary>
    public Guid OficinaId { get; private set; }

    /// <summary>Tipo operativo de la caja (<see cref="TipoCaja.Ventanilla"/> o <see cref="TipoCaja.Fondo"/>).</summary>
    public TipoCaja Tipo { get; private set; }

    /// <summary>Límite máximo de efectivo autorizado en centavos (<c>limite_efectivo >= 0</c>).</summary>
    public Dinero LimiteEfectivo { get; private set; }

    /// <summary>Crea una nueva caja validando oficina, tipo y límite de efectivo no negativo.</summary>
    public static Resultado<Caja> Crear(
        Guid cajaId,
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limiteEfectivo)
    {
        if (cajaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-CAJA-ID-INVALIDO",
                "El identificador de la caja es obligatorio.");
        }

        var validacion = ValidarDatos(oficinaId, tipo, limiteEfectivo);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        return new Caja(cajaId, oficinaId, tipo, limiteEfectivo);
    }

    /// <summary>Reconstruye una caja desde almacenamiento confiable.</summary>
    public static Caja Reconstruir(
        Guid cajaId,
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limiteEfectivo) =>
        new(cajaId, oficinaId, tipo, limiteEfectivo);

    /// <summary>Actualiza la oficina, el tipo operativo y el límite de efectivo de la caja.</summary>
    public Resultado Actualizar(
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limiteEfectivo)
    {
        var validacion = ValidarDatos(oficinaId, tipo, limiteEfectivo);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        OficinaId = oficinaId;
        Tipo = tipo;
        LimiteEfectivo = limiteEfectivo;
        return Resultado.Exito();
    }

    /// <summary>Abre un turno en esta caja en la fecha operativa resuelta por la aplicación.</summary>
    public Resultado<TurnoCaja> AbrirTurno(Usuario cajero, Dinero saldoInicial, DateOnly fechaOperativa)
    {
        if (cajero is null || cajero.UsuarioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "La apertura requiere un cajero identificado.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional("E-TES-TURNO-FECHA-INVALIDA", "La fecha operativa es obligatoria.");
        }

        if (Tipo != TipoCaja.Ventanilla)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJA-NO-VENTANILLA",
                "Solo se abre un turno en una caja de tipo ventanilla.");
        }

        if (saldoInicial.Centavos < 0 || saldoInicial.Centavos > LimiteEfectivo.Centavos)
        {
            return Error.Funcional(
                "E-TES-TURNO-SALDO-INVALIDO",
                "El saldo inicial no puede ser negativo ni superar el límite de efectivo de la caja.");
        }

        return new TurnoCaja(Guid.CreateVersion7(), CajaId, cajero.UsuarioId, fechaOperativa, saldoInicial);
    }

    /// <summary>
    /// Valida que una dotación de efectivo desde la bóveda no deje la caja por encima de su
    /// <see cref="LimiteEfectivo"/> autorizado (flujo 2a).
    /// </summary>
    public Resultado ValidarDotacion(Dinero saldoActualTurno, Dinero montoDotacion)
    {
        if (Tipo != TipoCaja.Ventanilla)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJA-NO-VENTANILLA",
                "Solo una caja de tipo ventanilla admite dotación de efectivo desde la bóveda.");
        }

        if (montoDotacion.Centavos <= 0)
        {
            return Error.Funcional(
                "E-TES-BOVEDA-MONTO-INVALIDO",
                "El monto de la dotación desde la bóveda debe ser mayor que cero.");
        }

        long saldoProyectado;
        try
        {
            saldoProyectado = checked(saldoActualTurno.Centavos + montoDotacion.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional(
                "E-TES-CAJA-LIMITE-SUPERADO",
                "La dotación supera el límite de efectivo permitido para la caja.");
        }

        return saldoProyectado > LimiteEfectivo.Centavos
            ? Error.Funcional(
                "E-TES-CAJA-LIMITE-SUPERADO",
                $"La dotación de USD {montoDotacion} deja la caja sobre su límite de efectivo autorizado (USD {LimiteEfectivo}).")
            : Resultado.Exito();
    }

    /// <summary>Convierte el literal SQLite (<c>VENTANILLA</c> o <c>FONDO</c>) hacia <see cref="TipoCaja"/>.</summary>
    public static Resultado<TipoCaja> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "VENTANILLA" => TipoCaja.Ventanilla,
            "FONDO" => TipoCaja.Fondo,
            _ => Error.Funcional(
                "E-TES-CAJA-TIPO-INVALIDO",
                "El tipo de caja debe ser VENTANILLA o FONDO."),
        };

    /// <summary>Devuelve el literal canónico SQLite para el tipo de caja especificado.</summary>
    public static string FormatearTipo(TipoCaja tipo) => tipo switch
    {
        TipoCaja.Ventanilla => "VENTANILLA",
        TipoCaja.Fondo => "FONDO",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de caja no soportado."),
    };

    /// <summary>Devuelve el literal canónico SQLite de <see cref="Tipo"/>.</summary>
    public string TipoComoTexto() => FormatearTipo(Tipo);

    private static Resultado ValidarDatos(
        Guid oficinaId,
        TipoCaja tipo,
        Dinero limiteEfectivo)
    {
        if (oficinaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-CAJA-OFICINA-INVALIDA",
                "La caja debe asociarse a una oficina válida.");
        }

        if (!Enum.IsDefined(tipo))
        {
            return Error.Funcional(
                "E-TES-CAJA-TIPO-INVALIDO",
                "El tipo de caja debe ser VENTANILLA o FONDO.");
        }

        if (limiteEfectivo.Centavos < 0 || limiteEfectivo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-TES-CAJA-LIMITE-INVALIDO",
                "El límite de efectivo de la caja no puede ser negativo ni superar el máximo permitido.");
        }

        return Resultado.Exito();
    }
}
