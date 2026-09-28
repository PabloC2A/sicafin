using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Caja.Consultas;

/// <summary>
/// Turno abierto por el usuario de la sesión (o <c>null</c> si no tiene uno).
/// Es el único turno con el que puede mover efectivo: la regla de ventanilla
/// rechaza el turno de otro cajero.
/// </summary>
[AccesoAutenticado]
public sealed record ObtenerTurnoDelOperador : IConsulta<Dtos.TurnoCajaDto?>;
