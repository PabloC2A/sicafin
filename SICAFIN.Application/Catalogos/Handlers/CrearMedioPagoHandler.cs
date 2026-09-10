using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearMedioPagoHandler
    : IManejadorComando<CrearMedioPago, Guid>
{
    private readonly IMedioPagoRepositorio _medios;
    private readonly IUnitOfWork _unitOfWork;

    public CrearMedioPagoHandler(IMedioPagoRepositorio medios, IUnitOfWork unitOfWork)
    {
        _medios = medios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearMedioPago comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await _medios.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un medio de pago '{comando.Nombre}'.");

        try
        {
            var medio = MedioPago.Crear(comando.Nombre, comando.EsEfectivo, comando.Orden, comando.Descripcion);
            medio.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _medios.AgregarAsync(medio, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return medio.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
