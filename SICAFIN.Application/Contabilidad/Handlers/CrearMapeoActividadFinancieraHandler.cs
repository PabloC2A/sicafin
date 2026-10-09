using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CrearMapeoActividadFinancieraHandler(
    IMapeoActividadFinancieraRepositorio mapeos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearMapeoActividadFinanciera, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearMapeoActividadFinanciera comando, CancellationToken ct)
    {
        if (await ValidacionCuentaMapeo.ValidarAsync(
                cuentas, comando.CuentaCodigo, comando.Actividad.TiposPermitidos(), ct) is { } errorCuenta)
            return errorCuenta;

        if (await mapeos.ObtenerAsync(comando.Actividad, ct) is not null)
            return DomainError.Conflict(
                $"Ya existe una cuenta para la actividad '{comando.Actividad}'.");

        try
        {
            var mapeo = MapeoActividadFinanciera.Crear(comando.Actividad, comando.CuentaCodigo);
            mapeo.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await mapeos.AgregarAsync(mapeo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return mapeo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
