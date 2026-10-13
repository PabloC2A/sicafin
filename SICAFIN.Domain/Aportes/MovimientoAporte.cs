using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes;

/// <summary>
/// Renglón de compras/devoluciones de certificados (equiv. share transactions).
/// </summary>
public sealed class MovimientoAporte : ValueObject
{
    public TipoMovimientoAporte Tipo { get; private init; }
    public int Certificados { get; private init; }
    public decimal ValorNominal { get; private init; }
    public decimal Total => Certificados * ValorNominal;
    public DateTime Fecha { get; private init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public Guid? TurnoId { get; private init; }
    public Guid? MedioPagoId { get; private init; }
    public string? Referencia { get; private init; }
    public string? Banco { get; private init; }

    /// <summary>Ejercicio al que pertenece un dividendo; nulo en los demás movimientos.</summary>
    public int? Ejercicio { get; private init; }

    private MovimientoAporte() { }

    public MovimientoAporte(
        TipoMovimientoAporte tipo,
        int certificados,
        decimal valorNominal,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null,
        DateOnly? fechaValor = null,
        int? ejercicio = null)
    {
        if (certificados <= 0)
            throw new DomainException("Los certificados deben ser mayores a cero.");
        if (valorNominal <= 0)
            throw new DomainException("El valor nominal debe ser mayor a cero.");
        if (Math.Round(valorNominal, 2) != valorNominal)
            throw new DomainException("El valor nominal admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        Tipo = tipo;
        Certificados = certificados;
        ValorNominal = valorNominal;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor ?? DateOnly.FromDateTime(DateTime.Now);
        UsuarioId = usuarioId.Trim();
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        MedioPagoId = medioPagoId == Guid.Empty ? null : medioPagoId;
        Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        Banco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
        Ejercicio = ejercicio is > 0 ? ejercicio : null;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Certificados;
        yield return ValorNominal;
        yield return Fecha;
        yield return FechaValor;
        yield return UsuarioId;
        yield return TurnoId;
        yield return MedioPagoId;
        yield return Referencia;
        yield return Banco;
        yield return Ejercicio;
    }
}
