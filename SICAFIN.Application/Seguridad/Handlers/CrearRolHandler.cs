using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class CrearRolHandler
    : IManejadorComando<CrearRol, Guid>
{
    private readonly IRolRepositorio _roles;
    private readonly IUnitOfWork _unitOfWork;

    public CrearRolHandler(IRolRepositorio roles, IUnitOfWork unitOfWork)
    {
        _roles = roles;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearRol comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.EjecutadoPor))
            return DomainError.Invalid("El usuario que ejecuta es obligatorio.");

        var existente = await _roles.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el rol '{comando.Nombre}'.");

        try
        {
            var rol = Rol.Crear(comando.Nombre, comando.Permisos, comando.Descripcion);
            rol.EstablecerCreadoPor(comando.EjecutadoPor.Trim());

            await _roles.AgregarAsync(rol, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return rol.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
