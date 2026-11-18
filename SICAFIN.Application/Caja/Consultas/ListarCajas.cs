using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Caja.Consultas;

[AccesoAutenticado]
public sealed record ListarCajas(bool SoloActivas = false) : IConsulta<IReadOnlyList<Dtos.CajaDto>>;
