using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ObtenerCreditoPorNumeroHandler(ICreditoRepositorio creditos, IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerCreditoPorNumero, CreditoDto>
{
    public async Task<Resultado<CreditoDto>> Handle(ObtenerCreditoPorNumero consulta, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(consulta.NumeroCredito)) return DomainError.Invalid("El número de crédito es obligatorio.");
        var numero = consulta.NumeroCredito.Trim().ToUpperInvariant();
        var credito = await creditos.ObtenerPorNumeroAsync(numero, ct);
        return credito is null ? DomainError.NotFound("Crédito", numero) : CreditosMapper.ADto(credito, fecha.Hoy);
    }
}
