using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ObtenerGestionCarteraHandler(
    ICreditoRepositorio creditos,
    IPausaMoraRepositorio pausas,
    IVerificacionBuroRepositorio buro,
    IHistorialOficialRepositorio historial,
    IPersonalRepositorio personal,
    IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerGestionCartera, GestionCarteraDto>
{
    public async Task<Resultado<GestionCarteraDto>> Handle(
        ObtenerGestionCartera consulta, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(consulta.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", consulta.CreditoId);

        var nombres = (await personal.ListarAsync(false, false, ct))
            .ToDictionary(p => p.Id, p => p.NombreCompleto);

        var cargos = credito.Cargos
            .Select((c, i) => new CargoCreditoDto(
                i, c.Nombre, c.Tipo.ToString(), c.Momento.ToString(),
                c.Monto, c.MontoPagado, c.Saldo, c.CuotaNumero, c.Estado.ToString()))
            .ToList()
            .AsReadOnly();

        var pausasVigentes = (await pausas.ListarVigentesAsync(credito.Id, fecha.Hoy, ct))
            .Select(p => new PausaMoraDto(p.Id, p.Desde, p.Hasta, p.Motivo))
            .ToList()
            .AsReadOnly();

        var verificaciones = (await buro.ListarPorCreditoAsync(credito.Id, ct))
            .OrderByDescending(v => v.Fecha)
            .Select(v => new VerificacionBuroDto(
                v.Id, v.Fuente, v.Score, v.Fecha, v.ExigeGaranteAdicional))
            .ToList()
            .AsReadOnly();

        var historialOficial = (await historial.ListarPorCreditoAsync(credito.Id, ct))
            .OrderByDescending(h => h.Fecha)
            .Select(h => new HistorialOficialDto(
                h.OficialAnteriorId,
                h.OficialAnteriorId.HasValue ? nombres.GetValueOrDefault(h.OficialAnteriorId.Value, "—") : null,
                h.OficialNuevoId,
                h.OficialNuevoId.HasValue ? nombres.GetValueOrDefault(h.OficialNuevoId.Value, "—") : null,
                h.Fecha, h.Motivo))
            .ToList()
            .AsReadOnly();

        return new GestionCarteraDto(
            credito.Id,
            credito.OficialId,
            credito.OficialId.HasValue ? nombres.GetValueOrDefault(credito.OficialId.Value, "—") : null,
            cargos, pausasVigentes, verificaciones, historialOficial);
    }
}
