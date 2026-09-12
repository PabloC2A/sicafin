using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class RegistrarResumenAnualHandler(
    IResumenAnualRepositorio resumenes,
    IMonedaRepositorio monedas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RegistrarResumenAnual, Guid>
{
    public async Task<Resultado<Guid>> Handle(RegistrarResumenAnual comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var moneda = await monedas.ObtenerPorCodigoAsync(comando.MonedaCodigo.Trim(), ct);
        if (moneda is null || !moneda.Activa)
            return DomainError.BusinessRule($"La moneda '{comando.MonedaCodigo}' no está habilitada.");

        var existente = await resumenes.ObtenerAsync(
            comando.Anio, comando.CuentaCodigo.Trim(), comando.OficinaCodigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el resumen {comando.Anio} de la cuenta '{comando.CuentaCodigo}'.");

        try
        {
            var resumen = ResumenAnual.Crear(
                comando.Anio, comando.CuentaCodigo, comando.OficinaCodigo,
                comando.MonedaCodigo, comando.Debe, comando.Haber);
            resumen.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await resumenes.AgregarAsync(resumen, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return resumen.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
