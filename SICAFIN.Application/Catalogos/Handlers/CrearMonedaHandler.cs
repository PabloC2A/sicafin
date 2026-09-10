using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearMonedaHandler
    : IManejadorComando<CrearMoneda, Guid>
{
    private readonly IMonedaRepositorio _monedas;
    private readonly IUnitOfWork _unitOfWork;

    public CrearMonedaHandler(IMonedaRepositorio monedas, IUnitOfWork unitOfWork)
    {
        _monedas = monedas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearMoneda comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await _monedas.ObtenerPorCodigoAsync(comando.Codigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe la moneda '{comando.Codigo}'.");

        try
        {
            var moneda = Moneda.Crear(comando.Codigo, comando.Nombre, comando.Decimales, comando.Multiplo);
            moneda.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _monedas.AgregarAsync(moneda, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return moneda.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
