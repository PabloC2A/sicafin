using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ProcesarCierreDiarioSistemaHandler(
    ISender mediador,
    IFechaOperativa fecha,
    IProcesoProgramadoRepositorio? procesos = null,
    IEjecucionProcesoRepositorio? ejecuciones = null,
    IUnitOfWork? unitOfWork = null,
    SICAFIN.Domain.Caja.ITurnoCajaRepositorio? turnos = null,
    SICAFIN.Domain.Caja.ICajaRepositorio? cajas = null,
    SICAFIN.Domain.Notificaciones.INotificacionRepositorio? buzon = null)
    : IManejadorComando<ProcesarCierreDiarioSistema, ResumenCierreDiario>
{
    public async Task<Resultado<ResumenCierreDiario>> Handle(ProcesarCierreDiarioSistema comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var usuarioId = comando.UsuarioId.Trim();
        BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "CIERRE-DIARIO", usuarioId, null, ct, unitOfWork);

        try
        {
            var mora = await mediador.Send(new Creditos.Comandos.CalificarMoraDiaria(usuarioId), ct);
            if (!mora.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"MORA-DIARIA falló: {string.Join(" ", mora.Errores.Select(e => e.Mensaje))}", ct);

            await AvisarTurnosAbiertosAsync(usuarioId, ct);

            // Cargos de ahorros que vencieron (anual, mensual, semanal y de fecha específica): antes del interés, para
            // que el corte del mes parta del saldo ya con los cargos cobrados. Los que no tienen saldo, o cuyo asiento se
            // rechazaría, se omiten y se cuentan: no frenan nada.
            var cargos = await mediador.Send(new PagarCargosVencidosAhorro(usuarioId), ct);
            if (!cargos.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"CARGOS-AHORRO-VENCIDOS falló: {string.Join(" ", cargos.Errores.Select(e => e.Mensaje))}", ct);

            var interesEjecutado = false;
            var cuentasConInteres = 0;
            if (await EsDiaDeCierreAsync(ct))            {
                var interes = await mediador.Send(
                    new EjecutarInteresMensual(fecha.Hoy.Day, usuarioId), ct);
                if (!interes.EsExitoso)
                    return await FalloAsync(bitacora, usuarioId,
                        $"INTERES-AHORRO-MENSUAL falló: {string.Join(" ", interes.Errores.Select(e => e.Mensaje))}", ct);

                interesEjecutado = true;
                cuentasConInteres = interes.Valor;
            }

            var resumen = new ResumenCierreDiario(
                fecha.Hoy, mora.Valor, interesEjecutado, cuentasConInteres,
                cargos.Valor.Cobros, cargos.Valor.SinSaldo, cargos.Valor.Rechazados);
            if (bitacora is not null)
            {
                BitacoraProceso.CerrarOk(bitacora, usuarioId);
                procesos!.Actualizar(bitacora.Proceso);
                ejecuciones!.Actualizar(bitacora.Ejecucion);
                if (unitOfWork is not null)
                    await unitOfWork.GuardarCambiosAsync(ct);
            }
            return resumen;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            return await FalloAsync(bitacora, usuarioId, ex.Message, ct);
        }
    }

    private async Task AvisarTurnosAbiertosAsync(string usuarioId, CancellationToken ct)
    {
        // Turnos que amanecieron abiertos: se avisa una vez por turno.
        if (turnos is null || cajas is null || buzon is null || unitOfWork is null)
        {
            return;
        }

        var hoy = fecha.Hoy;
        var abiertos = await turnos.ListarAsync(null, true, ct);
        foreach (var turno in abiertos.Where(t => DateOnly.FromDateTime(t.AperturaEn) < hoy))
        {
            if (await buzon.ExistePendienteAsync(
                    turno.Id, SICAFIN.Domain.Notificaciones.TipoNotificacion.TurnoSinCerrar, ct))
            {
                continue;
            }

            var caja = await cajas.ObtenerPorIdAsync(turno.CajaId, ct);
            if (caja is null)
            {
                continue;
            }

            await buzon.AgregarAsync(
                SICAFIN.Domain.Notificaciones.Notificacion.TurnoSinCerrar(
                    caja.SucursalId, hoy, referenciaId: turno.Id), ct);
        }

        await unitOfWork.GuardarCambiosAsync(ct);
    }

    /// <summary>
    /// El interés mensual corre una sola vez al mes: el día de cierre configurado (FECHA_CIERRE) o, si el mes es más
    /// corto (febrero), su último día. Con «día mayor o igual» corría el 30 y otra vez el 31 (los meses de 31 días
    /// capitalizaban dos veces) y en febrero nunca llegaba.
    /// </summary>
    private async Task<bool> EsDiaDeCierreAsync(CancellationToken ct)
    {
        var diaCierre = 30;
        if (procesos is not null)
        {
            var proceso = await procesos.ObtenerPorNombreAsync("INTERES-AHORRO-MENSUAL", ct);
            if (proceso is not null && int.TryParse(proceso.ValorParametro("FECHA_CIERRE"), out var leido))
                diaCierre = leido;
        }

        var hoy = fecha.Hoy;
        return hoy.Day == Math.Clamp(diaCierre, 1, DateTime.DaysInMonth(hoy.Year, hoy.Month));
    }

    private async Task<Resultado<ResumenCierreDiario>> FalloAsync(
        BitacoraProceso.Apertura? bitacora, string usuarioId, string error, CancellationToken ct)
    {
        if (bitacora is not null)
        {
            BitacoraProceso.CerrarFallo(bitacora, usuarioId, error);
            procesos!.Actualizar(bitacora.Proceso);
            ejecuciones!.Actualizar(bitacora.Ejecucion);
            if (unitOfWork is not null)
            {
                try
                {
                    await unitOfWork.GuardarCambiosAsync(ct);
                }
                catch
                {
                    // Bitácora best-effort: si el guardado falla (ej. la ejecución
                    // aún no se insertó), se conserva el error original.
                }
            }
        }

        return DomainError.BusinessRule($"CIERRE-DIARIO falló: {error}");
    }
}
