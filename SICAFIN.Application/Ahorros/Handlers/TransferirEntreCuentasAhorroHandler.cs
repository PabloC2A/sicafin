using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Transferencia entre dos cuentas de ahorro, todo o nada en una unidad de trabajo: el movimiento de salida, el de entrada,
/// los dos asientos (cada uno contra el pasivo de transferencias) y las comisiones de retiro de la cuenta de origen si su
/// producto las cobra en transferencias. Antes de mover nada comprueba lo que no depende de los saldos (cuentas, pasivo de
/// transferencias configurado) y el saldo disponible para el monto y sus comisiones.
/// </summary>
internal sealed class TransferirEntreCuentasAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICargoRepositorio catalogoCargos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
    IMapeoActividadFinancieraRepositorio actividades,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<TransferirEntreCuentasAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(TransferirEntreCuentasAhorro comando, CancellationToken ct)
    {
        if (comando.CuentaOrigenId == comando.CuentaDestinoId)
            return DomainError.Invalid("La cuenta de origen y la de destino deben ser distintas.");

        var origen = await cuentas.ObtenerPorIdAsync(comando.CuentaOrigenId, ct);
        if (origen is null)
            return DomainError.NotFound("Cuenta de ahorro de origen", comando.CuentaOrigenId);
        var destino = await cuentas.ObtenerPorIdAsync(comando.CuentaDestinoId, ct);
        if (destino is null)
            return DomainError.NotFound("Cuenta de ahorro de destino", comando.CuentaDestinoId);

        var pasivo = await ResolvedorCuentaContable.ResolverActividadAsync(
            actividades, ActividadFinanciera.PasivoTransferencia, ct);
        if (!pasivo.EsExitoso)
            return Resultado<Guid>.Fallido(pasivo.Errores);

        var usuario = comando.UsuarioId.Trim();
        var hoy = fecha.Hoy;
        try
        {
            IReadOnlyList<(CargoCuentaAhorro Cargo, decimal Monto)> comisiones = [];
            if (origen.Terminos.ComisionRetiroEnTransferencias)
            {
                var calculadas = await ComisionesDeRetiro.CalcularAsync(
                    cargosCuenta, origen, comando.Monto, "la transferencia", ct);
                if (!calculadas.EsExitoso)
                    return Resultado<Guid>.Fallido(calculadas.Errores);
                comisiones = calculadas.Valor;
            }

            var operacionId = Guid.CreateVersion7();
            var salida = origen.TransferirSalida(
                comando.Monto, hoy, usuario, operacionId, Descripcion($"a {destino.NumeroCuenta}", comando.Concepto));
            var entrada = destino.RecibirTransferencia(
                comando.Monto, hoy, usuario, operacionId, Descripcion($"de {origen.NumeroCuenta}", comando.Concepto));
            foreach (var cuenta in new[] { origen, destino })
            {
                cuenta.EstablecerModificadoPor(usuario);
                cuentas.Actualizar(cuenta);
            }

            var contexto = new ContabilizadorDeAhorro.Contexto(asientos, planCuentas, periodos, roles, cierres);
            var asientoSalida = await ContabilizadorDeAhorro.AsentarAsync(
                contexto, origen, ContabilizadorDeAhorro.DeMovimiento(salida), MapeoRolProducto.CanalPorDefecto,
                usuario, $"Transferencia {origen.NumeroCuenta} a {destino.NumeroCuenta}",
                cuentaCredito: pasivo.Valor, ct: ct);
            if (!asientoSalida.EsExitoso)
                return Resultado<Guid>.Fallido(asientoSalida.Errores);

            var asientoEntrada = await ContabilizadorDeAhorro.AsentarAsync(
                contexto, destino, ContabilizadorDeAhorro.DeMovimiento(entrada), MapeoRolProducto.CanalPorDefecto,
                usuario, $"Transferencia {origen.NumeroCuenta} a {destino.NumeroCuenta}",
                cuentaCredito: pasivo.Valor, ct: ct);
            if (!asientoEntrada.EsExitoso)
                return Resultado<Guid>.Fallido(asientoEntrada.Errores);

            var cobro = new ContextoCobroCargo(
                cuentas, cargosCuenta, catalogoCargos, asientos, planCuentas, periodos, roles, cierres);
            var cobradas = await ComisionesDeRetiro.CobrarAsync(cobro, origen, comisiones, usuario, hoy, operacionId, ct);
            if (!cobradas.EsExitoso)
                return Resultado<Guid>.Fallido(cobradas.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return operacionId;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }

    private static string Descripcion(string sentido, string? concepto) =>
        string.IsNullOrWhiteSpace(concepto)
            ? $"Transferencia {sentido}"
            : $"Transferencia {sentido}: {concepto.Trim()}";
}
