using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Personal.Consultas;

[AccesoAutenticado]
public sealed record ListarPersonal(bool SoloActivos = false, bool SoloOficiales = false)
    : IConsulta<IReadOnlyList<Dtos.PersonalDto>>;
