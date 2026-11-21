using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Application.Common.Autorizacion;

public interface IValidacionSesionActual
{
    long Version { get; }
    Task<bool> SigueVigenteAsync(long version, CancellationToken ct);
    AutorizacionDeEscritura? CapturarEscritura(long version);
}

public interface IConsultaSesionPersistida
{
    Task<bool> CoincideAsync(SesionDto sesion, CancellationToken ct);
}
