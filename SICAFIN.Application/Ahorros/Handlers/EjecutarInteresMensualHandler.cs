using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Proceso INTERES-AHORRO-MENSUAL: recorre las libretas activas, capitaliza
/// con retención SRI y contabiliza INAH/RTAH por cuenta. Las cuentas sin
/// interés se omiten (no frenan el lote); todo queda en una sola unidad de
/// trabajo con bitácora Ok/Fallo.
/// </summary>
internal sealed class EjecutarInteresMensualHandler : IManejadorComando<EjecutarInteresMensual, int>
{
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IGrupoImpuestoRepositorio _impuestos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _plan;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IProcesoProgramadoRepositorio? _procesos;
    private readonly IEjecucionProcesoRepositorio? _ejecuciones;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public EjecutarInteresMensualHandler(
        ICuentaAhorroRepositorio cuentas, IGrupoImpuestoRepositorio impuestos,
        IAsientoRepositorio asientos, ICuentaContableRepositorio plan, IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha,
        IProcesoProgramadoRepositorio? procesos = null,
        IEjecucionProcesoRepositorio? ejecuciones = null)
    {
        _cuentas = cuentas; _impuestos = impuestos; _asientos = asientos; _plan = plan;
        _periodos = periodos; _mapeos = mapeos; _cierres = cierres;
        _procesos = procesos; _ejecuciones = ejecuciones; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<int>> Handle(EjecutarInteresMensual c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        if (c.Dias <= 0) return DomainError.Invalid("Los días deben ser mayores a cero.");

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (_procesos is not null && _ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                _procesos, _ejecuciones, "INTERES-AHORRO-MENSUAL", c.UsuarioId.Trim(),
                $"{{\"dias\":{c.Dias}}}", ct);

        try
        {
            var resultado = await EjecutarAsync(c, ct);
            if (!resultado.EsExitoso)
            {
                if (bitacora is not null)
                {
                    Catalogos.BitacoraProceso.CerrarFallo(bitacora, c.UsuarioId.Trim(),
                        string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                    _procesos!.Actualizar(bitacora.Proceso);
                    _ejecuciones!.Actualizar(bitacora.Ejecucion);
                    await _uow.GuardarCambiosAsync(ct);
                }
                return resultado;
            }
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, c.UsuarioId.Trim());
                _procesos!.Actualizar(bitacora.Proceso);
                _ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await _uow.GuardarCambiosAsync(ct);
            return resultado;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, c.UsuarioId.Trim(), ex.Message);
            _procesos!.Actualizar(bitacora.Proceso);
            _ejecuciones!.Actualizar(bitacora.Ejecucion);
            await _uow.GuardarCambiosAsync(ct);
            return DomainError.BusinessRule($"INTERES-AHORRO-MENSUAL falló y quedó en bitácora: {ex.Message}");
        }
    }

    private async Task<Resultado<int>> EjecutarAsync(EjecutarInteresMensual c, CancellationToken ct)
    {
        var grupo = await _impuestos.ObtenerPorNombreAsync("RETENCION_RENTA", ct);
        var tramo = grupo?.TramoEn(_fecha.Hoy);
        var corte = _fecha.Hoy;
        var cuentas = await _cuentas.ListarActivasAsync(ct);
        var procesadas = 0;

        foreach (var cuenta in cuentas)
        {
            ct.ThrowIfCancellationRequested();
            CapitalizadorInteres.Calculo calculo;
            try
            {
                calculo = CapitalizadorInteres.Aplicar(cuenta, c.Dias, tramo, corte, c.UsuarioId);
            }
            catch (DomainException)
            {
                continue; // Sin interés o corte repetido: no frena el lote.
            }
            _cuentas.Actualizar(cuenta);

            var ok = await Contabilizador.ContabilizarConCierreAsync(
                _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("INAH", calculo.Bruto)],
                $"Interés {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "INAH", corte, ct);
            if (!ok.EsExitoso) return Resultado<int>.Fallido(ok.Errores);

            if (calculo.Retencion > 0)
            {
                var ret = await Contabilizador.ContabilizarConCierreAsync(
                    _asientos, _plan, _periodos, _mapeos, _cierres, cuenta.SucursalId,
                    cuenta.ProductoAhorroId, [new("RTAH", calculo.Retencion)],
                    $"Retención {cuenta.NumeroCuenta}", null,
                    c.UsuarioId.Trim(), cuenta.Id, "RTAH", corte, ct);
                if (!ret.EsExitoso) return Resultado<int>.Fallido(ret.Errores);
            }

            procesadas++;
        }

        return procesadas;
    }
}
