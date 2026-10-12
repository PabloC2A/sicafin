using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;
using SICAFIN.Application.Ahorros.Handlers;

namespace SICAFIN.Application.Ahorros;

/// <summary>El depósito con que se activa la cuenta: ya con su medio y su turno resueltos.</summary>
internal sealed record DepositoDeApertura(
    decimal Monto, MedioPago Medio, TurnoCaja? Turno, string? Referencia, string? Banco);

/// <summary>
/// Activa una cuenta aprobada (<c>activate</c> + <c>processPostActiveActions</c> de Fineract): la pone en marcha, recibe
/// el depósito de apertura y cobra los cargos de activación del producto. Fineract acredita solo el depósito mínimo al
/// activar; aquí el dinero entra por ventanilla, con su turno y su asiento, así que lo entrega el socio. Todo en la
/// unidad de trabajo de quien llama: si el depósito no alcanza, la cuenta no se activa.
/// </summary>
internal sealed class ActivacionDeCuentaAhorro(
    ICuentaAhorroRepositorio cuentas,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IMapeoRolProductoRepositorio roles,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres)
{
    /// <summary>
    /// El depósito de apertura que exigen los términos (<c>minRequiredOpeningBalance</c>). Se comprueba antes de
    /// consumir el número de cuenta o de tocar la ventanilla.
    /// </summary>
    public static DomainError? ValidarDepositoMinimo(TerminosAhorro terminos, decimal? deposito) =>
        terminos.SaldoMinimoApertura > 0 && (deposito is null || deposito < terminos.SaldoMinimoApertura)
            ? DomainError.BusinessRule($"El depósito inicial mínimo es $ {terminos.SaldoMinimoApertura:N2}.")
            : null;

    public async Task<Resultado<int?>> ActivarAsync(
        CuentaAhorro cuenta,
        ProductoAhorro producto,
        DepositoDeApertura? deposito,
        string usuarioId,
        DateOnly hoy,
        CancellationToken ct)
    {
        // Lo que no depende de la ventanilla, antes de mover nada: el estado de la cuenta y el depósito mínimo.
        cuenta.ExigirActivable(hoy);
        if (ValidarDepositoMinimo(cuenta.Terminos, deposito?.Monto) is { } rechazo)
            return rechazo;

        cuenta.Activar(hoy, usuarioId);
        cuenta.EstablecerModificadoPor(usuarioId);

        if (deposito is not null)
        {
            var contabilizado = await DepositoAhorro.AplicarAsync(
                cuenta, deposito.Monto, deposito.Medio, deposito.Turno, deposito.Referencia, deposito.Banco,
                usuarioId, turnos, asientos, plan, periodos, mapeos, roles, cierres, hoy, ct);
            if (!contabilizado.EsExitoso)
                return contabilizado;
        }

        // Los cargos del producto: la cuenta toma su foto y cobra los de activación contra el depósito.
        var contexto = new ContextoCobroCargo(
            cuentas, cargosCuenta, catalogoCargos, asientos, plan, periodos, mapeos, roles, cierres);
        return await CargosDeApertura.AplicarAsync(contexto, producto, cuenta, usuarioId, hoy, ct);
    }
}
