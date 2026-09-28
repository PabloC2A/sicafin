using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Productos.Comandos;

[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ActualizarValorAporte(Guid ProductoId, decimal NuevoValor, string UsuarioId) : IComando<Guid>;
