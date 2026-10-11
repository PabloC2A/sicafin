using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class AbrirCuentaAhorroHandler(
    IClienteRepositorio clientes,
    IProductoAhorroRepositorio productos,
    ISucursalRepositorio sucursales,
    ISecuenciaCuenta secuencias,
    ICuentaAhorroRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<AbrirCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AbrirCuentaAhorro comando, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se abren cuentas a clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoAhorroId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoAhorroId);
        if (!producto.Activo)
            return DomainError.BusinessRule("El producto de ahorro no está activo.");

        // Un plazo fijo se constituye con su plazo (ConstituirDpf, que exige el tipo): abierto como libreta, una cuenta
        // a la vista ganaría la tasa de un depósito.
        if (producto.Tipo == TipoProductoAhorro.PlazoFijo)
            return DomainError.BusinessRule("El producto es un depósito a plazo fijo: se constituye como DPF.");

        if (producto.SaldoMinimoApertura > 0
            && (comando.DepositoInicial is null || comando.DepositoInicial < producto.SaldoMinimoApertura))
            return DomainError.BusinessRule($"El depósito inicial mínimo es $ {producto.SaldoMinimoApertura:N2}.");

        var sucursal = await sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        // El medio y el turno del depósito inicial se resuelven ANTES de consumir el
        // secuencial: un depósito inválido no debe dejar números de cuenta huérfanos.
        (MedioPago Medio, TurnoCaja? Turno)? ventanilla = null;
        if (comando.DepositoInicial is > 0)
        {
            var resuelto = await Ventanilla.ResolverAsync(medios, turnos,
                comando.MedioPagoId.GetValueOrDefault(), comando.TurnoId, comando.UsuarioId, ct);
            if (!resuelto.EsExitoso)
                return Resultado<Guid>.Fallido(resuelto.Errores);
            ventanilla = resuelto.Valor;
        }

        try
        {
            var secuencial = await secuencias.SiguienteAsync("AHO", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("AHO", sucursal.Codigo, secuencial);

            if (await cuentas.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe la cuenta '{numero}'.");

            var usuarioId = comando.UsuarioId.Trim();
            // La cuenta toma una foto de la tasa, la retención de impuesto y los términos del producto:
            // cambiar el producto después no toca esta cuenta.
            var cuenta = CuentaAhorro.Abrir(numero, cliente.Id, producto.Id,
                sucursal.Id, producto.TasaInteresAnual, fecha.Hoy,
                retieneImpuesto: producto.RetieneImpuesto, grupoImpuestoId: producto.GrupoImpuestoId,
                terminos: producto.Terminos);
            cuenta.EstablecerCreadoPor(usuarioId);
            await cuentas.AgregarAsync(cuenta, ct);

            if (ventanilla is var (medio, turno))
            {
                var contabilizado = await DepositoAhorro.AplicarAsync(
                    cuenta, comando.DepositoInicial!.Value, medio, turno, null, null,
                    usuarioId, turnos, asientos, planCuentas, periodos, mapeos, cierres, fecha.Hoy, ct);
                if (!contabilizado.EsExitoso)
                    return Resultado<Guid>.Fallido(contabilizado.Errores);
            }

            // Los cargos del producto: la cuenta toma su foto y cobra los de activación contra el depósito inicial.
            var contexto = new ContextoCobroCargo(
                cuentas, cargosCuenta, catalogoCargos, asientos, planCuentas, periodos, mapeos, cierres);
            var cargosApertura = await CargosDeApertura.AplicarAsync(contexto, producto, cuenta, usuarioId, fecha.Hoy, ct);
            if (!cargosApertura.EsExitoso)
                return Resultado<Guid>.Fallido(cargosApertura.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
