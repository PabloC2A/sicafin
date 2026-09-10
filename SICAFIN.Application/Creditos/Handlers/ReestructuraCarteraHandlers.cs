using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class SolicitarReestructuraHandler : IManejadorComando<SolicitarReestructura, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly ISolicitudReestructuraRepositorio _solicitudes;
    private readonly INotificacionRepositorio _buzon;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public SolicitarReestructuraHandler(
        ICreditoRepositorio creditos, ISolicitudReestructuraRepositorio solicitudes,
        INotificacionRepositorio buzon, IUnitOfWork uow, IFechaOperativa fecha)
    {
        _creditos = creditos; _solicitudes = solicitudes; _buzon = buzon; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(SolicitarReestructura c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var credito = await _creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        if (credito.Estado != EstadoCredito.Activo) return DomainError.BusinessRule("Solo se reestructuran créditos activos.");

        try
        {
            var sol = SolicitudReestructura.Solicitar(c.CreditoId, c.Tipo, c.MesesExtra, c.MesesGracia,
                c.NuevaTasaAnual, c.Motivo, c.UsuarioId, _fecha.Hoy);
            sol.EstablecerCreadoPor(c.UsuarioId.Trim());
            await _solicitudes.AgregarAsync(sol, ct);
            await _buzon.AgregarAsync(Notificacion.CreditoPorAprobar(credito.SucursalId,
                credito.NumeroCredito, _fecha.Hoy, referenciaId: sol.Id), ct);
            await _uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class AprobarReestructuraHandler : IManejadorComando<AprobarReestructura, Guid>
{
    private readonly ISolicitudReestructuraRepositorio _solicitudes;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;
    public AprobarReestructuraHandler(ISolicitudReestructuraRepositorio s, IUnitOfWork u, IFechaOperativa f)
    { _solicitudes = s; _uow = u; _fecha = f; }

    public async Task<Resultado<Guid>> Handle(AprobarReestructura c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var sol = await _solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        try
        {
            sol.Aprobar(c.UsuarioId, _fecha.Hoy);
            sol.EstablecerModificadoPor(c.UsuarioId.Trim());
            _solicitudes.Actualizar(sol);
            await _uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class RechazarReestructuraHandler : IManejadorComando<RechazarReestructura, Guid>
{
    private readonly ISolicitudReestructuraRepositorio _solicitudes;
    private readonly IUnitOfWork _uow;
    public RechazarReestructuraHandler(ISolicitudReestructuraRepositorio s, IUnitOfWork u) { _solicitudes = s; _uow = u; }

    public async Task<Resultado<Guid>> Handle(RechazarReestructura c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var sol = await _solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        try
        {
            sol.Rechazar(c.Motivo, c.UsuarioId);
            _solicitudes.Actualizar(sol);
            await _uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class AplicarReestructuraHandler : IManejadorComando<AplicarReestructura, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly ISolicitudReestructuraRepositorio _solicitudes;
    private readonly ICalendarioRepositorio _calendario;
    private readonly IFeriadoRepositorio _feriados;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public AplicarReestructuraHandler(
        ICreditoRepositorio creditos, ISolicitudReestructuraRepositorio solicitudes,
        ICalendarioRepositorio calendario, IFeriadoRepositorio feriados,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _creditos = creditos; _solicitudes = solicitudes;
        _calendario = calendario; _feriados = feriados; _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(AplicarReestructura c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var sol = await _solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        var credito = await _creditos.ObtenerPorIdAsync(sol.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", sol.CreditoId);

        try
        {
            Func<DateOnly, bool>? inhabil = null;
            var cal = await _calendario.ObtenerUnicoAsync(ct);
            if (cal is not null && cal.TrasladaVencimiento)
            {
                var fers = await _feriados.ListarAsync(true, ct);
                inhabil = f => cal.EsInhabil(f, fers);
            }

            credito.AplicarReestructura(sol, _fecha.Hoy, inhabil);
            credito.EstablecerModificadoPor(c.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            sol.MarcarAplicada(c.UsuarioId.Trim());
            sol.EstablecerModificadoPor(c.UsuarioId.Trim());
            _solicitudes.Actualizar(sol);
            await _uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class EjecutarGaranteHandler : IManejadorComando<EjecutarGarante, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IMedioPagoRepositorio _medios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;

    public EjecutarGaranteHandler(
        ICreditoRepositorio creditos, IMedioPagoRepositorio medios, ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos, ICuentaContableRepositorio cuentas, IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos, ICierreContableRepositorio cierres,
        IUnitOfWork uow, IFechaOperativa fecha)
    {
        _creditos = creditos; _medios = medios; _turnos = turnos; _asientos = asientos;
        _cuentas = cuentas; _periodos = periodos; _mapeos = mapeos; _cierres = cierres;
        _uow = uow; _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(EjecutarGarante c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var credito = await _creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        var van = await Ventanilla.ResolverAsync(_medios, _turnos, c.MedioPagoId, c.TurnoId, ct);
        if (!van.EsExitoso) return Resultado<Guid>.Fallido(van.Errores);
        var (_, turno) = van.Valor;

        try
        {
            credito.EjecutarGarante(c.IndiceGarante, c.Monto, c.UsuarioId, _fecha.Hoy);
            credito.EstablecerModificadoPor(c.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, c.Monto, c.UsuarioId.Trim(),
                $"Ejecución garante {credito.NumeroCredito}");
            if (turno is not null) _turnos.Actualizar(turno);

            var ok = await Contabilidad.Contabilizador.ContabilizarConCierreAsync(
                _asientos, _cuentas, _periodos, _mapeos, _cierres, credito.SucursalId,
                credito.ProductoCreditoId, [new("CGCR", c.Monto)],
                $"Ejecución garante {credito.NumeroCredito}", null,
                c.UsuarioId.Trim(), credito.Id, "CGCR", _fecha.Hoy, ct);
            if (!ok.EsExitoso) return Resultado<Guid>.Fallido(ok.Errores);

            await _uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class ReasignarOficialHandler : IManejadorComando<ReasignarOficial, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IHistorialOficialRepositorio _historial;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;
    public ReasignarOficialHandler(ICreditoRepositorio c, IHistorialOficialRepositorio h, IUnitOfWork u, IFechaOperativa f)
    { _creditos = c; _historial = h; _uow = u; _fecha = f; }

    public async Task<Resultado<Guid>> Handle(ReasignarOficial c, CancellationToken ct)
    {
        var credito = await _creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        try
        {
            var anterior = credito.OficialId;
            credito.CambiarOficial(c.NuevoOficialId, c.UsuarioId);
            _creditos.Actualizar(credito);
            var h = HistorialOficialCredito.Crear(credito.Id, anterior, c.NuevoOficialId, _fecha.Hoy, c.Motivo, c.UsuarioId);
            await _historial.AgregarAsync(h, ct);
            await _uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class ReasignarCarteraHandler : IManejadorComando<ReasignarCartera, int>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IHistorialOficialRepositorio _historial;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;
    public ReasignarCarteraHandler(ICreditoRepositorio c, IHistorialOficialRepositorio h, IUnitOfWork u, IFechaOperativa f)
    { _creditos = c; _historial = h; _uow = u; _fecha = f; }

    public async Task<Resultado<int>> Handle(ReasignarCartera c, CancellationToken ct)
    {
        if (c.OficialOrigenId == c.OficialDestinoId) return DomainError.BusinessRule("El oficial no cambia.");
        if (string.IsNullOrWhiteSpace(c.UsuarioId)) return DomainError.Invalid("El usuario es obligatorio.");
        var activos = await _creditos.ListarActivosAsync(ct);
        var lote = activos.Where(x => x.OficialId == c.OficialOrigenId).ToList();
        foreach (var credito in lote)
        {
            ct.ThrowIfCancellationRequested();
            credito.CambiarOficial(c.OficialDestinoId, c.UsuarioId);
            _creditos.Actualizar(credito);
            await _historial.AgregarAsync(HistorialOficialCredito.Crear(
                credito.Id, c.OficialOrigenId, c.OficialDestinoId, _fecha.Hoy, c.Motivo, c.UsuarioId), ct);
        }
        await _uow.GuardarCambiosAsync(ct);
        return lote.Count;
    }
}

internal sealed class RegistrarVerificacionBuroHandler : IManejadorComando<RegistrarVerificacionBuro, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IVerificacionBuroRepositorio _buro;
    private readonly IUnitOfWork _uow;
    private readonly IFechaOperativa _fecha;
    public RegistrarVerificacionBuroHandler(ICreditoRepositorio c, IVerificacionBuroRepositorio b, IUnitOfWork u, IFechaOperativa f)
    { _creditos = c; _buro = b; _uow = u; _fecha = f; }

    public async Task<Resultado<Guid>> Handle(RegistrarVerificacionBuro c, CancellationToken ct)
    {
        var credito = await _creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        try
        {
            var v = VerificacionBuro.Registrar(c.CreditoId, c.Fuente, c.Score, _fecha.Hoy, c.RespuestaJson, c.ScoreMinimo);
            v.EstablecerCreadoPor(c.UsuarioId.Trim());
            await _buro.AgregarAsync(v, ct);
            await _uow.GuardarCambiosAsync(ct);
            return v.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
