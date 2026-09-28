using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Aportes.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record ComprarCertificados(
    Guid CuentaId,
    int Certificados,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null,
    string? Referencia = null,
    string? Banco = null) : IComando<Guid>;
