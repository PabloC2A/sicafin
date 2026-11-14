using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja;

/// <summary>
/// Turno de un cajero en una ventanilla (abierto o cerrado). El cajero abre con un fondo, opera entradas/salidas y cierra
/// contando el físico: la diferencia (sobrante + / faltante -) queda
/// registrada y auditada.
/// </summary>
public sealed class TurnoCaja : AgregadoRaiz
{
    public Guid CajaId { get; private set; }
    public Guid PersonalId { get; private set; }
    public DateTime AperturaEn { get; private set; }
    public string AbiertoPor { get; private set; } = null!;
    /// <summary>Usuario operador del turno (cajero asignado). Puede diferir de
    /// quien lo abrió (p. ej. un supervisor): el efectivo lo mueve el operador.</summary>
    public string OperadorUsuario { get; private set; } = null!;
    public decimal SaldoInicial { get; private set; }
    public decimal SaldoSistema { get; private set; }
    public EstadoTurno Estado { get; private set; }
    private readonly List<MovimientoCaja> _movimientos = [];

    public IReadOnlyList<MovimientoCaja> Movimientos => _movimientos.AsReadOnly();
    public DateTime? CierreEn { get; private set; }
    public string? CerradoPor { get; private set; }
    public decimal? SaldoConteo { get; private set; }

    private TurnoCaja() { }

    public static TurnoCaja Abrir(
        Guid cajaId,
        Guid personalId,
        decimal saldoInicial,
        string abiertoPor,
        DateTime? aperturaEn = null,
        string? operadorUsuario = null,
        DateOnly? fechaOperativa = null)
    {
        if (cajaId == Guid.Empty)
            throw new DomainException("La caja es obligatoria.");
        if (personalId == Guid.Empty)
            throw new DomainException("El cajero es obligatorio.");
        if (string.IsNullOrWhiteSpace(abiertoPor))
            throw new DomainException("El usuario que abre es obligatorio.");
        if (operadorUsuario is not null && string.IsNullOrWhiteSpace(operadorUsuario))
            throw new DomainException("El usuario operador no es válido.");
        if (saldoInicial < 0)
            throw new DomainException("El fondo inicial no puede ser negativo.");
        if (Math.Round(saldoInicial, 2) != saldoInicial)
            throw new DomainException("El fondo inicial admite máximo 2 decimales (USD).");

        var turno = new TurnoCaja
        {
            CajaId = cajaId,
            PersonalId = personalId,
            AperturaEn = aperturaEn ?? DateTime.UtcNow,
            AbiertoPor = abiertoPor.Trim(),
            OperadorUsuario = (operadorUsuario ?? abiertoPor).Trim(),
            SaldoInicial = saldoInicial,
            SaldoSistema = saldoInicial,
            Estado = EstadoTurno.Abierto
        };

        if (saldoInicial > 0)
            turno._movimientos.Add(new MovimientoCaja(
                TipoMovimientoCaja.Apertura, saldoInicial,
                abiertoPor.Trim(), "Fondo inicial del turno",
                fechaOperativa ?? (aperturaEn.HasValue ? DateOnly.FromDateTime(aperturaEn.Value) : null)));

        turno.AgregarEvento(new Eventos.TurnoAbierto(turno.Id, turno.CajaId, turno.PersonalId, turno.SaldoInicial));
        return turno;
    }

    public bool EstaAbierto => Estado == EstadoTurno.Abierto;

    /// <summary>
    /// El turno es de su operador (cajero asignado): solo ese usuario mueve
    /// su efectivo, aunque lo haya abierto un supervisor.
    /// </summary>
    public bool PerteneceA(string usuarioId)
        => string.Equals(OperadorUsuario, usuarioId?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Registra una entrada/salida/ajuste. Por aquí pasarán los depósitos,
    /// retiros y cobros de los módulos de Ahorros y Créditos.
    /// </summary>
    public MovimientoCaja RegistrarMovimiento(
        TipoMovimientoCaja tipo,
        decimal monto,
        string usuarioId,
        string? descripcion = null,
        DateOnly? fechaValor = null,
        Guid? operacionId = null)
    {
        if (!EstaAbierto)
            throw new DomainException("El turno está cerrado; no admite movimientos.");
        if (tipo == TipoMovimientoCaja.Apertura)
            throw new DomainException("La apertura solo se registra al abrir el turno.");

        var movimiento = new MovimientoCaja(tipo, monto, usuarioId, descripcion, fechaValor, operacionId);

        if (SaldoSistema + movimiento.Efecto < 0)
            throw new DomainException(
                $"Fondos insuficientes en caja (saldo {SaldoSistema:N2}).");

        _movimientos.Add(movimiento);
        SaldoSistema += movimiento.Efecto;
        ModificadoEn = DateTime.UtcNow;
        return movimiento;
    }

    /// <summary>
    /// Cierra contando el físico. Diferencia = conteo - sistema
    /// (+ sobrante, - faltante, 0 cuadrado).
    /// </summary>
    public void Cerrar(decimal saldoConteo, string cerradoPor, DateTime? cierreEn = null)
    {
        if (!EstaAbierto)
            throw new DomainException("El turno ya está cerrado.");
        if (string.IsNullOrWhiteSpace(cerradoPor))
            throw new DomainException("El usuario que cierra es obligatorio.");
        if (saldoConteo < 0)
            throw new DomainException("El conteo físico no puede ser negativo.");
        if (Math.Round(saldoConteo, 2) != saldoConteo)
            throw new DomainException("El conteo admite máximo 2 decimales (USD).");

        var instanteCierre = cierreEn ?? DateTime.UtcNow;
        if (instanteCierre < AperturaEn)
            throw new DomainException("El cierre no puede ser anterior a la apertura del turno.");

        Estado = EstadoTurno.Cerrado;
        CierreEn = instanteCierre;
        CerradoPor = cerradoPor.Trim();
        SaldoConteo = saldoConteo;
        ModificadoEn = DateTime.UtcNow;

        AgregarEvento(new Eventos.TurnoCerrado(Id, CajaId, PersonalId, Diferencia!.Value));
    }

    public decimal? Diferencia =>
        Estado == EstadoTurno.Cerrado && SaldoConteo.HasValue
            ? SaldoConteo.Value - SaldoSistema
            : null;
}

