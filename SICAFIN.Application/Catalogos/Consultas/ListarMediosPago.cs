using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarMediosPago(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.MedioPagoDto>>;
