using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearMonedaHandler(IMonedaRepositorio monedas, IUnitOfWork unitOfWork)
    : IManejadorComando<CrearMoneda, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearMoneda comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await monedas.ObtenerPorCodigoAsync(comando.Codigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe la moneda '{comando.Codigo}'.");

        try
        {
            var moneda = Moneda.Crear(comando.Codigo, comando.Nombre, comando.Decimales, comando.Multiplo);
            moneda.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await monedas.AgregarAsync(moneda, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return moneda.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
