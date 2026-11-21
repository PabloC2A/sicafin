using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class CrearRolHandler(
    IRolRepositorio roles,
    IUnitOfWork unitOfWork,
    IUsuarioActual actor)
    : IManejadorComando<CrearRol, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearRol comando, CancellationToken ct)
    {
        var existente = await roles.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el rol '{comando.Nombre}'.");

        try
        {
            var rol = Rol.Crear(comando.Nombre, comando.Permisos, comando.Descripcion);
            if (!PoliticaDelegacionRoles.Abarca(actor, rol))
                return DomainError.Forbidden("El rol contiene permisos que usted no puede delegar.");
            rol.EstablecerCreadoPor(comando.EjecutadoPor.Trim());

            await roles.AgregarAsync(rol, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return rol.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
