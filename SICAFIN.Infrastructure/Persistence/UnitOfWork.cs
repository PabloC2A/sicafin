using MediatR;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Caja;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Creditos;
using SICAFIN.Application.Seguridad;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Infrastructure.Persistence;

internal sealed class UnitOfWork(
    SicafinDbContext context, IMediator mediator, ContextoAutorizacionDeEscritura? autorizaciones = null) : IUnitOfWork
{
    public async Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
    {
        int resultado;
        try
        {
            var autorizacion = autorizaciones?.Actual;
            resultado = autorizacion is not null && HayMutacionesDeNegocio()
                ? await GuardarConSesionVigenteAsync(autorizacion, cancellationToken)
                : await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is Credito))
        {
            throw new ConflictoConcurrenciaCreditoException(ex);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is TurnoCaja))
        {
            throw new ConflictoConcurrenciaTurnoException(ex);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is Usuario))
        {
            throw new ConflictoConcurrenciaUsuarioException(ex);
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(entrada => entrada.Entity is CuentaAhorro))
        {
            throw new ConflictoConcurrenciaAhorroException(ex);
        }
        await PublicarEventosAsync(cancellationToken);
        return resultado;
    }

    public void DescartarCambios() => context.ChangeTracker.Clear();

    private bool HayMutacionesDeNegocio() => context.ChangeTracker.Entries().Any(entrada =>
        entrada.Entity is not AuditoriaComando && entrada.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

    private async Task<int> GuardarConSesionVigenteAsync(AutorizacionDeEscritura autorizacion, CancellationToken ct)
    {
        if (!autorizacion.SigueVigente()) throw new SesionRevocadaAntesDeGuardarException();

        // La API puede abarcar el comando, la auditoría y su recibo en una transacción externa.
        if (context.Database.CurrentTransaction is not null)
            return await GuardarDentroDeTransaccionAsync(autorizacion, ct);

        // SQLite abre aquí la transacción de escritura antes de leer la revisión persistida.
        await using var transaccion = await context.Database.BeginTransactionAsync(ct);
        var resultado = await GuardarDentroDeTransaccionAsync(autorizacion, ct);
        if (!autorizacion.Confirmar(transaccion.Commit))
            throw new SesionRevocadaAntesDeGuardarException();
        return resultado;
    }

    private async Task<int> GuardarDentroDeTransaccionAsync(AutorizacionDeEscritura autorizacion, CancellationToken ct)
    {
        var consulta = new ConsultaSesionPersistida(context);
        if (!await consulta.CoincideAsync(autorizacion.Sesion, ct))
        {
            autorizacion.Revocar();
            throw new SesionRevocadaAntesDeGuardarException();
        }

        await ComprobarOperadoresDeCajaAsync(ct);
        var resultado = await context.SaveChangesAsync(ct);
        ct.ThrowIfCancellationRequested();
        return resultado;
    }

    private async Task ComprobarOperadoresDeCajaAsync(CancellationToken ct)
    {
        // Coordina aperturas de caja y bajas o cambios de rol bajo el mismo bloqueo de escritura.
        foreach (var entrada in context.ChangeTracker.Entries<Usuario>().Where(e => e.State == EntityState.Modified))
        {
            var actividad = entrada.Property(u => u.Activo);
            var rol = entrada.Property(u => u.RolId);
            if (!actividad.IsModified && !rol.IsModified) continue;

            var usuario = entrada.Entity;
            if (usuario.Activo && await PuedeOperarCajaAsync(usuario.RolId, ct)) continue;
            if (await new TurnoCajaRepositorio(context).TieneTurnoAbiertoAsync(usuario.Codigo, ct))
                throw new DomainException("El operador debe cerrar su turno de caja antes de cambiar sus permisos de operación.");
        }

        foreach (var entrada in context.ChangeTracker.Entries<TurnoCaja>().Where(e => e.State == EntityState.Added && e.Entity.EstaAbierto))
        {
            var turno = entrada.Entity;
            var codigo = turno.OperadorUsuario.ToLowerInvariant();
            var operador = await context.Usuarios.AsNoTracking()
                .Where(u => u.Codigo == codigo && u.Activo && !u.Bloqueado)
                .Select(u => (Guid?)u.RolId)
                .SingleOrDefaultAsync(ct);
            if (operador is not { } rolId || !await PuedeOperarCajaAsync(rolId, ct))
                throw new DomainException("La cuenta del operador no tiene acceso vigente para abrir el turno de caja.");

            // Las comprobaciones del comando pueden haber ocurrido antes de otra apertura.
            var abiertos = context.TurnosCaja.AsNoTracking().Where(t => t.Estado == EstadoTurno.Abierto);
            if (await abiertos.AnyAsync(t => t.CajaId == turno.CajaId, ct))
                throw new DomainException("La caja ya tiene un turno abierto. Actualice la pantalla antes de intentar otra apertura.");
            if (await new TurnoCajaRepositorio(context).TieneTurnoAbiertoAsync(codigo, ct))
                throw new DomainException("El operador ya tiene un turno abierto. Use su turno actual o ciérrelo antes de abrir otro.");
        }
    }

    private async Task<bool> PuedeOperarCajaAsync(Guid rolId, CancellationToken ct)
    {
        var rol = await context.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == rolId, ct);
        return rol?.TienePermiso(Permisos.AhorrosOperar) == true;
    }

    private async Task PublicarEventosAsync(CancellationToken ct)
    {
        var agregados = context.ChangeTracker
            .Entries<AgregadoRaiz>()
            .Select(e => e.Entity)
            .Where(a => a.Eventos.Count > 0)
            .ToList();

        foreach (var agregado in agregados)
        {
            foreach (var evento in agregado.Eventos)
                await mediator.Publish(NotificacionesDominio.ParaEvento(evento), ct);

            agregado.LimpiarEventos();
        }
    }
}
