using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class EliminarCierreContableHandler(
    ICierreContableRepositorio cierres,
    ISucursalRepositorio sucursales,
    IAuditoriaRepositorio auditoria,
    IFechaOperativa fecha,
    IUnitOfWork unitOfWork)
    : IManejadorComando<EliminarCierreContable, Guid>
{
    public async Task<Resultado<Guid>> Handle(EliminarCierreContable comando, CancellationToken ct)
    {
        var cierre = await cierres.ObtenerPorIdAsync(comando.CierreId, ct);
        if (cierre is null)
            return DomainError.NotFound("Cierre contable", comando.CierreId);

        // Fineract (deleteGLClosure): solo se puede eliminar el último cierre de la agencia.
        var ultimo = await cierres.UltimoCierreAsync(cierre.SucursalId, ct);
        if (ultimo is not null && ultimo.Id != cierre.Id)
            return DomainError.BusinessRule(
                $"Solo se puede eliminar el último cierre de la agencia ({ultimo.FechaCierre:yyyy-MM-dd}).");

        var sucursal = await sucursales.ObtenerPorIdAsync(cierre.SucursalId, ct);

        cierres.Eliminar(cierre);
        await auditoria.AgregarAsync(AuditoriaComando.Registrar(
            comando.UsuarioId.Trim(), "CierreContable.Eliminar", "CierreContable",
            fecha.Hoy, true, cierre.Id.ToString(), $"Fecha de cierre {cierre.FechaCierre:yyyy-MM-dd}",
            sucursal?.Codigo), ct);
        await unitOfWork.GuardarCambiosAsync(ct);
        return cierre.Id;
    }
}
