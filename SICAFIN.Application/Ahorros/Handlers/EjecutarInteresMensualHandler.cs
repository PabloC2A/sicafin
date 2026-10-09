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
internal sealed class EjecutarInteresMensualHandler(
    ICuentaAhorroRepositorio cuentas,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha,
    IProcesoProgramadoRepositorio? procesos = null,
    IEjecucionProcesoRepositorio? ejecuciones = null)
    : IManejadorComando<EjecutarInteresMensual, int>
{
    public async Task<Resultado<int>> Handle(EjecutarInteresMensual c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        if (c.Dias <= 0) return DomainError.Invalid("Los días deben ser mayores a cero.");

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "INTERES-AHORRO-MENSUAL", c.UsuarioId.Trim(),
                $"{{\"dias\":{c.Dias}}}", ct, uow);

        try
        {
            var resultado = await EjecutarAsync(c, ct);
            if (!resultado.EsExitoso)
            {
                if (bitacora is not null)
                {
                    // El lote no se aplica a medias: se descartan las cuentas y asientos ya tocados
                    // antes de guardar el fallo en bitácora.
                    uow.DescartarCambios();
                    Catalogos.BitacoraProceso.CerrarFallo(bitacora, c.UsuarioId.Trim(),
                        string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                    procesos!.Actualizar(bitacora.Proceso);
                    ejecuciones!.Actualizar(bitacora.Ejecucion);
                    await uow.GuardarCambiosAsync(ct);
                }
                return resultado;
            }
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, c.UsuarioId.Trim());
                procesos!.Actualizar(bitacora.Proceso);
                ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await uow.GuardarCambiosAsync(ct);
            return resultado;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            uow.DescartarCambios();
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, c.UsuarioId.Trim(), ex.Message);
            procesos!.Actualizar(bitacora.Proceso);
            ejecuciones!.Actualizar(bitacora.Ejecucion);
            await uow.GuardarCambiosAsync(ct);
            return DomainError.BusinessRule($"INTERES-AHORRO-MENSUAL falló y quedó en bitácora: {ex.Message}");
        }
    }

    private async Task<Resultado<int>> EjecutarAsync(EjecutarInteresMensual c, CancellationToken ct)
    {
        var retencion = new RetencionPorCuenta(impuestos);
        var corte = fecha.Hoy;
        var cuentasActivas = await cuentas.ListarActivasAsync(ct);
        var procesadas = 0;

        foreach (var cuenta in cuentasActivas)
        {
            ct.ThrowIfCancellationRequested();

            // Cada cuenta retiene según su propia configuración, no según un grupo global.
            var tramo = await retencion.TramoAsync(cuenta, corte, ct);
            if (!tramo.EsExitoso) return Resultado<int>.Fallido(tramo.Errores);

            CapitalizadorInteres.Calculo calculo;
            try
            {
                calculo = CapitalizadorInteres.Aplicar(cuenta, c.Dias, tramo.Valor, corte, c.UsuarioId);
            }
            catch (DomainException)
            {
                continue; // Sin interés o corte repetido: no frena el lote.
            }
            cuentas.Actualizar(cuenta);

            var grupoTx = Guid.CreateVersion7();
            var ok = await Contabilizador.ContabilizarConCierreAsync(
                asientos, plan, periodos, mapeos, cierres, cuenta.SucursalId,
                cuenta.ProductoAhorroId, [new("INAH", calculo.Bruto)],
                $"Interés {cuenta.NumeroCuenta}", null,
                c.UsuarioId.Trim(), cuenta.Id, "INAH", corte, ct,
                grupoTransaccionId: grupoTx);
            if (!ok.EsExitoso) return Resultado<int>.Fallido(ok.Errores);

            if (calculo.Retencion > 0)
            {
                var ret = await Contabilizador.ContabilizarConCierreAsync(
                    asientos, plan, periodos, mapeos, cierres, cuenta.SucursalId,
                    cuenta.ProductoAhorroId, [new("RTAH", calculo.Retencion)],
                    $"Retención {cuenta.NumeroCuenta}", null,
                    c.UsuarioId.Trim(), cuenta.Id, "RTAH", corte, ct,
                    grupoTransaccionId: grupoTx);
                if (!ret.EsExitoso) return Resultado<int>.Fallido(ret.Errores);
            }

            procesadas++;
        }

        return procesadas;
    }
}
