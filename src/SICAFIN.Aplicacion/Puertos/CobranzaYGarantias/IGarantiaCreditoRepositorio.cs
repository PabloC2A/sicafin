using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.CreditoYCobranza;

namespace SICAFIN.Aplicacion.Puertos.CobranzaYGarantias;

/// <summary>
/// Puerto de persistencia transaccional para garantías reales, cobertura sobre créditos y garantes personales
/// (<c>cre_garantia_real</c>, <c>cre_credito_garantia</c>, <c>cre_garante_credito</c>, <c>aho_bloqueo_ahorro</c>;
/// <c>SCRUM-71 / CU-D6.5</c>, <c>ADR-035</c>).
/// </summary>
public interface IGarantiaCreditoRepositorio
{
    /// <summary>Indica si la persona propietaria existe en <c>per_persona</c>.</summary>
    Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Indica si el socio ya figura como garante registrado en el crédito.</summary>
    Task<bool> ExisteGaranteEnCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        Guid socioGaranteId,
        CancellationToken ct = default);

    /// <summary>Obtiene una garantía real por identificador, o <c>null</c> si no existe.</summary>
    Task<GarantiaReal?> ObtenerGarantiaRealPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid garantiaId,
        CancellationToken ct = default);

    /// <summary>Lista las coberturas de garantía real asociadas a un crédito.</summary>
    Task<IReadOnlyList<VinculoGarantiaCredito>> ListarVinculosPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Lista las coberturas vigentes (<c>hasta IS NULL</c>) asociadas a una garantía real.</summary>
    Task<IReadOnlyList<VinculoGarantiaCredito>> ListarVinculosVigentesPorGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid garantiaId,
        CancellationToken ct = default);

    /// <summary>Lista los bloqueos vigentes de tipo <c>GARANTE</c> asociados a un crédito.</summary>
    Task<IReadOnlyList<BloqueoAhorro>> ListarBloqueosGaranteVigentesPorCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva garantía real o autoliquidable en <c>cre_garantia_real</c>.</summary>
    Task InsertarGarantiaReal(
        ITransaccionUnidadDeTrabajo transaccion,
        GarantiaReal garantia,
        CancellationToken ct = default);

    /// <summary>Actualiza el avalúo, valor de realización, fecha y perito de una garantía real.</summary>
    Task ActualizarAvaluoGarantiaReal(
        ITransaccionUnidadDeTrabajo transaccion,
        GarantiaReal garantia,
        CancellationToken ct = default);

    /// <summary>Inserta el vínculo de cobertura de garantía real sobre el crédito en <c>cre_credito_garantia</c>.</summary>
    Task InsertarVinculoCreditoGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoGarantiaCredito vinculo,
        CancellationToken ct = default);

    /// <summary>Actualiza la fecha de cierre (<c>hasta</c>) de un vínculo en <c>cre_credito_garantia</c>.</summary>
    Task ActualizarVinculoCreditoGarantia(
        ITransaccionUnidadDeTrabajo transaccion,
        VinculoGarantiaCredito vinculo,
        CancellationToken ct = default);

    /// <summary>Inserta un garante solidario en <c>cre_garante_credito</c>.</summary>
    Task InsertarGaranteCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        GaranteCredito garante,
        CancellationToken ct = default);
}
