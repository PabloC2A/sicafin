using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ObtenerCreditoHandler(ICreditoRepositorio creditos, IFechaOperativa fecha)
    : IManejadorConsulta<ObtenerCredito, CreditoDto>
{
    public async Task<Resultado<CreditoDto>> Handle(ObtenerCredito q, CancellationToken ct)
    {
        var c = await creditos.ObtenerPorIdAsync(q.CreditoId, ct);
        if (c is null) return DomainError.NotFound("Crédito", q.CreditoId);
        return CreditosMapper.ADto(c, fecha.Hoy);
    }
}

internal sealed class ListarCarteraVencidaHandler(
    ICreditoRepositorio creditos,
    IEtiquetaMoraRepositorio etiquetas,
    IFechaOperativa fecha)
    : IManejadorConsulta<ListarCarteraVencida, IReadOnlyList<FilaCarteraDto>>
{
    public async Task<Resultado<IReadOnlyList<FilaCarteraDto>>> Handle(ListarCarteraVencida q, CancellationToken ct)
    {
        var corte = q.AlCorte ?? fecha.Hoy;
        var activos = await creditos.ListarActivosAsync(ct);
        var filas = new List<FilaCarteraDto>(activos.Count);
        foreach (var c in activos)
        {
            ct.ThrowIfCancellationRequested();
            var dias = c.DiasMora(corte);
            if (dias <= 0) continue;
            var etiqueta = await etiquetas.ObtenerPorCreditoAsync(c.Id, ct);
            filas.Add(new FilaCarteraDto(c.Id, c.NumeroCredito, c.ClienteId,
                c.SaldoCapital, dias, etiqueta?.RangoCodigo ?? "—", c.TotalAdeudado(corte)));
        }
        filas.Sort((a, b) => b.DiasMora.CompareTo(a.DiasMora));
        return Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(filas.AsReadOnly());
    }
}
