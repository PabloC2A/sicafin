using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ComprarCertificadosHandler(
    ICuentaAporteRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolAporteRepositorio roles,
    IMapeoActividadFinancieraRepositorio actividades,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICierreContableRepositorio? cierres = null)
    : IManejadorComando<ComprarCertificados, Guid>
{
    public async Task<Resultado<Guid>> Handle(ComprarCertificados comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de aporte", comando.CuentaId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cuenta.Comprar(comando.Certificados, comando.UsuarioId.Trim(), turno?.Id, medio.Id,
                comando.Referencia, comando.Banco, fechaValor: fecha.Hoy);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            var total = comando.Certificados * cuenta.ValorNominal;
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, total,
                comando.UsuarioId.Trim(), $"Compra certificados {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy);
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await ContabilizadorDeAportes.AsentarCompraAsync(
                new(asientos, planCuentas, periodos, roles, actividades, cierres), cuenta.SucursalId,
                cuenta.ProductoAporteId, medio.Id, total,
                $"Compra certificados {cuenta.NumeroCuenta}",
                comando.UsuarioId.Trim(), cuenta.Id, fecha.Hoy, ct);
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
