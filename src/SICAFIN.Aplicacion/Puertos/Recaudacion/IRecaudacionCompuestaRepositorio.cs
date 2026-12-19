using SICAFIN.Dominio.Recaudacion;

namespace SICAFIN.Aplicacion.Puertos.Recaudacion;

/// <summary>Resumen de una política de cuota compuesta activa.</summary>
public sealed record PoliticaCuotaResumen(
    Guid PoliticaCuotaId,
    string Codigo,
    int NumeroVersion,
    long MontoReferencialCentavos,
    string Periodicidad,
    DateOnly VigenteDesde,
    int CantidadReglas);

/// <summary>Política de cuota compuesta con su ventana de vigencia contractual.</summary>
public sealed record PoliticaCuotaConVigencia(
    PoliticaCuotaCompuesta Politica,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Puerto de persistencia transaccional de políticas de cuota compuesta y sus aplicaciones.</summary>
public interface IRecaudacionCompuestaRepositorio
{
    Task InsertarPolitica(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaCuotaCompuesta politica,
        string periodicidad,
        DateOnly vigenteDesde,
        Guid? resolucionId,
        CancellationToken ct = default);

    Task<PoliticaCuotaConVigencia?> ObtenerPoliticaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaCuotaId,
        CancellationToken ct = default);

    Task<IReadOnlyList<PoliticaCuotaResumen>> ListarPoliticasActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task RegistrarAplicaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid transaccionId,
        Guid politicaCuotaId,
        Guid socioId,
        IReadOnlyList<AplicacionRecaudacion> aplicaciones,
        CancellationToken ct = default);
}
