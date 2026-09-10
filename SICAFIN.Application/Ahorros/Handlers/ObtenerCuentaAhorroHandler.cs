using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ObtenerCuentaAhorroHandler
    : IManejadorConsulta<ObtenerCuentaAhorro, Dtos.CuentaAhorroDto>
{
    private readonly ICuentaAhorroRepositorio _cuentas;

    public ObtenerCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas) => _cuentas = cuentas;

    public async Task<Resultado<Dtos.CuentaAhorroDto>> Handle(ObtenerCuentaAhorro q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q.NumeroCuenta))
            return DomainError.Invalid("El número de cuenta es obligatorio.");
        var c = await _cuentas.ObtenerPorNumeroAsync(q.NumeroCuenta.Trim().ToUpperInvariant(), ct);
        if (c is null) return DomainError.NotFound("Cuenta de ahorros", q.NumeroCuenta.Trim());
        return AhorrosMapper.ADto(c);
    }
}
