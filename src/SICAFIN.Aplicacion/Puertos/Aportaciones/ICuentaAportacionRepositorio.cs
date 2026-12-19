using SICAFIN.Dominio.Aportaciones;

namespace SICAFIN.Aplicacion.Puertos.Aportaciones;

/// <summary>Resumen de un producto de aportación patrimonial activo y su versión vigente.</summary>
public sealed record ProductoAportacionResumen(
    Guid ProductoAportacionId,
    Guid VersionProductoId,
    string Codigo,
    string Nombre,
    string Estado,
    DateOnly VigenteDesde,
    long ValorNominalCentavos,
    long? AportePeriodicoCentavos,
    string? Periodicidad,
    bool PermiteTransferencia,
    bool PermiteAplicacionCredito);

/// <summary>Puerto de persistencia transaccional de aportaciones patrimoniales y certificados nominativos.</summary>
public interface ICuentaAportacionRepositorio
{
    Task InsertarProductoYVersion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoAportacionId,
        string codigo,
        string nombre,
        DateOnly vigenteDesde,
        Guid? resolucionId,
        CondicionesAportacion versionInicial,
        CancellationToken ct = default);

    Task<IReadOnlyList<ProductoAportacionResumen>> ListarProductosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task<CondicionesAportacion?> ObtenerCondicionesActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoAportacionId,
        CancellationToken ct = default);

    Task<CondicionesAportacion?> ObtenerCondicionesPorVersion(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid versionProductoId,
        CancellationToken ct = default);

    Task<CuentaAportaciones?> ObtenerPorSocioId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    Task<CuentaAportaciones?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAportacionId,
        CancellationToken ct = default);

    Task<long> CalcularSiguienteCorrelativoCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task<long> CalcularSiguienteCorrelativoCertificado(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task InsertarCuenta(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAportaciones cuenta,
        CancellationToken ct = default);

    Task RegistrarMovimientoYCertificados(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAportaciones cuenta,
        MovimientoAportacion movimiento,
        IReadOnlyList<CertificadoAportacion> certificados,
        CancellationToken ct = default);

    Task LiquidarCertificadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cuentaAportacionId,
        DateOnly fechaCierre,
        CancellationToken ct = default);

    Task CerrarCuentaSinSaldo(
        ITransaccionUnidadDeTrabajo transaccion,
        CuentaAportaciones cuenta,
        CancellationToken ct = default);
}
