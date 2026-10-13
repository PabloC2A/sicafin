using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

/// <summary>
/// Proceso PROVISION-MENSUAL, corrido cada noche. Por cada crédito activo, o no activo con provisión acumulada, calcula la
/// base en riesgo × % del peldaño del día y asienta solo la diferencia con lo ya provisionado (gasto contra acumulada, o al
/// revés si baja). Como el ajuste sale de la provisión acumulada, correrlo dos veces el mismo día no duplica nada.
/// </summary>
internal sealed class GenerarProvisionDiariaHandler(
    ICreditoRepositorio creditos,
    IEtiquetaMoraRepositorio etiquetas,
    IRangoMoraRepositorio rangos,
    IProvisionCarteraRepositorio provisiones,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    IProcesoProgramadoRepositorio? procesos = null,
    IEjecucionProcesoRepositorio? ejecuciones = null,
    SICAFIN.Domain.Notificaciones.INotificacionRepositorio? buzon = null)
    : IManejadorComando<GenerarProvisionDiaria, int>
{
    public async Task<Resultado<int>> Handle(GenerarProvisionDiaria comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var usuarioId = comando.UsuarioId.Trim();
        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "PROVISION-MENSUAL", usuarioId, null, ct, unitOfWork);

        try
        {
            var resultado = await ProvisionarAsync(usuarioId, ct);
            if (!resultado.EsExitoso)
            {
                // El lote no se aplica a medias: se descartan los ajustes y las provisiones ya tocadas antes de guardar el fallo.
                unitOfWork.DescartarCambios();
                if (bitacora is not null)
                {
                    Catalogos.BitacoraProceso.CerrarFallo(bitacora, usuarioId,
                        string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                    procesos!.Actualizar(bitacora.Proceso);
                    ejecuciones!.Actualizar(bitacora.Ejecucion);
                    await unitOfWork.GuardarCambiosAsync(ct);
                }
                return resultado;
            }
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, usuarioId);
                procesos!.Actualizar(bitacora.Proceso);
                ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await unitOfWork.GuardarCambiosAsync(ct);
            return resultado;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            unitOfWork.DescartarCambios();
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, usuarioId, ex.Message);
            procesos!.Actualizar(bitacora.Proceso);
            ejecuciones!.Actualizar(bitacora.Ejecucion);
            await unitOfWork.GuardarCambiosAsync(ct);
            return DomainError.BusinessRule($"PROVISION-MENSUAL falló y quedó en bitácora: {ex.Message}");
        }
    }

    private async Task<Resultado<int>> ProvisionarAsync(string usuarioId, CancellationToken ct)
    {
        var hoy = fecha.Hoy;
        var activos = await creditos.ListarActivosAsync(ct);
        var noActivos = await creditos.ListarConProvisionNoActivaAsync(ct);
        var rangosLista = await rangos.ListarAsync(ct);
        var generadas = 0;

        foreach (var credito in activos.Concat(noActivos))
        {
            ct.ThrowIfCancellationRequested();
            var etiqueta = await etiquetas.ObtenerPorCreditoAsync(credito.Id, ct);
            var codigo = etiqueta?.RangoCodigo ?? "A1";
            var rango = rangosLista.FirstOrDefault(r => r.Codigo == codigo)
                ?? rangosLista.FirstOrDefault(r => r.Codigo == "A1");

            // Un crédito que deja de estar activo no tiene base: su provisión acumulada se libera.
            var baseRiesgo = credito.Estado == EstadoCredito.Activo ? Math.Max(credito.SaldoCapital, 0m) : 0m;
            var porcentaje = rango?.ProvisionPorcentaje ?? 0m;
            var objetivo = baseRiesgo > 0 && porcentaje > 0
                ? Redondeo.ADosDecimales(baseRiesgo * porcentaje / 100m)
                : 0m;

            var ajuste = credito.AjustarProvisionA(objetivo);
            if (ajuste == 0)
                continue;

            var rangoCodigo = rango?.Codigo ?? codigo;
            var provision = ProvisionCartera.Crear(hoy, credito.Id, rangoCodigo, baseRiesgo, porcentaje, ajuste);
            provision.EstablecerCreadoPor(usuarioId);
            await provisiones.AgregarAsync(provision, ct);
            creditos.Actualizar(credito);

            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                new(asientos, cuentas, periodos, roles, cierres), credito.SucursalId, credito.ProductoCreditoId,
                null, ContabilizadorDeCartera.Provision(Math.Abs(ajuste)),
                $"Provisión {hoy:yyyy-MM-dd} {credito.NumeroCredito} {rangoCodigo}",
                usuarioId, provision.Id, ContabilizadorDeCartera.OrigenProvision, hoy, ct, invertir: ajuste < 0);
            if (!contabilizado.EsExitoso)
                return Resultado<int>.Fallido(contabilizado.Errores);
            if (contabilizado.Valor.HasValue)
                provision.MarcarAsiento(contabilizado.Valor.Value);

            if (objetivo > 0 && buzon is not null && !await buzon.ExistePendienteAsync(
                    credito.Id, SICAFIN.Domain.Notificaciones.TipoNotificacion.ProvisionGenerada, ct))
            {
                await buzon.AgregarAsync(SICAFIN.Domain.Notificaciones.Notificacion.ProvisionGenerada(
                    credito.SucursalId, credito.NumeroCredito, rangoCodigo, hoy, referenciaId: credito.Id), ct);
            }

            generadas++;
        }

        return generadas;
    }
}
