using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Capitaliza el interés al corte (tasa pactada, base 365, prorrateo diario).
/// Si el cálculo da cero, no registra nada (éxito sin cambios).
/// </summary>
internal sealed class CapitalizarInteresHandler(
    ICuentaAhorroRepositorio cuentas,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IMapeoRolProductoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<CapitalizarInteres, Guid>
{
    public async Task<Resultado<Guid>> Handle(CapitalizarInteres comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule(cuenta.MotivoNoOpera);

        var dias = fecha.Hoy.DayNumber - cuenta.FechaUltimoInteres.DayNumber;
        if (dias <= 0)
            return cuenta.Id;

        var interes = CalculadoraInteres.InteresPeriodo(cuenta.Saldo, cuenta.TasaPactada, dias);
        if (interes <= 0)
            return cuenta.Id;

        try
        {
            var renglon = cuenta.AplicarInteres(interes, fecha.Hoy, comando.UsuarioId.Trim());
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, mapeos, roles, cierres);
            var contabilizado = await ContabilizadorDeAhorro.AsentarAsync(
                contexto, cuenta, ContabilizadorDeAhorro.DeMovimiento(renglon), MapeoRolProducto.CanalPorDefecto,
                comando.UsuarioId.Trim(), $"Interés {cuenta.NumeroCuenta}", ct: ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
