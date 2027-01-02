using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Aplicacion.Puertos.Regulacion;

public sealed record ReferenciaRegulacion(string Id, string Etiqueta);

public enum TipoReferenciaRegulacion { Segmentos, Matrices, Grupos }

public interface IReferenciasRegulacionRepositorio
{
    Task<IReadOnlyList<ReferenciaRegulacion>> Listar(
        ITransaccionUnidadDeTrabajo tx, TipoReferenciaRegulacion tipo, int limite = 500, CancellationToken ct = default);
}
