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
internal sealed class CalificarMoraDiariaHandler
    : IManejadorComando<CalificarMoraDiaria, int>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IRangoMoraRepositorio _rangos;
    private readonly IMapeoProductoCanastaRepositorio _mapas;
    private readonly IEtiquetaMoraRepositorio _etiquetas;
    private readonly IPausaMoraRepositorio _pausas;
    private readonly INotificacionRepositorio? _buzon;
    private readonly IProcesoProgramadoRepositorio? _procesos;
    private readonly IEjecucionProcesoRepositorio? _ejecuciones;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public CalificarMoraDiariaHandler(
        ICreditoRepositorio creditos,
        IRangoMoraRepositorio rangos,
        IMapeoProductoCanastaRepositorio mapas,
        IEtiquetaMoraRepositorio etiquetas,
        IPausaMoraRepositorio pausas,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha,
        INotificacionRepositorio? buzon = null,
        IProcesoProgramadoRepositorio? procesos = null,
        IEjecucionProcesoRepositorio? ejecuciones = null)
    {
        _creditos = creditos;
        _rangos = rangos;
        _mapas = mapas;
        _etiquetas = etiquetas;
        _pausas = pausas;
        _buzon = buzon;
        _procesos = procesos;
        _ejecuciones = ejecuciones;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<int>> Handle(CalificarMoraDiaria comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        Catalogos.BitacoraProceso.Apertura? bitacora = null;
        if (_procesos is not null && _ejecuciones is not null)
            bitacora = await Catalogos.BitacoraProceso.IniciarAsync(
                _procesos, _ejecuciones, "MORA-DIARIA", comando.UsuarioId.Trim(), null, ct);

        try
        {
            var calificados = await CalificarAsync(comando.UsuarioId.Trim(), ct);
            if (bitacora is not null)
            {
                Catalogos.BitacoraProceso.CerrarOk(bitacora, comando.UsuarioId.Trim());
                _procesos!.Actualizar(bitacora.Proceso);
                _ejecuciones!.Actualizar(bitacora.Ejecucion);
            }
            await _unitOfWork.GuardarCambiosAsync(ct);
            return calificados;
        }
        catch (Exception ex) when (bitacora is not null)
        {
            Catalogos.BitacoraProceso.CerrarFallo(bitacora, comando.UsuarioId.Trim(), ex.Message);
            _procesos!.Actualizar(bitacora.Proceso);
            _ejecuciones!.Actualizar(bitacora.Ejecucion);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return DomainError.BusinessRule($"MORA-DIARIA falló y quedó en bitácora: {ex.Message}");
        }
    }

    private async Task<int> CalificarAsync(string usuarioId, CancellationToken ct)
    {

        var hoy = _fecha.Hoy;
        var activos = await _creditos.ListarActivosAsync(ct);
        var rangos = await _rangos.ListarAsync(ct);
        var calificados = 0;

        foreach (var credito in activos)
        {
            // Pausa justificada: no sube peldaño mientras cubre hoy.
            var pausas = await _pausas.ListarVigentesAsync(credito.Id, hoy, ct);
            if (pausas.Count > 0)
                continue;

            var dias = credito.DiasMora(hoy);
            var rango = ResolverRango(rangos, credito, dias);
            if (rango is null)
                continue;

            var etiqueta = await _etiquetas.ObtenerPorCreditoAsync(credito.Id, ct);
            if (etiqueta is null)
            {
                etiqueta = EtiquetaMoraCredito.Crear(credito.Id, rango.Codigo, dias, hoy);
                etiqueta.EstablecerCreadoPor(usuarioId);
                await _etiquetas.AgregarAsync(etiqueta, ct);
            }
            else if (etiqueta.RangoCodigo != rango.Codigo || etiqueta.DiasMora != dias)
            {
                etiqueta.Actualizar(rango.Codigo, dias, hoy);
                etiqueta.EstablecerModificadoPor(usuarioId);
                _etiquetas.Actualizar(etiqueta);
            }
            else
            {
                continue;
            }

            // La mora avisa sola al buzón (una vez por crédito vencido).
            if (_buzon is not null && dias > 0)
            {
                var yaAvisado = await _buzon.ExistePendienteAsync(
                    credito.Id, TipoNotificacion.CuotaVencida, ct);
                if (!yaAvisado)
                    await _buzon.AgregarAsync(Notificacion.CuotaVencida(
                        credito.SucursalId, credito.NumeroCredito, dias, hoy, referenciaId: credito.Id), ct);
            }

            calificados++;
        }

        return calificados;
    }

    private static RangoMora? ResolverRango(IReadOnlyList<RangoMora> rangos, Credito credito, int dias)
    {
        // Si hay amarre producto→canasta, filtra por ella; si no, usa toda la escalera.
        // El mapeo se resuelve en el handler vía _mapas cuando exista; aquí cubre por días.
        return rangos
            .Where(r => r.Cubre(dias))
            .OrderBy(r => r.DiasDesde)
            .FirstOrDefault()
            ?? rangos.Where(r => r.Codigo == "A1").FirstOrDefault();
    }
}
