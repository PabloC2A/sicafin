using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearFondoHandler
    : IManejadorComando<CrearFondo, Guid>
{
    private readonly IFondoRepositorio _fondos;
    private readonly IUnitOfWork _unitOfWork;

    public CrearFondoHandler(IFondoRepositorio fondos, IUnitOfWork unitOfWork)
    {
        _fondos = fondos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearFondo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await _fondos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el fondo '{comando.Nombre}'.");

        try
        {
            var fondo = Fondo.Crear(comando.Nombre, comando.Descripcion);
            fondo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _fondos.AgregarAsync(fondo, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return fondo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
