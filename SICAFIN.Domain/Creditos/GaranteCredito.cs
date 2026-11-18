using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Traducción de m_guarantor (Guarantor): socio o externo que avala el crédito.
/// Guarda foto de nombres/cedula para trazabilidad. Patrón State simple:
/// Activo → Ejecutado (cobro al garante) o Liberado (crédito pagado).
/// </summary>
public sealed class GaranteCredito : ValueObject
{
    /// <summary>Identidad estable del renglón (mapea a la columna Id existente).
    /// Sin valor inicial a propósito: EF genera el GUID al insertar. Un valor
    /// no-default haría que DetectChanges marque el renglón nuevo como Modified.</summary>
    public Guid Id { get; private set; }

    public Guid ClienteId { get; private init; }
    public string Nombres { get; private init; } = null!;
    public string Cedula { get; private init; } = null!;
    public decimal MontoGarantia { get; private init; }
    public TipoGarante Tipo { get; private init; } = TipoGarante.Socio;
    public EstadoGarante Estado { get; private set; } = EstadoGarante.Activo;
    public decimal MontoEjecutado { get; private set; }

    public GaranteCredito(
        Guid clienteId,
        string nombres,
        string cedula,
        decimal montoGarantia,
        TipoGarante tipo = TipoGarante.Socio)
    {
        if (clienteId == Guid.Empty && tipo == TipoGarante.Socio)
            throw new DomainException("El cliente garante es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombres))
            throw new DomainException("Los nombres del garante son obligatorios.");
        if (string.IsNullOrWhiteSpace(cedula))
            throw new DomainException("La cédula del garante es obligatoria.");
        if (montoGarantia <= 0)
            throw new DomainException("El monto de garantía debe ser mayor a cero.");

        ClienteId = clienteId;
        Nombres = nombres.Trim();
        Cedula = cedula.Trim();
        MontoGarantia = montoGarantia;
        Tipo = tipo;
    }

    public decimal SaldoGarantia => MontoGarantia - MontoEjecutado;

    internal void Ejecutar(decimal monto)
    {
        if (Estado != EstadoGarante.Activo)
            throw new DomainException("Solo se ejecuta a garantes activos.");
        if (monto <= 0)
            throw new DomainException("El monto a ejecutar debe ser mayor a cero.");
        if (monto > SaldoGarantia)
            throw new DomainException("El monto excede el saldo de garantía.");

        MontoEjecutado += monto;
        if (SaldoGarantia == 0)
            Estado = EstadoGarante.Ejecutado;
    }

    internal void Liberar()
    {
        if (Estado != EstadoGarante.Activo)
            throw new DomainException("Solo se liberan garantes activos.");
        Estado = EstadoGarante.Liberado;
    }

    internal void ReactivarPorReversion()
    {
        if (Estado == EstadoGarante.Liberado)
            Estado = EstadoGarante.Activo;
    }

    internal void Retirar()
    {
        if (Estado != EstadoGarante.Activo)
            throw new DomainException("Solo se retiran garantes activos.");
        Estado = EstadoGarante.Retirado;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Id;
        yield return ClienteId;
        yield return Nombres;
        yield return Cedula;
        yield return MontoGarantia;
        yield return Tipo;
        yield return Estado;
        yield return MontoEjecutado;
    }
}
