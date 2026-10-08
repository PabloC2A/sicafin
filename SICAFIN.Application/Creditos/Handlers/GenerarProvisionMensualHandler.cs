using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

/// <summary>
/// Proceso PROVISION_MENSUAL: base en riesgo (saldo capital) × % del peldaño
/// vigente → asiento gasto vs. acumulada (PRCR). Reversa el mes anterior con
/// asiento espejo antes de provisionar (pérdida esperada SEPS).
/// </summary>
internal sealed class GenerarProvisionMensualHandler(
    ICreditoRepositorio creditos,
    IEtiquetaMoraRepositorio etiquetas,
    IRangoMoraRepositorio rangos,
    IProvisionCarteraRepositorio provisiones,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas,
    IPeriodoRepositorio periodos,
    IMapeoContableRepositorio mapeos,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IProcesoProgramadoRepositorio? procesos = null,
    IEjecucionProcesoRepositorio? ejecuciones = null,
    SICAFIN.Domain.Notificaciones.INotificacionRepositorio? buzon = null)
    : IManejadorComando<GenerarProvisionMensual, int>
{

    public async Task<Resultado<int>> Handle(GenerarProvisionMensual comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "PROVISION-MENSUAL", comando.UsuarioId.Trim(),
                $"{{\"anio\":{comando.Anio},\"mes\":{comando.Mes}}}", ct, unitOfWork);

        try
        {
            var resultado = await ProvisionarAsync(comando, ct);
            if (!resultado.EsExitoso)
            {
                // Regla de negocio (período duplicado, cuenta mala): queda en
                // bitácora como fallo para auditoría y se devuelve el error.
                if (bitacora is not null)
                {
                    Catalogos.BitacoraProceso.CerrarFallo(bitacora, comando.UsuarioId.Trim(),
                        string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                    procesos!.Actualizar(bitacora.Proceso);
                    ejecuciones!.Actualizar(bitacora.Ejecucion);
                    await unitOfWork.GuardarCambiosAsync(ct);
                }
                return resultado;
            }
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, comando.UsuarioId.Trim());
                procesos!.Actualizar(bitacora.Proceso);
                ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await unitOfWork.GuardarCambiosAsync(ct);
            return resultado;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, comando.UsuarioId.Trim(), ex.Message);
            procesos!.Actualizar(bitacora.Proceso);
            ejecuciones!.Actualizar(bitacora.Ejecucion);
            await unitOfWork.GuardarCambiosAsync(ct);
            return DomainError.BusinessRule($"PROVISION-MENSUAL falló y quedó en bitácora: {ex.Message}");
        }
    }

    private async Task<Resultado<int>> ProvisionarAsync(GenerarProvisionMensual comando, CancellationToken ct)
    {
        var existentes = await provisiones.ListarPeriodoAsync(comando.Anio, comando.Mes, ct);
        if (existentes.Count > 0)
            return DomainError.Conflict($"La provisión {comando.Anio}-{comando.Mes:D2} ya fue generada.");

        var activos = await creditos.ListarActivosAsync(ct);
        var rangosLista = await rangos.ListarAsync(ct);
        var generadas = 0;

        foreach (var credito in activos)
        {
            var etiqueta = await etiquetas.ObtenerPorCreditoAsync(credito.Id, ct);
            var codigo = etiqueta?.RangoCodigo ?? "A1";
            var rango = rangosLista.FirstOrDefault(r => r.Codigo == codigo)
                ?? rangosLista.FirstOrDefault(r => r.Codigo == "A1");
            if (rango is null || rango.ProvisionPorcentaje == 0)
                continue;

            var @base = credito.SaldoCapital;
            if (@base <= 0)
                continue;

            var provision = ProvisionCartera.Crear(
                comando.Anio, comando.Mes, credito.Id, rango.Codigo, @base, rango.ProvisionPorcentaje);
            if (provision.Monto <= 0)
                continue;
            provision.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await provisiones.AgregarAsync(provision, ct);

            var contabilizado = await Contabilizador.ContabilizarConCierreAsync(
                asientos, cuentas, periodos, mapeos, cierres, credito.SucursalId,
                credito.ProductoCreditoId,
                [new("PRCR", provision.Monto)],
                $"Provisión {comando.Anio}-{comando.Mes:D2} {credito.NumeroCredito} {rango.Codigo}",
                null, comando.UsuarioId.Trim(), provision.Id, "PRCR",
                new DateOnly(comando.Anio, comando.Mes, DateTime.DaysInMonth(comando.Anio, comando.Mes)), ct);
            if (!contabilizado.EsExitoso)
                return Resultado<int>.Fallido(contabilizado.Errores);
            if (contabilizado.Valor.HasValue)
                provision.MarcarAsiento(contabilizado.Valor.Value);

            if (buzon is not null && !await buzon.ExistePendienteAsync(
                    credito.Id, SICAFIN.Domain.Notificaciones.TipoNotificacion.ProvisionGenerada, ct))
            {
                var finMes = new DateOnly(comando.Anio, comando.Mes, DateTime.DaysInMonth(comando.Anio, comando.Mes));
                await buzon.AgregarAsync(SICAFIN.Domain.Notificaciones.Notificacion.ProvisionGenerada(
                    credito.SucursalId, credito.NumeroCredito, rango.Codigo, finMes, referenciaId: credito.Id), ct);
            }

            generadas++;
        }

        return generadas;
    }
}
