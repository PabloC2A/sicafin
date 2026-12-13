using SICAFIN.Dominio.Aportaciones;

namespace SICAFIN.Aplicacion.Puertos.Aportaciones;

/// <summary>Puerto de persistencia transaccional de aportaciones patrimoniales y certificados nominativos.</summary>
public interface ICuentaAportacionRepositorio
{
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
}
