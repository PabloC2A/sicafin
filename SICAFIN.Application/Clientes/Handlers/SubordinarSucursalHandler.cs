using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class SubordinarSucursalHandler(
    ISucursalRepositorio sucursales,
    IUnitOfWork unitOfWork)
    : IManejadorComando<SubordinarSucursal, Guid>
{
    public async Task<Resultado<Guid>> Handle(SubordinarSucursal comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var sucursal = await sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", comando.SucursalId);

        if (comando.PadreId.HasValue)
        {
            var padre = await sucursales.ObtenerPorIdAsync(comando.PadreId.Value, ct);
            if (padre is null)
                return DomainError.NotFound("Sucursal madre", comando.PadreId.Value);
            if (!padre.Activa)
                return DomainError.BusinessRule("La sucursal madre debe estar activa.");

            // Sin ciclos: ningún ancestro del padre puede ser la sucursal.
            var ancestro = padre.PadreId;
            for (var n = 0; n < 32 && ancestro.HasValue; n++)
            {
                if (ancestro.Value == sucursal.Id)
                    return DomainError.BusinessRule("La subordinación forma un ciclo en la jerarquía.");
                var nodo = await sucursales.ObtenerPorIdAsync(ancestro.Value, ct);
                ancestro = nodo?.PadreId;
            }
        }

        try
        {
            sucursal.SubordinarA(comando.PadreId);
            sucursal.EstablecerModificadoPor(comando.UsuarioId.Trim());
            sucursales.Actualizar(sucursal);
            await unitOfWork.GuardarCambiosAsync(ct);
            return sucursal.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
