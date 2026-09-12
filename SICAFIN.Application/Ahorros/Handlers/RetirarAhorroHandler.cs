using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class RetirarAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<RetirarAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(RetirarAhorro comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que opera es obligatorio.");

        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cuenta.Retirar(comando.Monto, comando.UsuarioId.Trim(), turno?.Id, medio.Id,
                comando.Referencia, comando.Banco);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, comando.Monto,
                comando.UsuarioId.Trim(), $"Retiro {cuenta.NumeroCuenta}");
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                asientos, planCuentas, periodos, mapeos, cuenta.ProductoAhorroId,
                [new("REAH", comando.Monto)],
                $"Retiro {cuenta.NumeroCuenta}", null,
                comando.UsuarioId.Trim(), cuenta.Id, "REAH", fecha.Hoy, ct);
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
