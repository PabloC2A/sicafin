using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearFondoHandler(
    IFondoRepositorio fondos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearFondo, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearFondo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await fondos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el fondo '{comando.Nombre}'.");

        try
        {
            var fondo = Fondo.Crear(comando.Nombre, comando.Descripcion);
            fondo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await fondos.AgregarAsync(fondo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return fondo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
