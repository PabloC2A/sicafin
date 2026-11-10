using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Proceso INTERES-AHORRO-MENSUAL, corrido cada noche. Por cada cuenta con tasa: abona los periodos cuyo corte ya pasó (el
/// abono se asienta el día siguiente al corte) y devenga los días hasta hoy sobre el saldo de cada día.
/// Contabiliza el devengo contra intereses causados por pagar y el abono contra ese pasivo. Todo queda en una sola unidad
/// de trabajo con bitácora Ok/Fallo: un error descarta el lote entero.
/// </summary>
internal sealed class EjecutarInteresMensualHandler(
    ICuentaAhorroRepositorio cuentas,
    IGrupoImpuestoRepositorio impuestos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio plan,
    IPeriodoRepositorio periodos,
    IMapeoRolProductoRepositorio roles,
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

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "INTERES-AHORRO-MENSUAL", c.UsuarioId.Trim(), null, ct, uow);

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
        var contexto = new ContabilizadorDeAhorro.Contexto(asientos, plan, periodos, roles, cierres);
        var hoy = fecha.Hoy;
        var usuarioId = c.UsuarioId.Trim();
        var cuentasActivas = await cuentas.ListarActivasAsync(ct);

        // Validación previa: cada cuenta que puede tener interés que abonar (saldo o interés causado pendiente) resuelve su
        // retención antes de tocar ninguna. Si alguna no se puede resolver el lote se rechaza completo (no se aplica a medias,
        // no se paga interés bruto), pero informando TODAS las cuentas a corregir y no solo la primera.
        var tramos = new Dictionary<Guid, TramoImpuesto?>();
        var errores = new List<DomainError>();
        foreach (var cuenta in cuentasActivas)
        {
            ct.ThrowIfCancellationRequested();
            if (cuenta.TasaPactada <= 0 || (cuenta.Saldo <= 0 && cuenta.InteresCausado <= 0))
                continue;

            var tramo = await retencion.TramoAsync(cuenta, hoy, ct);
            if (tramo.EsExitoso)
                tramos[cuenta.Id] = tramo.Valor;
            else
                errores.AddRange(tramo.Errores);
        }

        if (errores.Count > 0)
            return Resultado<int>.Fallido(ResumirErrores(errores));

        var procesadas = 0;
        foreach (var cuenta in cuentasActivas)
        {
            ct.ThrowIfCancellationRequested();
            if (!tramos.TryGetValue(cuenta.Id, out var tramo))
                continue; // Sin tasa: no hay interés que devengar ni abonar.

            var movimiento = false;

            // Periodos vencidos: el corte ya pasó, así que el abono cae en hoy o antes. Se devenga hasta el corte, se abona y
            // se sigue con el siguiente periodo: si la app no corrió el día del abono, no se pierde ninguno.
            while (true)
            {
                var corte = PeriodosDeAbono.ProximoCorte(cuenta.Terminos.Abono, cuenta.FechaUltimoInteres, cuenta.FechaApertura);
                if (corte >= hoy)
                    break;

                var devengoHastaCorte = cuenta.Devengar(corte);
                var asientoDevengo = await ContabilizadorDeAhorro.AsentarDevengoAsync(
                    contexto, cuenta, devengoHastaCorte, hoy, usuarioId, $"Devengo {cuenta.NumeroCuenta}", ct);
                if (!asientoDevengo.EsExitoso)
                    return Resultado<int>.Fallido(asientoDevengo.Errores);

                var capitalizacion = CapitalizadorInteres.Abonar(cuenta, corte, hoy, tramo, usuarioId);
                if (capitalizacion is not null)
                {
                    var asientoAbono = await ContabilizadorDeAhorro.AsentarCapitalizacionAsync(
                        contexto, cuenta, capitalizacion, tramo, usuarioId,
                        $"Interés {cuenta.NumeroCuenta}", $"Retención {cuenta.NumeroCuenta}", ct);
                    if (!asientoAbono.EsExitoso)
                        return Resultado<int>.Fallido(asientoAbono.Errores);
                }

                movimiento |= devengoHastaCorte > 0 || capitalizacion is not null;
            }

            // El devengo llega hasta ayer: el saldo de un día solo es final cuando el día cerró, así que la corrida de hoy
            // devenga lo que ya cerró y no lo que aún pueden mover las operaciones de hoy.
            var devengoHoy = cuenta.Devengar(hoy.AddDays(-1));
            var asientoHoy = await ContabilizadorDeAhorro.AsentarDevengoAsync(
                contexto, cuenta, devengoHoy, hoy, usuarioId, $"Devengo {cuenta.NumeroCuenta}", ct);
            if (!asientoHoy.EsExitoso)
                return Resultado<int>.Fallido(asientoHoy.Errores);

            cuentas.Actualizar(cuenta);
            if (movimiento || devengoHoy > 0)
                procesadas++;
        }

        return procesadas;
    }

    private const int MaximoErroresInformados = 20;

    /// <summary>Un lote con miles de cuentas mal configuradas no debe producir un mensaje de miles de líneas.</summary>
    private static List<DomainError> ResumirErrores(List<DomainError> errores)
    {
        if (errores.Count <= MaximoErroresInformados)
            return errores;

        var resumen = errores.Take(MaximoErroresInformados).ToList();
        resumen.Add(DomainError.BusinessRule(
            $"... y {errores.Count - MaximoErroresInformados} cuentas más con la retención sin resolver."));
        return resumen;
    }
}
