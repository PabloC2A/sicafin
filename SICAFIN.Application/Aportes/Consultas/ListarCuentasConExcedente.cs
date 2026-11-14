using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Consultas;

public sealed record FilaExcedenteDto(
    Guid CuentaId,
    string NumeroCuenta,
    Guid ClienteId,
    int Certificados,
    decimal ExcedentePorPagar,
    string Titular = "Titular no disponible");

public sealed record ListarCuentasConExcedente : IConsulta<IReadOnlyList<FilaExcedenteDto>>;
