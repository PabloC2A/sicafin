using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ListarCuentasConExcedenteHandler(ICuentaAporteRepositorio cuentas)
    : IManejadorConsulta<ListarCuentasConExcedente, IReadOnlyList<FilaExcedenteDto>>
{
    public async Task<Resultado<IReadOnlyList<FilaExcedenteDto>>> Handle(
        ListarCuentasConExcedente q, CancellationToken ct)
    {
        var activas = await cuentas.ListarActivasAsync(ct);
        IReadOnlyList<FilaExcedenteDto> filas = activas
            .Where(c => c.ExcedentePorPagar > 0)
            .Select(c => new FilaExcedenteDto(c.Id, c.NumeroCuenta, c.ClienteId, c.Certificados, c.ExcedentePorPagar))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso(filas);
    }
}
