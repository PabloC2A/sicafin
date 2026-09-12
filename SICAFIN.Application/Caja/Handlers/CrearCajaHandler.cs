using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class CrearCajaHandler(
    ICajaRepositorio cajas,
    ISucursalRepositorio sucursales,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearCaja, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearCaja comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        var sucursal = await sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", comando.SucursalId);
        if (!sucursal.Activa)
            return DomainError.BusinessRule("La sucursal no está activa.");

        var existente = await cajas.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe una caja '{comando.Nombre}'.");

        try
        {
            var caja = Domain.Caja.Caja.Crear(
                comando.Nombre, comando.SucursalId, comando.Descripcion,
                comando.VigenteDesde, comando.VigenteHasta);
            caja.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await cajas.AgregarAsync(caja, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return caja.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
