using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Dtos;

namespace SICAFIN.Application.Creditos.Consultas;

public sealed record ObtenerGestionCartera(
    Guid CreditoId
) : IConsulta<GestionCarteraDto>;
