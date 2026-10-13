using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Aportes.Handlers;

/// <summary>
/// Reparto anual de excedentes (decisión de asamblea): prorratea por
/// certificados vigentes con redondeo a centavo y el pico va a la cuenta con
/// más certificados (determinista, sin perder centavos). Patrón Bulk con una
/// sola unidad de trabajo + un asiento global de declaración. El reparto de un ejercicio no se repite: un segundo
/// reparto pagaría dos veces el mismo excedente.
/// </summary>
internal sealed class DistribuirExcedentesHandler(
    ICuentaAporteRepositorio cuentas,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoActividadFinancieraRepositorio actividades,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<DistribuirExcedentes, int>
{
    public async Task<Resultado<int>> Handle(DistribuirExcedentes c, CancellationToken ct)
    {
        if (await cuentas.ExisteDividendoDelEjercicioAsync(c.Ejercicio, ct))
            return DomainError.BusinessRule(
                $"Los excedentes del ejercicio {c.Ejercicio} ya se distribuyeron; un ejercicio no se reparte dos veces.");

        var activas = (await cuentas.ListarActivasAsync(ct))
            .Where(x => x.Certificados > 0).ToList();
        if (activas.Count == 0) return DomainError.BusinessRule("No hay cuentas con certificados.");
        var totalCert = activas.Sum(x => (long)x.Certificados);

        // Prorrateo exacto + ajuste del pico por redondeo (optimizado O(n)).
        var montos = new decimal[activas.Count];
        var asignado = 0m;
        var idxMax = 0;
        for (var i = 0; i < activas.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            montos[i] = Math.Floor(activas[i].Certificados * c.MontoTotal / totalCert * 100m) / 100m;
            asignado += montos[i];
            if (activas[i].Certificados > activas[idxMax].Certificados) idxMax = i;
        }
        montos[idxMax] += c.MontoTotal - asignado;

        for (var i = 0; i < activas.Count; i++)
        {
            if (montos[i] <= 0) continue;
            activas[i].AcreditarDividendo(montos[i], c.UsuarioId, c.Ejercicio, fechaValor: fecha.Hoy);
            activas[i].EstablecerModificadoPor(c.UsuarioId.Trim());
            cuentas.Actualizar(activas[i]);
        }

        var sucursal = activas[0].SucursalId;
        var ok = await ContabilizadorDeAportes.AsentarDeclaracionAsync(
            asientos, plan, periodos, actividades, cierres, sucursal, c.MontoTotal,
            $"Excedentes {c.Ejercicio}", c.UsuarioId.Trim(), Guid.CreateVersion7(), fecha.Hoy, ct);
        if (!ok.EsExitoso) return Resultado<int>.Fallido(ok.Errores);

        await uow.GuardarCambiosAsync(ct);
        return activas.Count;
    }
}

internal sealed class PagarDividendoHandler(
    ICuentaAporteRepositorio cuentas,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolAporteRepositorio roles,
    IMapeoActividadFinancieraRepositorio actividades,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<PagarDividendo, decimal>
{
    public async Task<Resultado<decimal>> Handle(PagarDividendo c, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de aportes", c.CuentaId);
        var van = await Common.Ventanilla.ResolverAsync(medios, turnos, c.MedioPagoId, c.TurnoId, c.UsuarioId, ct);
        if (!van.EsExitoso) return Resultado<decimal>.Fallido(van.Errores);
        var (medio, turno) = van.Valor;

        try
        {
            var monto = cuenta.PagarDividendo(c.UsuarioId, fechaValor: fecha.Hoy);
            cuenta.EstablecerModificadoPor(c.UsuarioId.Trim());
            cuentas.Actualizar(cuenta);
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, monto, c.UsuarioId.Trim(),
                $"Excedente {cuenta.NumeroCuenta}", fechaValor: fecha.Hoy);
            if (turno is not null) turnos.Actualizar(turno);

            var ok = await ContabilizadorDeAportes.AsentarPagoExcedenteAsync(
                new(asientos, plan, periodos, roles, actividades, cierres), cuenta.SucursalId,
                cuenta.ProductoAporteId, medio.Id, monto,
                $"Pago excedente {cuenta.NumeroCuenta}",
                c.UsuarioId.Trim(), cuenta.Id, fecha.Hoy, ct);
            if (!ok.EsExitoso) return Resultado<decimal>.Fallido(ok.Errores);

            await uow.GuardarCambiosAsync(ct);
            return monto;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
