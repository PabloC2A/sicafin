using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Seguridad.Handlers;

internal sealed class AutenticarUsuarioHandler(
    IUsuarioRepositorio usuarios,
    IRolRepositorio roles,
    ICifradorClaves cifrador,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AutenticarUsuario, SesionDto>
{
    public async Task<Resultado<SesionDto>> Handle(AutenticarUsuario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.Codigo) || string.IsNullOrWhiteSpace(comando.ClavePlana))
            return DomainError.Invalid("Código y clave son obligatorios.");

        var codigo = comando.Codigo.Trim().ToLowerInvariant();
        for (int intento = 1; ; intento++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return await AutenticarAsync(codigo, comando.ClavePlana, ct);
            }
            catch (ConflictoConcurrenciaUsuarioException) when (intento < Usuario.MaxIntentosFallidos)
            {
                // La cuenta cambió durante la verificación. Se vuelve a leer antes de contar el intento o emitir sesión.
                unitOfWork.DescartarCambios();
            }
        }
    }

    private async Task<Resultado<SesionDto>> AutenticarAsync(string codigo, string clave, CancellationToken ct)
    {
        var usuario = await usuarios.ObtenerPorCodigoAsync(codigo, ct);

        // Respuesta genérica para no revelar si el código existe.
        if (usuario is null || !usuario.PuedeAcceder)
            return DomainError.Invalid("Credenciales inválidas.");

        // PBKDF2 es deliberadamente costoso. Ejecutarlo fuera del hilo de la interfaz
        // mantiene animaciones y estado ocupado fluidos sin reducir su seguridad.
        var claveValida = await Task.Run(
            () => cifrador.Verificar(clave, usuario.HashClave, usuario.Salt), ct);

        if (!claveValida)
        {
            usuario.RegistrarFalloAcceso();
            usuario.EstablecerModificadoPor(usuario.Codigo);
            usuarios.Actualizar(usuario);
            await unitOfWork.GuardarCambiosAsync(ct);
            return DomainError.Invalid("Credenciales inválidas.");
        }

        var rol = await roles.ObtenerPorIdAsync(usuario.RolId, ct);
        if (rol is null || !rol.Activo)
            return DomainError.BusinessRule("El rol del usuario no está disponible.");

        usuario.RegistrarAccesoExitoso();
        usuario.EstablecerModificadoPor(usuario.Codigo);
        usuarios.Actualizar(usuario);
        await unitOfWork.GuardarCambiosAsync(ct);

        return new SesionDto(
            usuario.Id,
            usuario.Codigo,
            usuario.Nombres,
            rol.Id,
            rol.Nombre,
            [.. rol.Permisos],
            DateTime.UtcNow) { RevisionSeguridad = usuario.RevisionSeguridad };
    }
}
