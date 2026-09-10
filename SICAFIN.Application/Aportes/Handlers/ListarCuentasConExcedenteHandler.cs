using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ListarCuentasConExcedenteHandler
    : IManejadorConsulta<ListarCuentasConExcedente, IReadOnlyList<FilaExcedenteDto>>
{
    private readonly ICuentaAporteRepositorio _cuentas;

    public ListarCuentasConExcedenteHandler(ICuentaAporteRepositorio cuentas) => _cuentas = cuentas;

    public async Task<Resultado<IReadOnlyList<FilaExcedenteDto>>> Handle(
        ListarCuentasConExcedente q, CancellationToken ct)
    {
        var activas = await _cuentas.ListarActivasAsync(ct);
        IReadOnlyList<FilaExcedenteDto> filas = activas
            .Where(c => c.ExcedentePorPagar > 0)
            .Select(c => new FilaExcedenteDto(c.Id, c.NumeroCuenta, c.ClienteId, c.Certificados, c.ExcedentePorPagar))
            .ToList().AsReadOnly();
        return Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso(filas);
    }
}
