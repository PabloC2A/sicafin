using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Ahorros.Dtos;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Consultas;

/// <summary>
/// La bandeja de las solicitudes de cuenta de ahorro que esperan una decisión o una activación: sin
/// <paramref name="Estado"/> trae las pendientes de aprobación y las aprobadas, las más antiguas primero.
/// </summary>
[RequierePermiso(Permisos.AhorrosConsultar)]
public sealed record ListarSolicitudesCuentaAhorro(string? Estado = null)
    : IConsulta<IReadOnlyList<CuentaAhorroDto>>;
