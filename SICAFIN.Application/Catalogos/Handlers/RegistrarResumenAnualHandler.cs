using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class RegistrarResumenAnualHandler
    : IManejadorComando<RegistrarResumenAnual, Guid>
{
    private readonly IResumenAnualRepositorio _resumenes;
    private readonly IMonedaRepositorio _monedas;
    private readonly IUnitOfWork _unitOfWork;

    public RegistrarResumenAnualHandler(
        IResumenAnualRepositorio resumenes,
        IMonedaRepositorio monedas,
        IUnitOfWork unitOfWork)
    {
        _resumenes = resumenes;
        _monedas = monedas;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarResumenAnual comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var moneda = await _monedas.ObtenerPorCodigoAsync(comando.MonedaCodigo.Trim(), ct);
        if (moneda is null || !moneda.Activa)
            return DomainError.BusinessRule($"La moneda '{comando.MonedaCodigo}' no está habilitada.");

        var existente = await _resumenes.ObtenerAsync(
            comando.Anio, comando.CuentaCodigo.Trim(), comando.OficinaCodigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el resumen {comando.Anio} de la cuenta '{comando.CuentaCodigo}'.");

        try
        {
            var resumen = ResumenAnual.Crear(
                comando.Anio, comando.CuentaCodigo, comando.OficinaCodigo,
                comando.MonedaCodigo, comando.Debe, comando.Haber);
            resumen.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _resumenes.AgregarAsync(resumen, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return resumen.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
