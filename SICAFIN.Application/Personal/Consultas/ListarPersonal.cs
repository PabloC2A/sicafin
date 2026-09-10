using SICAFIN.Application.Common;

namespace SICAFIN.Application.Personal.Consultas;

public sealed record ListarPersonal(bool SoloActivos = false, bool SoloOficiales = false)
    : IConsulta<IReadOnlyList<Dtos.PersonalDto>>;
