namespace SICAFIN.Application.Productos.Dtos;

public sealed record ProductoAhorroDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    string Tipo,
    decimal TasaInteresAnual,
    decimal SaldoMinimoApertura,
    int? PlazoMeses,
    bool Activo,
    string TipoContabilidad = "Caja",
    bool RetieneImpuesto = false,
    Guid? GrupoImpuestoId = null,
    IReadOnlyList<Guid>? CargoIds = null);

public sealed record ProductoCreditoDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    decimal TasaInteresAnual,
    decimal TasaMoraAnual,
    decimal MontoMinimo,
    decimal MontoMaximo,
    int PlazoMaximoMeses,
    bool RequiereGarante,
    bool Activo,
    int BaseMoraAnualDias);

public sealed record ProductoAporteDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    decimal ValorNominal,
    int MinimoCertificados,
    bool Activo);
