using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Creditos.Consultas;

/// <summary>Resuelve el crédito de una solicitud sin depender del mensaje de un aviso.</summary>
[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ObtenerCreditoDeSolicitud(Guid SolicitudId) : IConsulta<Guid>;
