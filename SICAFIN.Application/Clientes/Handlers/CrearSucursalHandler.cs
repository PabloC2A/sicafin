using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class CrearSucursalHandler(
    ISucursalRepositorio sucursales,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearSucursal, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearSucursal comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que crea es obligatorio.");

        var existente = await sucursales.ObtenerPorCodigoAsync(comando.Codigo, ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe una sucursal con el código '{comando.Codigo}'.");

        Direccion? direccion = null;
        if (!string.IsNullOrWhiteSpace(comando.Calle) && !string.IsNullOrWhiteSpace(comando.Ciudad))
            direccion = new Direccion(comando.Calle, comando.NumeroCalle, comando.Ciudad, comando.Provincia ?? "No especificada");

        if (comando.PadreId.HasValue)
        {
            var padre = await sucursales.ObtenerPorIdAsync(comando.PadreId.Value, ct);
            if (padre is null)
                return DomainError.NotFound("Sucursal madre", comando.PadreId.Value);
            if (!padre.Activa)
                return DomainError.BusinessRule("La sucursal madre debe estar activa.");
        }

        try
        {
            var sucursal = Sucursal.Crear(comando.Nombre, comando.Codigo, direccion, comando.PadreId);
            sucursal.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await sucursales.AgregarAsync(sucursal, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return sucursal.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
