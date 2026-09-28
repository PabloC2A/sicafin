using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record AgregarGarante(
    Guid CreditoId,
    Guid ClienteGaranteId,
    decimal MontoGarantia,
    string UsuarioId) : IComando<Guid>;
