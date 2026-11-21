using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ListarCuentasConExcedenteHandler(ICuentasConExcedenteConsulta cuentas)
    : IManejadorConsulta<ListarCuentasConExcedente, IReadOnlyList<FilaExcedenteDto>>
{
    public async Task<Resultado<IReadOnlyList<FilaExcedenteDto>>> Handle(
        ListarCuentasConExcedente q, CancellationToken ct)
    {
        var filas = await cuentas.ListarAsync(ct);
        return Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso(filas);
    }
}
