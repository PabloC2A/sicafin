using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Aportes.Consultas;

public sealed record FilaExcedenteDto(
    Guid CuentaId,
    string NumeroCuenta,
    Guid ClienteId,
    int Certificados,
    decimal ExcedentePorPagar,
    string Titular = "Titular no disponible");

[AccesoAutenticado]
public sealed record ListarCuentasConExcedente : IConsulta<IReadOnlyList<FilaExcedenteDto>>;
