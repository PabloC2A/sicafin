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
/// sola unidad de trabajo + un asiento global EXAP.
/// </summary>
internal sealed class DistribuirExcedentesHandler : IManejadorComando<DistribuirExcedentes, int>
{
    private readonly ICuentaAporteRepositorio _cuentas;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _plan;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public DistribuirExcedentesHandler(
        ICuentaAporteRepositorio cuentas, IAsientoRepositorio asientos, ICuentaContableRepositorio plan,
        IPeriodoRepositorio periodos, IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _cuentas = cuentas; _asientos = asientos; _plan = plan; _periodos = periodos;
        _mapeos = mapeos; _cierres = cierres; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<int>> Handle(DistribuirExcedentes c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        if (c.MontoTotal <= 0) return DomainError.Invalid("El excedente debe ser mayor a cero.");
        if (c.Ejercicio < 2000 || c.Ejercicio > 2100) return DomainError.Invalid("El ejercicio no es válido.");

        var activas = (await _cuentas.ListarActivasAsync(ct))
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
            activas[i].AcreditarDividendo(montos[i], c.UsuarioId, c.Ejercicio);
            activas[i].EstablecerModificadoPor(c.UsuarioId.Trim());
            _cuentas.Actualizar(activas[i]);
        }

        var sucursal = activas[0].SucursalId;
        var ok = await Contabilizador.ContabilizarConCierreAsync(
            _asientos, _plan, _periodos, _mapeos, _cierres, sucursal, null,
            [new("EXAP", c.MontoTotal)],
            $"Excedentes {c.Ejercicio}", null,
            c.UsuarioId.Trim(), Guid.CreateVersion7(), "EXAP", _fecha.Hoy, ct);
        if (!ok.EsExitoso) return Resultado<int>.Fallido(ok.Errores);

        await _uow.GuardarCambiosAsync(ct);
        return activas.Count;
    }
}

internal sealed class PagarDividendoHandler : IManejadorComando<PagarDividendo, decimal>
{
    private readonly ICuentaAporteRepositorio _cuentas;
    private readonly IMedioPagoRepositorio _medios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _plan;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public PagarDividendoHandler(
        ICuentaAporteRepositorio cuentas, IMedioPagoRepositorio medios, ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos, ICuentaContableRepositorio plan, IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _cuentas = cuentas; _medios = medios; _turnos = turnos; _asientos = asientos;
        _plan = plan; _periodos = periodos; _mapeos = mapeos; _cierres = cierres;
        _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<decimal>> Handle(PagarDividendo c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var cuenta = await _cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de aportes", c.CuentaId);
        var van = await Common.Ventanilla.ResolverAsync(_medios, _turnos, c.MedioPagoId, c.TurnoId, ct);
        if (!van.EsExitoso) return Resultado<decimal>.Fallido(van.Errores);
        var (_, turno) = van.Valor;

        try
        {
            var monto = cuenta.PagarDividendo(c.UsuarioId);
            cuenta.EstablecerModificadoPor(c.UsuarioId.Trim());
            _cuentas.Actualizar(cuenta);
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, monto, c.UsuarioId.Trim(),
                $"Excedente {cuenta.NumeroCuenta}");
            if (turno is not null) _turnos.Actualizar(turno);

            var ok = await Contabilizador.ContabilizarConCierreAsync(
                _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId, null,
                [new("PGEX", monto)],
                $"Pago excedente {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "PGEX", _fecha.Hoy, ct);
            if (!ok.EsExitoso) return Resultado<decimal>.Fallido(ok.Errores);

            await _uow.GuardarCambiosAsync(ct);
            return monto;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
