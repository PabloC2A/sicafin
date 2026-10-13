using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;

namespace SICAFIN.Application.Ahorros.Dtos;

public sealed record MovimientoAhorroDto(
    string Tipo,
    decimal Monto,
    DateTime Fecha,
    string UsuarioId,
    Guid? TurnoId,
    Guid? MedioPagoId,
    string? Referencia,
    string? Banco,
    string? Descripcion,
    DateOnly FechaValor = default,
    decimal SaldoPosterior = 0m,
    decimal MontoSobregiro = 0m,
    Guid? OperacionId = null,
    Guid Id = default,
    Guid? ReversaMovimientoId = null,
    bool Reversado = false);

public sealed record CuentaAhorroDto(
    Guid Id,
    string NumeroCuenta,
    Guid ClienteId,
    Guid ProductoAhorroId,
    Guid SucursalId,
    decimal TasaPactada,
    decimal Saldo,
    string Estado,
    DateOnly FechaApertura,
    DateOnly FechaUltimoInteres,
    int? PlazoDias,
    DateOnly? FechaVencimiento,
    IReadOnlyList<MovimientoAhorroDto> Movimientos,
    bool RetieneImpuesto = false,
    Guid? GrupoImpuestoId = null,
    DateOnly FechaSolicitud = default,
    DateOnly? FechaAprobacion = null,
    string? AprobadaPor = null,
    DateOnly? FechaCierre = null,
    string? MotivoCierre = null,
    DateOnly? BloqueadaHasta = null,
    TerminosAhorroDto? Terminos = null,
    decimal SaldoMinimoApertura = 0m,
    decimal SaldoDisponible = 0m)
{
    /// <summary>La libreta admite depósitos, retiros y mantenimiento.</summary>
    public bool EstaActiva => Estado == nameof(EstadoCuentaAhorro.Activa);

    /// <summary>Espera la decisión de quien aprueba.</summary>
    public bool EstaPendienteAprobacion => Estado == nameof(EstadoCuentaAhorro.PendienteAprobacion);

    /// <summary>Aprobada y a la espera de activarse.</summary>
    public bool EstaAprobada => Estado == nameof(EstadoCuentaAhorro.Aprobada);

    /// <summary>El DPF está activo y vencido a la fecha operativa indicada.</summary>
    public bool PuedeLiquidarseEl(DateOnly fecha) => EstaActiva && FechaVencimiento <= fecha;
}

public sealed record AbonoCargoCuentaDto(
    string Tipo,
    decimal Monto,
    DateTime Fecha,
    DateOnly FechaValor,
    string UsuarioId,
    string? Motivo);

public sealed record CargoCuentaAhorroDto(
    Guid Id,
    Guid CuentaId,
    Guid CargoId,
    string Nombre,
    string Momento,
    string TipoCalculo,
    bool EsMulta,
    decimal Valor,
    DateOnly? FechaVencimiento,
    int? MesCobro,
    int? DiaCobro,
    int? Intervalo,
    decimal MontoPendiente,
    decimal MontoPagado,
    decimal MontoExonerado,
    string Estado,
    DateOnly? FechaInactivacion,
    IReadOnlyList<AbonoCargoCuentaDto> Abonos);
