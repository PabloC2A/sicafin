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
            // que el abono del periodo parta del saldo ya con los cargos cobrados. Los que no tienen saldo, o cuyo asiento se
            // rechazaría, se omiten y se cuentan: no frenan nada.
            var cargos = await mediador.Send(new PagarCargosVencidosAhorro(usuarioId), ct);
            if (!cargos.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"CARGOS-AHORRO-VENCIDOS falló: {string.Join(" ", cargos.Errores.Select(e => e.Mensaje))}", ct);

            // Inactividad de las cuentas (inactiva, dormida, abandonada): antes del interés para que una cuenta que se
            // abandona entregue su saldo con el interés ya abonado y no vuelva a devengar.
            var actividad = await mediador.Send(new Ahorros.Comandos.ActualizarActividadDeCuentasAhorro(usuarioId), ct);
            if (!actividad.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"INACTIVIDAD-AHORRO falló: {string.Join(" ", actividad.Errores.Select(e => e.Mensaje))}" +
                    SugerenciaDeCuentaFaltante(actividad.Errores), ct);

            // Cada noche: devenga el día de cada cuenta con interés y abona los periodos cuyo corte ya pasó.
            var interes = await mediador.Send(new EjecutarInteresMensual(usuarioId), ct);
            if (!interes.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"INTERES-AHORRO-MENSUAL falló: {string.Join(" ", interes.Errores.Select(e => e.Mensaje))}" +
                    SugerenciaDeCuentaFaltante(interes.Errores), ct);

            // Cada noche: lleva la provisión de cada crédito a la base del día. Idempotente: correrla dos veces no duplica.
            var provision = await mediador.Send(new Creditos.Comandos.GenerarProvisionDiaria(usuarioId), ct);
            if (!provision.EsExitoso)
                return await FalloAsync(bitacora, usuarioId,
                    $"PROVISION-MENSUAL falló: {string.Join(" ", provision.Errores.Select(e => e.Mensaje))}" +
                    SugerenciaDeCuentaFaltante(provision.Errores), ct);

            var resumen = new ResumenCierreDiario(
                fecha.Hoy, mora.Valor, true, interes.Valor,
                cargos.Valor.Cobros, cargos.Valor.SinSaldo, cargos.Valor.Rechazados,
                actividad.Valor.Inactivadas, actividad.Valor.Dormidas, actividad.Valor.Abandonadas);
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

    /// <summary>
    /// Si el paso falló porque a un producto le falta la cuenta de un rol, el cierre queda detenido hasta configurarla:
    /// el mensaje lo dice y nombra dónde ver qué productos faltan. Sin esto el operador solo ve el rechazo.
    /// </summary>
    private static string SugerenciaDeCuentaFaltante(IEnumerable<DomainError> errores) =>
        errores.Any(e => e.Mensaje.Contains("no tiene cuenta contable para el rol", StringComparison.Ordinal))
            ? " El cierre quedó detenido en este paso: configure la cuenta que falta en el producto " +
              "(consulta «productos pendientes de habilitar») y vuelva a ejecutarlo; lo ya procesado no se duplica."
            : string.Empty;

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
