using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Consultas;

public sealed record ListarServiciosExternos(bool SoloHabilitados = false) : IConsulta<IReadOnlyList<Dtos.ServicioExternoDto>>;
