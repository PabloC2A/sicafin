using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ConstituirDpfHandler(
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
    IMapeoRolProductoRepositorio roles,
    ICargoRepositorio catalogoCargos,
    ICargoCuentaAhorroRepositorio cargosCuenta,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<ConstituirDpf, Guid>
{
    public async Task<Resultado<Guid>> Handle(ConstituirDpf comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (comando.Monto <= 0)
            return DomainError.Invalid("El monto del depósito debe ser mayor a cero.");
        if (comando.PlazoDias <= 0)
            return DomainError.Invalid("El plazo del depósito debe ser mayor a cero días.");

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se constituyen DPF a clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(comando.ProductoAhorroId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoAhorroId);
        if (!producto.Activo)
            return DomainError.BusinessRule(
                "El producto de ahorro no está activo. Configure sus roles contables y habilítelo antes de abrir cuentas.");
        if (producto.Tipo != TipoProductoAhorro.PlazoFijo)
            return DomainError.BusinessRule("El producto no es un depósito a plazo fijo.");
        if (producto.PlazoMeses * 30 != comando.PlazoDias)
            return DomainError.BusinessRule(
                $"El plazo debe ser {producto.PlazoMeses * 30} días (producto a {producto.PlazoMeses} meses).");
        if (comando.Monto < producto.SaldoMinimoApertura)
            return DomainError.BusinessRule(
                FormattableString.Invariant($"El monto mínimo de apertura es {producto.SaldoMinimoApertura:N2}."));

        var sucursal = await sucursales.ObtenerPorIdAsync(cliente.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", cliente.SucursalId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            var secuencial = await secuencias.SiguienteAsync("AHO", sucursal.Id, ct);
            var numero = SICAFIN.Domain.Common.GeneradorNumeroCuenta.Generar("AHO", sucursal.Codigo, secuencial);

            if (await cuentas.ObtenerPorNumeroAsync(numero, ct) is not null)
                return DomainError.Conflict($"Ya existe la cuenta '{numero}'.");

            var cuenta = CuentaAhorro.Abrir(numero, cliente.Id, producto.Id,
                sucursal.Id, producto.TasaInteresAnual, fecha.Hoy, comando.PlazoDias,
                retieneImpuesto: producto.RetieneImpuesto, grupoImpuestoId: producto.GrupoImpuestoId,
                terminos: producto.Terminos);
            cuenta.EstablecerCreadoPor(comando.UsuarioId.Trim());
            var renglon = cuenta.Depositar(comando.Monto, fecha.Hoy, comando.UsuarioId.Trim(), turno?.Id, medio.Id,
                comando.Referencia, comando.Banco);
            await cuentas.AgregarAsync(cuenta, ct);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, comando.Monto,
                comando.UsuarioId.Trim(), $"DPF {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy,
                operacionId: renglon.OperacionId);
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await ContabilizadorDeAhorro.AsentarAsync(
                new(asientos, planCuentas, periodos, roles, cierres), cuenta,
                ContabilizadorDeAhorro.DeMovimiento(renglon), medio.Id, comando.UsuarioId.Trim(),
                $"DPF {cuenta.NumeroCuenta}", ct: ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            // Los cargos del producto: la cuenta toma su foto y cobra los de activación contra el depósito.
            var contexto = new ContextoCobroCargo(
                cuentas, cargosCuenta, catalogoCargos, asientos, planCuentas, periodos, roles, cierres);
            var cargosApertura = await CargosDeApertura.AplicarAsync(
                contexto, producto, cuenta, comando.UsuarioId.Trim(), fecha.Hoy, ct);
            if (!cargosApertura.EsExitoso)
                return Resultado<Guid>.Fallido(cargosApertura.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
