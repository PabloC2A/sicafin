using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

/// <summary>
/// Retira un garante de un crédito en solicitud (equiv. WITHDRAWN: conserva el rastro).
/// </summary>
[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record RetirarGarante(Guid CreditoId, int IndiceGarante, string UsuarioId) : IComando<Guid>;
