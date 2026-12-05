using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.CajaYTesoreria;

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
    {
        TurnoId = turnoId;
        CajaId = cajaId;
        CajeroId = cajeroId;
        Fecha = fecha;
        SaldoInicial = saldoInicial;
        SaldoSistema = saldoInicial;
        Estado = EstadoTurno.Abierto;
    }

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
    public Dinero SaldoSistema { get; }

    /// <summary>Estado operativo del turno.</summary>
    public EstadoTurno Estado { get; }
}
