using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Aportes.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record AbrirCuentaAporte(Guid ClienteId, Guid ProductoAporteId, string UsuarioId) : IComando<Guid>;
