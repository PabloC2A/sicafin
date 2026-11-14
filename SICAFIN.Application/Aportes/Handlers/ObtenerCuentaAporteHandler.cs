using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ObtenerCuentaAporteHandler(ICuentaAporteRepositorio cuentas) : IManejadorConsulta<ObtenerCuentaAporte, CuentaAporteDto>
{
    public async Task<Resultado<CuentaAporteDto>> Handle(ObtenerCuentaAporte consulta, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(consulta.NumeroCuenta)) return DomainError.Invalid("El número de cuenta es obligatorio.");
        var numero = consulta.NumeroCuenta.Trim().ToUpperInvariant();
        var cuenta = await cuentas.ObtenerPorNumeroAsync(numero, ct);
        return cuenta is null ? DomainError.NotFound("Cuenta de aportes", numero) : AportesMapper.ADto(cuenta);
    }
}
