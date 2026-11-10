using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ActualizarRetencionProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IGrupoImpuestoRepositorio grupos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarRetencionProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarRetencionProductoAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        var grupo = await RetencionDelProducto.ResolverAsync(grupos, comando.RetieneImpuesto, comando.GrupoImpuestoId, ct);
        if (!grupo.EsExitoso)
            return Resultado<Guid>.Fallido(grupo.Errores);

        try
        {
            producto.ConfigurarRetencion(comando.RetieneImpuesto, grupo.Valor);
            producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
            productos.Actualizar(producto);
            await unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
