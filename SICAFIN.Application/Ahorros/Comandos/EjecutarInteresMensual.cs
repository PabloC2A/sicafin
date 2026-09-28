using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record EjecutarInteresMensual(int Dias, string UsuarioId) : IComando<int>;
