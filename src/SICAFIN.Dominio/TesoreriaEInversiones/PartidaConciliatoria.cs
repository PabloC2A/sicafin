using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.TesoreriaEInversiones;

/// <summary>
/// Movimiento contable aprobado de una cuenta bancaria en el libro mayor durante un período.
/// </summary>
public sealed record MovimientoContableCuenta(
    Guid AsientoId,
    Guid? TransaccionId,
    DateOnly FechaContable,
    Dinero Debe,
    Dinero Haber,
    string? Referencia,
    string NaturalezaCuenta)
{
    /// <summary>Importe neto con signo según la naturaleza de la cuenta contable.</summary>
    public Dinero MontoConSigno => string.Equals(NaturalezaCuenta, "D", StringComparison.Ordinal)
        ? Debe - Haber
        : Haber - Debe;
}

/// <summary>
/// Partida conciliatoria detectada al contrastar el extracto bancario con los libros contables
/// (<c>SCRUM-98 CA-1</c>).
/// </summary>
public sealed record PartidaConciliatoria(
    Guid? MovBancoId,
    Guid? TransaccionId,
    Guid? AsientoId,
    string Tipo,
    DateOnly Fecha,
    Dinero Valor,
    string? Referencia,
    string Categoria,
    string Descripcion)
{
    public const string CategoriaEnBancoNoContabilizado = "EN_BANCO_NO_CONTABILIZADO";
    public const string CategoriaEnLibrosNoEnBanco = "EN_LIBROS_NO_EN_BANCO";
    public const string CategoriaDiferenciaValor = "DIFERENCIA_VALOR";
}
