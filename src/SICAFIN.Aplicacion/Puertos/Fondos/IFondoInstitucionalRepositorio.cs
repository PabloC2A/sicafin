using SICAFIN.Dominio.Fondos;

namespace SICAFIN.Aplicacion.Puertos.Fondos;

/// <summary>Resumen de un fondo institucional activo y su política vigente.</summary>
public sealed record FondoInstitucionalResumen(
    Guid FondoId,
    string Codigo,
    string Nombre,
    long SaldoDisponibleCentavos,
    bool Activo,
    Guid PoliticaFondoId,
    int NumeroVersion,
    string Modalidad,
    long? ContribucionPeriodicaCentavos,
    string? Periodicidad,
    bool Devolutivo);

/// <summary>Puerto de persistencia transaccional de fondos institucionales, políticas y movimientos.</summary>
public interface IFondoInstitucionalRepositorio
{
    Task InsertarFondoYPolitica(
        ITransaccionUnidadDeTrabajo transaccion,
        FondoInstitucional fondo,
        PoliticaFondo politicaInicial,
        Guid? resolucionId,
        CancellationToken ct = default);

    Task<FondoInstitucional?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid fondoId,
        CancellationToken ct = default);

    Task<FondoInstitucional?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    Task<PoliticaFondo?> ObtenerPoliticaActiva(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid fondoId,
        CancellationToken ct = default);

    Task<IReadOnlyList<FondoInstitucionalResumen>> ListarFondosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task RegistrarMovimiento(
        ITransaccionUnidadDeTrabajo transaccion,
        FondoInstitucional fondo,
        MovimientoFondo movimiento,
        CancellationToken ct = default);
}
