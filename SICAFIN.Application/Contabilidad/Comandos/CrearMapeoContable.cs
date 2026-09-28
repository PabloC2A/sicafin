using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record CrearMapeoContable(
    Guid ProductoId,
    string Operacion,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo,
    string? Descripcion,
    string UsuarioId
) : IComando<Guid>;
