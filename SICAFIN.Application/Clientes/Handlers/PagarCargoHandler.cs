using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class PagarCargoHandler(
    ICargoClienteRepositorio cargos,
    ICargoRepositorio catalogo,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoActividadFinancieraRepositorio actividades,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    IClienteRepositorio? clientes = null,
    ICierreContableRepositorio? cierres = null)
    : IManejadorComando<PagarCargo, Guid>
{
    /// <summary>Origen del asiento del cobro de un cargo del cliente.</summary>
    public const string OrigenPagoCargo = "CARGO_CLIENTE_PAGO";

    public async Task<Resultado<Guid>> Handle(PagarCargo comando, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cargo.Pagar(comando.Monto, medio.Id, comando.UsuarioId.Trim(), turno?.Id,
                comando.Referencia, comando.Banco, fechaValor: fecha.Hoy);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cargos.Actualizar(cargo);

            turno?.RegistrarMovimiento(
                TipoMovimientoCaja.Entrada, comando.Monto, comando.UsuarioId.Trim(), $"Pago {cargo.Nombre}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            // El cobro entra por la fuente de fondos de la organización y se acredita al ingreso del cargo del catálogo.
            var cuentaIngreso = (await catalogo.ObtenerPorIdAsync(cargo.CargoId, ct))?.CuentaIngresoCodigo;
            if (string.IsNullOrWhiteSpace(cuentaIngreso))
                return DomainError.BusinessRule(
                    $"El cargo '{cargo.Nombre}' no tiene cuenta de ingreso. Configúrela en el catálogo de cargos antes de cobrarlo.");

            var fondos = await ResolvedorCuentaContable.ResolverActividadAsync(
                actividades, ActividadFinanciera.FondoOrigen, ct);
            if (!fondos.EsExitoso)
                return Resultado<Guid>.Fallido(fondos.Errores);

            // La agencia del asiento es la del socio: si su día está cerrado contablemente, el cobro no se asienta.
            var sucursalId = clientes is null ? null : (await clientes.ObtenerPorIdAsync(cargo.ClienteId, ct))?.SucursalId;
            var contabilizado = await Contabilizador.ContabilizarPartidasAsync(
                asientos, planCuentas, periodos, cierres, sucursalId,
                [(fondos.Valor, cuentaIngreso, comando.Monto)],
                $"Pago {cargo.Nombre}",
                comando.UsuarioId.Trim(), cargo.Id, OrigenPagoCargo, fecha.Hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
