using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ObtenerCreditoHandler : IManejadorConsulta<ObtenerCredito, CreditoDto>
{
    private readonly ICreditoRepositorio _creditos;
    public ObtenerCreditoHandler(ICreditoRepositorio creditos) => _creditos = creditos;

    public async Task<Resultado<CreditoDto>> Handle(ObtenerCredito q, CancellationToken ct)
    {
        var c = await _creditos.ObtenerPorIdAsync(q.CreditoId, ct);
        if (c is null) return DomainError.NotFound("Crédito", q.CreditoId);
        return CreditosMapper.ADto(c);
    }
}

internal sealed class ListarCarteraVencidaHandler : IManejadorConsulta<ListarCarteraVencida, IReadOnlyList<FilaCarteraDto>>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IEtiquetaMoraRepositorio _etiquetas;
    private readonly IFechaOperativa _fecha;

    public ListarCarteraVencidaHandler(
        ICreditoRepositorio creditos, IEtiquetaMoraRepositorio etiquetas, IFechaOperativa fecha)
    {
        _creditos = creditos; _etiquetas = etiquetas; _fecha = fecha;
    }

    public async Task<Resultado<IReadOnlyList<FilaCarteraDto>>> Handle(ListarCarteraVencida q, CancellationToken ct)
    {
        var corte = q.AlCorte ?? _fecha.Hoy;
        var activos = await _creditos.ListarActivosAsync(ct);
        var filas = new List<FilaCarteraDto>(activos.Count);
        foreach (var c in activos)
        {
            ct.ThrowIfCancellationRequested();
            var dias = c.DiasMora(corte);
            if (dias <= 0) continue;
            var etiqueta = await _etiquetas.ObtenerPorCreditoAsync(c.Id, ct);
            filas.Add(new FilaCarteraDto(c.Id, c.NumeroCredito, c.ClienteId,
                c.SaldoCapital, dias, etiqueta?.RangoCodigo ?? "—", c.TotalAdeudado(corte)));
        }
        filas.Sort((a, b) => b.DiasMora.CompareTo(a.DiasMora));
        return Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(filas.AsReadOnly());
    }
}
