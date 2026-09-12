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
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<PagarCargo, Guid>
{

    public async Task<Resultado<Guid>> Handle(PagarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cobra es obligatorio.");

        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cargo.Pagar(comando.Monto, medio.Id, comando.UsuarioId.Trim(), turno?.Id,
                comando.Referencia, comando.Banco);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cargos.Actualizar(cargo);

            turno?.RegistrarMovimiento(
                TipoMovimientoCaja.Entrada, comando.Monto, comando.UsuarioId.Trim(), $"Pago {cargo.Nombre}");
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                asientos, planCuentas, periodos, mapeos, null,
                [new("PGCA", comando.Monto)],
                $"Pago {cargo.Nombre}", null,
                comando.UsuarioId.Trim(), cargo.Id, "PGCA", fecha.Hoy, ct);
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
