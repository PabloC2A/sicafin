using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record GenerarProvisionMensual(int Anio, int Mes, string UsuarioId) : IComando<int>;
