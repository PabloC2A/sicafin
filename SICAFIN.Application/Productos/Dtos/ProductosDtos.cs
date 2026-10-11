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
    IReadOnlyList<Guid>? CargoIds = null,
    string NombreCorto = "",
    TerminosAhorroDto? Terminos = null,
    InactividadAhorroDto? Inactividad = null);

/// <summary>
/// Términos del producto que la cuenta copia al abrirse. Al crear, un dato nulo toma el valor por defecto; al
/// actualizar, un dato nulo se deja como está. Los valores de enumeración son los nombres de
/// <c>PeriodoCapitalizacion</c>, <c>PeriodoAbono</c>, <c>MetodoSaldoInteres</c> y <c>UnidadBloqueo</c>.
/// </summary>
/// <remarks>
/// El depósito mínimo de apertura no va aquí: es el campo <c>SaldoMinimoApertura</c> del producto. Una frecuencia de
/// bloqueo en cero quita el bloqueo.
/// </remarks>
public sealed record TerminosAhorroDto(
    string? Capitalizacion = null,
    string? Abono = null,
    string? MetodoSaldo = null,
    int? DiasDelAnio = null,
    int? BloqueoFrecuencia = null,
    string? BloqueoUnidad = null,
    bool? ComisionRetiroEnTransferencias = null,
    bool? PermiteSobregiro = null,
    decimal? LimiteSobregiro = null,
    decimal? TasaSobregiroAnual = null,
    decimal? SaldoMinimoInteresSobregiro = null,
    bool? ExigeSaldoMinimo = null,
    decimal? SaldoMinimoRequerido = null,
    bool? PermiteGravamen = null,
    decimal? LimiteGravamen = null,
    decimal? SaldoMinimoParaInteres = null);

/// <summary>
/// Seguimiento de inactividad del producto. Sin seguimiento los días se descartan; con seguimiento los tres son
/// obligatorios y crecientes (inactiva &lt; dormida &lt; abandonada).
/// </summary>
public sealed record InactividadAhorroDto(
    bool? SeguimientoActivo = null,
    int? DiasAInactiva = null,
    int? DiasADormida = null,
    int? DiasAAbandono = null);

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
