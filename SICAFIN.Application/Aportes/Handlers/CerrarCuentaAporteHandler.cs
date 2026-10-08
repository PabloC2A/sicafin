using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class CerrarCuentaAporteHandler(
    ICuentaAporteRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<CerrarCuentaAporte, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarCuentaAporte comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de aporte", comando.CuentaId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos, comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (_, turno) = ventanilla.Valor;

        try
        {
            var total = cuenta.Cerrar(comando.UsuarioId.Trim(), fechaValor: fecha.Hoy);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            if (total > 0)
            {
                turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, total,
                    comando.UsuarioId.Trim(), $"Devolución aportes {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy);
                if (turno is not null)
                    turnos.Actualizar(turno);

                var contabilizado = await Contabilizador.ContabilizarAsync(
                    asientos, planCuentas, periodos, mapeos, cuenta.ProductoAporteId,
                    [new("DVAP", total)],
                    $"Devolución aportes {cuenta.NumeroCuenta}", null,
                    comando.UsuarioId.Trim(), cuenta.Id, "DVAP", fecha.Hoy, ct);
                if (!contabilizado.EsExitoso)
                    return Resultado<Guid>.Fallido(contabilizado.Errores);
            }

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
