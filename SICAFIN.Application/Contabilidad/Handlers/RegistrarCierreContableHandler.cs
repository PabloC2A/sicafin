using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class RegistrarCierreContableHandler(
    ICierreContableRepositorio cierres,
    ISucursalRepositorio sucursales,
    IAuditoriaRepositorio auditoria,
    IFechaOperativa fecha,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RegistrarCierreContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(RegistrarCierreContable comando, CancellationToken ct)
    {
        var sucursal = await sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Agencia", comando.SucursalId);

        // Fineract (createGLClosure): un cierre con fecha futura bloquearía operaciones que aún no ocurren.
        if (comando.FechaCierre > fecha.Hoy)
            return DomainError.BusinessRule(
                $"La fecha de cierre no puede ser futura (hoy es {fecha.Hoy:yyyy-MM-dd}).");

        try
        {
            var ultimo = await cierres.UltimoCierreAsync(comando.SucursalId, ct);
            if (ultimo is not null && comando.FechaCierre <= ultimo.FechaCierre)
                return DomainError.BusinessRule(
                    $"La fecha de cierre debe ser posterior al último cierre ({ultimo.FechaCierre:yyyy-MM-dd}).");

            var cierre = CierreContable.Crear(
                comando.SucursalId, comando.FechaCierre, comando.UsuarioId, comando.Comentario);
            cierre.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await cierres.AgregarAsync(cierre, ct);
            await auditoria.AgregarAsync(AuditoriaComando.Registrar(
                comando.UsuarioId.Trim(), "CierreContable.Registrar", "CierreContable",
                fecha.Hoy, true, cierre.Id.ToString(), null, sucursal.Codigo), ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cierre.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
