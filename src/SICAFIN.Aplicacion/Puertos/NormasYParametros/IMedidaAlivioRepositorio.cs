using SICAFIN.Dominio.CreditoYCobranza;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para <see cref="MedidaAlivio"/> (<c>cre_medida_alivio</c>) y
/// <see cref="TerritorioAlivio"/> (<c>cre_medida_alivio_territorio</c>; <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public interface IMedidaAlivioRepositorio
{
    /// <summary>Obtiene una medida de alivio y sus territorios por identificador.</summary>
    Task<MedidaAlivio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid medidaId,
        CancellationToken ct = default);

    /// <summary>Verifica si la norma existe en <c>reg_norma</c> y devuelve sus vigencias.</summary>
    Task<NormaResumenRegistro?> ObtenerNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid normaId,
        CancellationToken ct = default);

    /// <summary>Verifica la existencia de la provincia y, cuando se informan, del cantón y parroquia.</summary>
    Task<bool> ExisteTerritorio(
        ITransaccionUnidadDeTrabajo transaccion,
        string provinciaId,
        string? cantonId,
        string? parroquiaId,
        CancellationToken ct = default);

    /// <summary>Inserta la medida de alivio y sus territorios cubiertos.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        MedidaAlivio medida,
        CancellationToken ct = default);

    /// <summary>Lista medidas de alivio en solo lectura.</summary>
    Task<IReadOnlyList<MedidaAlivio>> ListarMedidas(
        bool soloVigentes = true,
        DateOnly? fechaConsulta = null,
        CancellationToken ct = default);
}
