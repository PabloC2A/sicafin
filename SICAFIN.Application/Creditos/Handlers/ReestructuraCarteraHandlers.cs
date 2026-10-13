using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class SolicitarReestructuraHandler(
    ICreditoRepositorio creditos,
    ISolicitudReestructuraRepositorio solicitudes,
    INotificacionRepositorio buzon,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<SolicitarReestructura, Guid>
{
    public async Task<Resultado<Guid>> Handle(SolicitarReestructura c, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        if (credito.Estado != EstadoCredito.Activo) return DomainError.BusinessRule("Solo se reestructuran créditos activos.");

        try
        {
            var sol = SolicitudReestructura.Solicitar(c.CreditoId, c.Tipo, c.MesesExtra, c.MesesGracia,
                c.NuevaTasaAnual, c.Motivo, c.UsuarioId, fecha.Hoy, c.Desde, c.RecalcularInteres);
            sol.EstablecerCreadoPor(c.UsuarioId.Trim());
            await solicitudes.AgregarAsync(sol, ct);
            await buzon.AgregarAsync(Notificacion.CreditoPorAprobar(credito.SucursalId,
                credito.NumeroCredito, fecha.Hoy, referenciaId: sol.Id), ct);
            await uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class AprobarReestructuraHandler(
    ISolicitudReestructuraRepositorio solicitudes,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<AprobarReestructura, Guid>
{
    public async Task<Resultado<Guid>> Handle(AprobarReestructura c, CancellationToken ct)
    {
        var sol = await solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        try
        {
            sol.Aprobar(c.UsuarioId, fecha.Hoy);
            sol.EstablecerModificadoPor(c.UsuarioId.Trim());
            solicitudes.Actualizar(sol);
            await uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class RechazarReestructuraHandler(
    ISolicitudReestructuraRepositorio solicitudes,
    IUnitOfWork uow)
    : IManejadorComando<RechazarReestructura, Guid>
{
    public async Task<Resultado<Guid>> Handle(RechazarReestructura c, CancellationToken ct)
    {
        var sol = await solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        try
        {
            sol.Rechazar(c.Motivo, c.UsuarioId);
            solicitudes.Actualizar(sol);
            await uow.GuardarCambiosAsync(ct);
            return sol.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class AplicarReestructuraHandler(
    ICreditoRepositorio creditos,
    ISolicitudReestructuraRepositorio solicitudes,
    ICalendarioRepositorio calendario,
    IFeriadoRepositorio feriados,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<AplicarReestructura, Guid>
{
    public async Task<Resultado<Guid>> Handle(AplicarReestructura c, CancellationToken ct)
    {
        var sol = await solicitudes.ObtenerPorIdAsync(c.SolicitudId, ct);
        if (sol is null) return DomainError.NotFound("Solicitud", c.SolicitudId);
        var credito = await creditos.ObtenerPorIdAsync(sol.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", sol.CreditoId);

        try
        {
            Func<DateOnly, bool>? inhabil = null;
            var cal = await calendario.ObtenerUnicoAsync(ct);
            if (cal is not null && cal.TrasladaVencimiento)
            {
                var fers = await feriados.ListarAsync(true, ct);
                inhabil = f => cal.EsInhabil(f, fers);
            }

            credito.AplicarReestructura(sol, fecha.Hoy, inhabil);
            credito.EstablecerModificadoPor(c.UsuarioId.Trim());
            creditos.Actualizar(credito);
            sol.MarcarAplicada(c.UsuarioId.Trim());
            sol.EstablecerModificadoPor(c.UsuarioId.Trim());
            solicitudes.Actualizar(sol);
            await uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class EjecutarGaranteHandler(
    ICreditoRepositorio creditos,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    ICierreContableRepositorio cierres,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<EjecutarGarante, Guid>
{
    public async Task<Resultado<Guid>> Handle(EjecutarGarante c, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        var van = await Ventanilla.ResolverAsync(medios, turnos, c.MedioPagoId, c.TurnoId, c.UsuarioId, ct);
        if (!van.EsExitoso) return Resultado<Guid>.Fallido(van.Errores);
        var (medio, turno) = van.Valor;

        try
        {
            var ejecucion = credito.EjecutarGarante(c.IndiceGarante, c.Monto, c.UsuarioId, fecha.Hoy);
            credito.EstablecerModificadoPor(c.UsuarioId.Trim());
            creditos.Actualizar(credito);
            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, c.Monto, c.UsuarioId.Trim(),
                $"Ejecución garante {credito.NumeroCredito}", fechaValor: fecha.Hoy);
            if (turno is not null) turnos.Actualizar(turno);

            // El cobro se reparte como un pago: capital a cartera, interés, mora y cargos a su ingreso y el remanente a favor.
            var contexto = new ContabilizadorDeCartera.Contexto(asientos, cuentas, periodos, roles, cierres);
            var grupo = Guid.CreateVersion7();
            var ok = await ContabilizadorDeCartera.AsentarAsync(
                contexto, credito.SucursalId, credito.ProductoCreditoId, medio.Id,
                ContabilizadorDeCartera.Cobro(ejecucion.ACapital, ejecucion.AInteres, ejecucion.AMora, ejecucion.ACargo),
                $"Ejecución garante {credito.NumeroCredito}",
                c.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenEjecucionGarante, fecha.Hoy, ct,
                grupoTransaccionId: grupo);
            if (!ok.EsExitoso) return Resultado<Guid>.Fallido(ok.Errores);

            if (ejecucion.Sobrepago > 0)
            {
                var sobre = await ContabilizadorDeCartera.AsentarAsync(
                    contexto, credito.SucursalId, credito.ProductoCreditoId, medio.Id,
                    ContabilizadorDeCartera.Sobrepago(ejecucion.Sobrepago),
                    $"Valor a favor {credito.NumeroCredito}",
                    c.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenSobrepago, fecha.Hoy, ct,
                    grupoTransaccionId: grupo);
                if (!sobre.EsExitoso) return Resultado<Guid>.Fallido(sobre.Errores);
            }

            await uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class ReasignarOficialHandler(
    ICreditoRepositorio creditos,
    IHistorialOficialRepositorio historial,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<ReasignarOficial, Guid>
{
    public async Task<Resultado<Guid>> Handle(ReasignarOficial c, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        try
        {
            var anterior = credito.OficialId;
            credito.CambiarOficial(c.NuevoOficialId, c.UsuarioId);
            creditos.Actualizar(credito);
            var h = HistorialOficialCredito.Crear(credito.Id, anterior, c.NuevoOficialId, fecha.Hoy, c.Motivo, c.UsuarioId);
            await historial.AgregarAsync(h, ct);
            await uow.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}

internal sealed class ReasignarCarteraHandler(
    ICreditoRepositorio creditos,
    IHistorialOficialRepositorio historial,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<ReasignarCartera, int>
{
    public async Task<Resultado<int>> Handle(ReasignarCartera c, CancellationToken ct)
    {
        if (c.OficialOrigenId == c.OficialDestinoId) return DomainError.BusinessRule("El oficial no cambia.");
        var lote = await creditos.ListarActivosPorOficialAsync(c.OficialOrigenId, ct);
        foreach (var credito in lote)
        {
            ct.ThrowIfCancellationRequested();
            credito.CambiarOficial(c.OficialDestinoId, c.UsuarioId);
            creditos.Actualizar(credito);
            await historial.AgregarAsync(HistorialOficialCredito.Crear(
                credito.Id, c.OficialOrigenId, c.OficialDestinoId, fecha.Hoy, c.Motivo, c.UsuarioId), ct);
        }
        await uow.GuardarCambiosAsync(ct);
        return lote.Count;
    }
}

internal sealed class RegistrarVerificacionBuroHandler(
    ICreditoRepositorio creditos,
    IVerificacionBuroRepositorio buro,
    IUnitOfWork uow,
    IFechaOperativa fecha)
    : IManejadorComando<RegistrarVerificacionBuro, Guid>
{
    public async Task<Resultado<Guid>> Handle(RegistrarVerificacionBuro c, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(c.CreditoId, ct);
        if (credito is null) return DomainError.NotFound("Crédito", c.CreditoId);
        try
        {
            var v = VerificacionBuro.Registrar(c.CreditoId, c.Fuente, c.Score, fecha.Hoy, c.RespuestaJson, c.ScoreMinimo);
            v.EstablecerCreadoPor(c.UsuarioId.Trim());
            await buro.AgregarAsync(v, ct);
            await uow.GuardarCambiosAsync(ct);
            return v.Id;
        }
        catch (DomainException ex) { return DomainError.BusinessRule(ex.Message); }
    }
}
