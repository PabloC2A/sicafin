using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Aportes.Consultas;

public sealed record FilaExcedenteDto(
    Guid CuentaId,
    string NumeroCuenta,
    Guid ClienteId,
    int Certificados,
    decimal ExcedentePorPagar,
    string Titular = "Titular no disponible");

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record ListarCuentasConExcedente : IConsulta<IReadOnlyList<FilaExcedenteDto>>;

public interface ICuentasConExcedenteConsulta
{
    Task<IReadOnlyList<FilaExcedenteDto>> ListarAsync(CancellationToken ct);
}
