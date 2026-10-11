using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Handlers;

internal sealed class CrearProductoAhorroHandler(
    IProductoAhorroRepositorio productos,
    IGrupoImpuestoRepositorio grupos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearProductoAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearProductoAhorro comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoProductoAhorro>(comando.Tipo, true);
        var contabilidad = string.IsNullOrWhiteSpace(comando.TipoContabilidad)
            ? TipoContabilidadAhorro.Caja
            : Enum.Parse<TipoContabilidadAhorro>(comando.TipoContabilidad, true);

        var existente = await productos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un producto de ahorro '{comando.Nombre}'.");

        var nombreCorto = comando.NombreCorto ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(nombreCorto)
            && await productos.ObtenerPorNombreCortoAsync(nombreCorto, ct) is not null)
            return DomainError.Conflict($"Ya existe un producto de ahorro con el nombre corto '{nombreCorto.Trim()}'.");

        var grupo = await RetencionDelProducto.ResolverAsync(grupos, comando.RetieneImpuesto, comando.GrupoImpuestoId, ct);
        if (!grupo.EsExitoso)
            return Resultado<Guid>.Fallido(grupo.Errores);

        try
        {
            var terminos = TerminosAhorroMapper.Aplicar(
                TerminosAhorro.PorDefecto, comando.Terminos, comando.SaldoMinimoApertura);
            var inactividad = TerminosAhorroMapper.Aplicar(InactividadAhorro.Ninguna, comando.Inactividad);

            var producto = ProductoAhorro.Crear(comando.Nombre, nombreCorto, tipo, comando.TasaInteresAnual,
                comando.PlazoMeses, comando.Descripcion, contabilidad, comando.RetieneImpuesto, grupo.Valor,
                terminos, inactividad);
            producto.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await productos.AgregarAsync(producto, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return producto.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
