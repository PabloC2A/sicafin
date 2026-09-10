using SICAFIN.Application.Common;

namespace SICAFIN.Application.Aportes.Comandos;

public sealed record ComprarCertificados(
    Guid CuentaId,
    int Certificados,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
