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
    IMapeoContableRepositorio mapeos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<ComprarCertificados, Guid>
{
    public async Task<Resultado<Guid>> Handle(ComprarCertificados comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que opera es obligatorio.");

        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de aporte", comando.CuentaId);

        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos,
            comando.MedioPagoId, comando.TurnoId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cuenta.Comprar(comando.Certificados, comando.UsuarioId.Trim(), turno?.Id, medio.Id,
                comando.Referencia, comando.Banco);
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);

            var total = comando.Certificados * cuenta.ValorNominal;
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, total,
                comando.UsuarioId.Trim(), $"Compra certificados {cuenta.NumeroCuenta}");
            if (turno is not null)
                turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                asientos, planCuentas, periodos, mapeos, cuenta.ProductoAporteId,
                [new("DECE", total)],
                $"Compra certificados {cuenta.NumeroCuenta}", null,
                comando.UsuarioId.Trim(), cuenta.Id, "DECE", fecha.Hoy, ct);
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
