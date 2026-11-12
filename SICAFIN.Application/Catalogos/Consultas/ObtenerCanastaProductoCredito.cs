using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Catalogos.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Consultas;

/// <summary>Asociación actual de un producto; null indica que todavía no tiene canasta.</summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record ObtenerCanastaProductoCredito(Guid ProductoId) : IConsulta<CanastaMoraDto?>;
