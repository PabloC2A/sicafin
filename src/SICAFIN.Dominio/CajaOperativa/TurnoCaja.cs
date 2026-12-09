using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.CajaOperativa;

/// <summary>Estado operativo de un turno de caja.</summary>
public enum EstadoTurno
{
    Abierto,
    Cerrado,
}

/// <summary>Turno de una caja operada por un cajero en una fecha operativa.</summary>
public sealed class TurnoCaja
{
    internal TurnoCaja(Guid turnoId, Guid cajaId, Guid cajeroId, DateOnly fecha, Dinero saldoInicial)
        : this(turnoId, cajaId, cajeroId, fecha, saldoInicial, saldoInicial, EstadoTurno.Abierto)
    {
    }

    private TurnoCaja(
        Guid turnoId,
        Guid cajaId,
        Guid cajeroId,
        DateOnly fecha,
        Dinero saldoInicial,
        Dinero saldoSistema,
        EstadoTurno estado)
    {
        TurnoId = turnoId;
        CajaId = cajaId;
        CajeroId = cajeroId;
        Fecha = fecha;
        SaldoInicial = saldoInicial;
        SaldoSistema = saldoSistema;
        Estado = estado;
    }

    /// <summary>Reconstruye un turno de caja desde almacenamiento confiable.</summary>
    public static TurnoCaja Reconstruir(
        Guid turnoId,
        Guid cajaId,
        Guid cajeroId,
        DateOnly fecha,
        Dinero saldoInicial,
        Dinero saldoSistema,
        EstadoTurno estado) =>
        new(turnoId, cajaId, cajeroId, fecha, saldoInicial, saldoSistema, estado);

    /// <summary>Registra un movimiento de efectivo en el turno abierto actualizando su saldo de sistema (<c>CU-D1.2</c>, <c>ES-06</c>).</summary>
    public Resultado Registrar(Dinero monto, bool esIngreso = true)
    {
        if (Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(CodigosError.Tes001, "El turno está cerrado y no admite nuevos movimientos.");
        }

        if (monto.Centavos <= 0)
        {
            return Error.Funcional("E-TES-TURNO-MONTO-INVALIDO", "El monto a registrar en el turno debe ser mayor que cero.");
        }

        long nuevoSaldoCentavos;
        try
        {
            nuevoSaldoCentavos = esIngreso
                ? checked(SaldoSistema.Centavos + monto.Centavos)
                : checked(SaldoSistema.Centavos - monto.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional("E-TES-TURNO-SALDO-INVALIDO", "El saldo del turno supera el máximo permitido.");
        }

        if (nuevoSaldoCentavos < 0)
        {
            return Error.Funcional("E-TES-TURNO-SALDO-INSUFICIENTE", "El turno no dispone de saldo de efectivo suficiente para el egreso.");
        }

        if (nuevoSaldoCentavos > Dinero.MaximoCentavos)
        {
            return Error.Funcional("E-TES-TURNO-SALDO-INVALIDO", "El saldo del turno supera el máximo permitido.");
        }

        SaldoSistema = Dinero.DeCentavos(nuevoSaldoCentavos);
        return Resultado.Exito();
    }

    /// <summary>Cierra el turno únicamente con un arqueo cerrado y su acta firmada adjunta (<c>SCRUM-48</c>, <c>ES-06</c>).</summary>
    public Resultado Cerrar(ArqueoCaja arqueo)
    {
        ArgumentNullException.ThrowIfNull(arqueo);

        if (Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(CodigosError.Tes001, "El turno está cerrado. Consulte sus movimientos y el cierre registrado.");
        }

        if (arqueo.TurnoId != TurnoId || arqueo.CajaId != CajaId)
        {
            return Error.Funcional("E-TES-ARQUEO-TURNO-INVALIDO", "El arqueo indicado no pertenece a este turno.");
        }

        if (arqueo.Tipo != TipoArqueo.CierreDiario)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-TIPO-INVALIDO",
                "El turno solo puede cerrarse con un arqueo de cierre diario.");
        }

        if (arqueo.TotalSistema != SaldoSistema)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-SALDO-DESACTUALIZADO",
                "El saldo del sistema del arqueo no coincide con el saldo actual del turno.");
        }

        if (arqueo.Estado != EstadoArqueo.Cerrado || arqueo.ArchivoId is null || arqueo.ArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-ARQUEO-NO-CERRADO",
                "El arqueo debe estar cerrado y contar con su acta firmada para cerrar el turno.");
        }

        Estado = EstadoTurno.Cerrado;
        return Resultado.Exito();
    }

    /// <summary>Convierte el literal SQLite (<c>ABIERTO</c> o <c>CERRADO</c>) hacia <see cref="EstadoTurno"/>.</summary>
    public static Resultado<EstadoTurno> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ABIERTO" => EstadoTurno.Abierto,
            "CERRADO" => EstadoTurno.Cerrado,
            _ => Error.Funcional("E-TES-TURNO-ESTADO-INVALIDO", "El estado del turno debe ser ABIERTO o CERRADO."),
        };

    /// <summary>Devuelve el literal canónico SQLite para <see cref="Estado"/>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoTurno.Abierto => "ABIERTO",
        EstadoTurno.Cerrado => "CERRADO",
        _ => throw new InvalidOperationException("Estado de turno no soportado."),
    };

    /// <summary>Rechaza otra apertura si la caja o el cajero ya tienen un turno abierto.</summary>
    public static Resultado ValidarDisponibilidad(bool cajaOcupada, bool cajeroOcupado)
    {
        if (cajaOcupada)
        {
            return Error.Funcional(CodigosError.Tes008, "La caja ya tiene un turno abierto. Consulte ese turno antes de abrir otro.");
        }

        return cajeroOcupado
            ? Error.Funcional(CodigosError.Tes009, "El cajero ya tiene un turno abierto en otra caja. Consulte ese turno antes de continuar.")
            : Resultado.Exito();
    }

    /// <summary>Identificador del turno.</summary>
    public Guid TurnoId { get; }

    /// <summary>Caja en que se atiende el turno.</summary>
    public Guid CajaId { get; }

    /// <summary>Usuario que atiende el turno.</summary>
    public Guid CajeroId { get; }

    /// <summary>Fecha operativa a la que pertenece el turno.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Efectivo declarado al abrir el turno.</summary>
    public Dinero SaldoInicial { get; }

    /// <summary>Saldo de efectivo calculado por el sistema.</summary>
    public Dinero SaldoSistema { get; private set; }

    /// <summary>Estado operativo del turno.</summary>
    public EstadoTurno Estado { get; private set; }
}
