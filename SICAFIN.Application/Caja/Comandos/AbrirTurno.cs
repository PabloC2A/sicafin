using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Caja.Comandos;

[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record AbrirTurno(Guid CajaId, Guid PersonalId, decimal SaldoInicial, string UsuarioId) : IComando<Guid>;
