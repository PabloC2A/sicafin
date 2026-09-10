using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class AplicarCargoAhorroHandler : IManejadorComando<AplicarCargoAhorro, Guid>
{
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _plan;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public AplicarCargoAhorroHandler(
        ICuentaAhorroRepositorio cuentas, IAsientoRepositorio asientos, ICuentaContableRepositorio plan,
        IPeriodoRepositorio periodos, IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _cuentas = cuentas; _asientos = asientos; _plan = plan; _periodos = periodos;
        _mapeos = mapeos; _cierres = cierres; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(AplicarCargoAhorro c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var cuenta = await _cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);
        try
        {
            cuenta.AplicarCargo(c.Monto, c.UsuarioId, c.Concepto);
            cuenta.EstablecerModificadoPor(c.UsuarioId.Trim());
            _cuentas.Actualizar(cuenta);

            var ok = await Contabilizador.ContabilizarConCierreAsync(
                _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("NDAH", c.Monto)],
                $"Cargo ahorro {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "NDAH", _fecha.Hoy, ct);
            if (!ok.EsExitoso) return Resultado<Guid>.Fallido(ok.Errores);

            await _uow.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class CapitalizarInteresConRetencionHandler : IManejadorComando<CapitalizarInteresConRetencion, decimal>
{
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IGrupoImpuestoRepositorio _impuestos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _plan;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public CapitalizarInteresConRetencionHandler(
        ICuentaAhorroRepositorio cuentas, IGrupoImpuestoRepositorio impuestos,
        IAsientoRepositorio asientos, ICuentaContableRepositorio plan, IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _cuentas = cuentas; _impuestos = impuestos; _asientos = asientos; _plan = plan;
        _periodos = periodos; _mapeos = mapeos; _cierres = cierres; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<decimal>> Handle(CapitalizarInteresConRetencion c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        if (c.Dias <= 0) return DomainError.Invalid("Los días deben ser mayores a cero.");
        var cuenta = await _cuentas.ObtenerPorIdAsync(c.CuentaId, ct);
        if (cuenta is null) return DomainError.NotFound("Cuenta de ahorros", c.CuentaId);

        try
        {
            var grupo = await _impuestos.ObtenerPorNombreAsync("RETENCION_RENTA", ct);
            var tramo = grupo?.TramoEn(_fecha.Hoy);
            var corte = _fecha.Hoy;
            var calculo = CapitalizadorInteres.Aplicar(cuenta, c.Dias, tramo, corte, c.UsuarioId);
            _cuentas.Actualizar(cuenta);

            var ok = await Contabilizador.ContabilizarConCierreAsync(
                _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("INAH", calculo.Bruto)],
                $"Interés {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "INAH", corte, ct);
            if (!ok.EsExitoso) return Resultado<decimal>.Fallido(ok.Errores);

            if (calculo.Retencion > 0)
            {
                var ret = await Contabilizador.ContabilizarConCierreAsync(
                    _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId,
                    cuenta.ProductoAhorroId, [new("RTAH", calculo.Retencion)],
                    $"Retención {cuenta.NumeroCuenta}", null,
                    c.UsuarioId.Trim(), cuenta.Id, "RTAH", corte, ct);
                if (!ret.EsExitoso) return Resultado<decimal>.Fallido(ret.Errores);
            }

            await _uow.GuardarCambiosAsync(ct);
            return calculo.Neto;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
