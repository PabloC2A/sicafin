using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class ActualizarProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IGrupoImpuestoRepositorio grupos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarProductoAhorro comando, CancellationToken ct)
    {
        var producto = await productos.ObtenerPorIdAsync(comando.ProductoId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", comando.ProductoId);

        if (comando.Nombre is not null
            && await productos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct) is { } mismoNombre
            && mismoNombre.Id != producto.Id)
            return DomainError.Conflict($"Ya existe un producto de ahorro '{comando.Nombre.Trim()}'.");

        if (comando.NombreCorto is not null
            && await productos.ObtenerPorNombreCortoAsync(comando.NombreCorto, ct) is { } mismoCorto
            && mismoCorto.Id != producto.Id)
            return DomainError.Conflict(
                $"Ya existe un producto de ahorro con el nombre corto '{comando.NombreCorto.Trim()}'.");

        Guid? grupoRetencion = null;
        if (comando.RetieneImpuesto is { } retiene)
        {
            var grupo = await RetencionDelProducto.ResolverAsync(grupos, retiene, null, ct);
            if (!grupo.EsExitoso)
                return Resultado<Guid>.Fallido(grupo.Errores);
            grupoRetencion = grupo.Valor;
        }

        try
        {
            producto.Actualizar(
                comando.Nombre ?? producto.Nombre,
                comando.NombreCorto ?? producto.NombreCorto,
                comando.EliminarDescripcion ? null : comando.Descripcion ?? producto.Descripcion,
                comando.TasaInteresAnual ?? producto.TasaInteresAnual,
                TerminosAhorroMapper.Aplicar(producto.Terminos, comando.Terminos, comando.SaldoMinimoApertura),
                TerminosAhorroMapper.Aplicar(producto.Inactividad, comando.Inactividad));
            if (comando.RetieneImpuesto is { } retieneImpuesto)
                producto.ConfigurarRetencion(retieneImpuesto, grupoRetencion);
            producto.EstablecerModificadoPor(comando.UsuarioId.Trim());
            productos.Actualizar(producto);
            await unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
