using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Creditos.Consultas;

[RequierePermiso(Permisos.CreditosConsultar)]
public sealed record ObtenerCreditoPorNumero(string NumeroCredito) : IConsulta<CreditoDto>;
