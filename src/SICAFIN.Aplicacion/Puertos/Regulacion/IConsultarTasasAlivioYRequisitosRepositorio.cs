using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Aplicacion.Puertos.Regulacion;

/// <summary>Fila de tasa efectiva máxima de segmento con etiquetas humanas de segmento y norma.</summary>
public sealed record TasaMaximaConsulta(
    Guid TasaMaximaId,
    Guid SegmentoId,
    string CodigoSegmento,
    string NombreSegmento,
    Guid NormaId,
    string NumeroNorma,
    string TituloNorma,
    long TasaEfectivaMaximaMillonesimas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Fila de medida de alivio financiero con norma y resumen de territorios cubiertos.</summary>
public sealed record MedidaAlivioConsulta(
    Guid MedidaId,
    Guid NormaId,
    string NumeroNorma,
    string TituloNorma,
    string CodigoReporte,
    DateOnly AplicableDesde,
    DateOnly? AplicableHasta,
    DateOnly? ReportarHasta,
    int CantidadTerritorios,
    string TerritoriosResumen);

/// <summary>Fila de requisito de cargo por grupo con etiquetas humanas de grupo, artículo y norma.</summary>
public sealed record RequisitoCargoConsulta(
    Guid RequisitoId,
    Guid GrupoId,
    string CodigoGrupo,
    string Cargo,
    string Requisito,
    Guid ArticuloId,
    string NumeroArticulo,
    Guid NormaId,
    string NumeroNorma,
    string TituloNorma,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Configuración regulatoria consultada de tasas máximas, medidas de alivio y requisitos de cargo.</summary>
public sealed record TasasAlivioYRequisitosConsulta(
    IReadOnlyList<TasaMaximaConsulta> TasasMaximas,
    IReadOnlyList<MedidaAlivioConsulta> MedidasAlivio,
    IReadOnlyList<RequisitoCargoConsulta> RequisitosCargo);

/// <summary>Puerto de solo lectura para la configuración regulatoria de tasas, alivio y requisitos.</summary>
public interface IConsultarTasasAlivioYRequisitosRepositorio
{
    Task<TasasAlivioYRequisitosConsulta> Consultar(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaReferencia,
        bool soloVigentes,
        int limite = 500,
        CancellationToken ct = default);
}
