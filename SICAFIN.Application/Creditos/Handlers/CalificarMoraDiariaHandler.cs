using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Creditos.Handlers;

/// <summary>
/// Proceso MORA_DIARIA (cierre operativo nocturno, simplificado sin Batch):
/// recalcula días de atraso por crédito, respeta PausaMora vigente y actualiza
/// la EtiquetaMoraCredito (peldaño A1–E). Idempotente por fecha operativa.
/// </summary>
internal sealed class CalificarMoraDiariaHandler(
    ICreditoRepositorio creditos,
    IRangoMoraRepositorio rangos,
    IMapeoProductoCanastaRepositorio mapas,
    IEtiquetaMoraRepositorio etiquetas,
    IPausaMoraRepositorio pausas,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    INotificacionRepositorio? buzon = null,
    IProcesoProgramadoRepositorio? procesos = null,
    IEjecucionProcesoRepositorio? ejecuciones = null,
    IConfiguracionRepositorio? configuraciones = null)
    : IManejadorComando<CalificarMoraDiaria, int>
{
    public async Task<Resultado<int>> Handle(CalificarMoraDiaria comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (procesos is not null && ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                procesos, ejecuciones, "MORA-DIARIA", comando.UsuarioId.Trim(), null, ct, unitOfWork);

        try
        {
            var calificados = await CalificarAsync(comando.UsuarioId.Trim(), ct);
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, comando.UsuarioId.Trim());
                procesos!.Actualizar(bitacora.Proceso);
                ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await unitOfWork.GuardarCambiosAsync(ct);
            return calificados;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, comando.UsuarioId.Trim(), ex.Message);
            procesos!.Actualizar(bitacora.Proceso);
            ejecuciones!.Actualizar(bitacora.Ejecucion);
            try
            {
                await unitOfWork.GuardarCambiosAsync(ct);
            }
            catch
            {
                // Bitácora best-effort: se conserva el error original.
            }

            return DomainError.BusinessRule($"MORA-DIARIA falló: {ex.Message}");
        }
    }

    private async Task<int> CalificarAsync(string usuarioId, CancellationToken ct)
    {
        var hoy = fecha.Hoy;
        // Gracia global (DIAS_GRACIA_MORA) + tolerancia del proceso
        // MORA-DIARIA: bajo el umbral el crédito sigue al día.
        var umbral = await LeerUmbralGraciaAsync(ct);
        var activos = await creditos.ListarActivosAsync(ct);
        var rangosLista = await rangos.ListarAsync(ct);
        var mapeos = await mapas.ListarAsync(ct);
        var calificados = 0;

        foreach (var credito in activos)
        {
            // Pausa justificada: no sube peldaño mientras cubre hoy.
            var pausasVigentes = await pausas.ListarVigentesAsync(credito.Id, hoy, ct);
            if (pausasVigentes.Count > 0)
                continue;

            var dias = credito.DiasMora(hoy);
            var canastaId = mapeos?.FirstOrDefault(m => m.ProductoCreditoId == credito.ProductoCreditoId)?.CanastaId;
            var etiqueta = await etiquetas.ObtenerPorCreditoAsync(credito.Id, ct);
            if (dias <= umbral)
            {
                // Una operación regularizada debe abandonar su rango anterior: la provisión usa esta etiqueta.
                var alDia = ResolverRango(rangosLista, 0, canastaId);
                if (etiqueta is not null && alDia is not null && (etiqueta.RangoCodigo != alDia.Codigo || etiqueta.DiasMora != dias))
                {
                    etiqueta.Actualizar(alDia.Codigo, dias, hoy);
                    etiqueta.EstablecerModificadoPor(usuarioId);
                    etiquetas.Actualizar(etiqueta);
                    calificados++;
                }
                continue;
            }

            var rango = ResolverRango(rangosLista, dias, canastaId);
            if (rango is null)
                continue;

            if (etiqueta is null)
            {
                etiqueta = EtiquetaMoraCredito.Crear(credito.Id, rango.Codigo, dias, hoy);
                etiqueta.EstablecerCreadoPor(usuarioId);
                await etiquetas.AgregarAsync(etiqueta, ct);
            }
            else if (etiqueta.RangoCodigo != rango.Codigo || etiqueta.DiasMora != dias)
            {
                etiqueta.Actualizar(rango.Codigo, dias, hoy);
                etiqueta.EstablecerModificadoPor(usuarioId);
                etiquetas.Actualizar(etiqueta);
            }
            else
            {
                continue;
            }

            // La mora avisa sola al buzón (una vez por crédito vencido).
            if (buzon is not null && dias > 0)
            {
                var yaAvisado = await buzon.ExistePendienteAsync(
                    credito.Id, TipoNotificacion.CuotaVencida, ct);
                if (!yaAvisado)
                    await buzon.AgregarAsync(Notificacion.CuotaVencida(
                        credito.SucursalId, credito.NumeroCredito, dias, hoy, referenciaId: credito.Id), ct);
            }

            calificados++;
        }

        return calificados;
    }

    private async Task<int> LeerUmbralGraciaAsync(CancellationToken ct)
    {
        var gracia = 0;
        if (configuraciones is not null)
        {
            var cfg = await configuraciones.ObtenerPorClaveAsync("DIAS_GRACIA_MORA", ct);
            _ = int.TryParse(cfg?.Valor, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out gracia);
        }

        var tolerancia = 0;
        if (procesos is not null)
        {
            var proceso = await procesos.ObtenerPorNombreAsync("MORA-DIARIA", ct);
            _ = int.TryParse(proceso?.ValorParametro("TOLERANCIA"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out tolerancia);
        }

        return Math.Max(0, gracia + tolerancia);
    }

    private static RangoMora? ResolverRango(IReadOnlyList<RangoMora> rangos, int dias, Guid? canastaId)
    {
        var pool = canastaId.HasValue && canastaId.Value != Guid.Empty
            ? rangos.Where(r => r.CanastaId == canastaId.Value).ToList()
            : rangos;

        if (pool.Count == 0) pool = rangos;

        return pool
            .Where(r => r.Cubre(dias))
            .OrderBy(r => r.DiasDesde)
            .FirstOrDefault()
            ?? pool.FirstOrDefault(r => r.Codigo == "A1")
            ?? rangos.FirstOrDefault(r => r.Codigo == "A1");
    }
}
