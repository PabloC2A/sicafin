using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearServicioExternoHandler
    : IManejadorComando<CrearServicioExterno, Guid>
{
    private readonly IServicioExternoRepositorio _servicios;
    private readonly IUnitOfWork _unitOfWork;

    public CrearServicioExternoHandler(IServicioExternoRepositorio servicios, IUnitOfWork unitOfWork)
    {
        _servicios = servicios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearServicioExterno comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (!Enum.TryParse<TipoServicioExterno>(comando.Tipo, true, out var tipo))
            return DomainError.Invalid($"Tipo '{comando.Tipo}' no válido (Almacenamiento, Mensajeria, Correo, Otro).");

        var existente = await _servicios.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el servicio '{comando.Nombre}'.");

        try
        {
            var servicio = ServicioExterno.Crear(comando.Nombre, tipo, comando.Endpoint, comando.Parametros);
            servicio.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _servicios.AgregarAsync(servicio, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return servicio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
