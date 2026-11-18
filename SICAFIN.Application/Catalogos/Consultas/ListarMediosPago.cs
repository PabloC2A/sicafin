using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;

namespace SICAFIN.Application.Catalogos.Consultas;

[AccesoAutenticado]
public sealed record ListarMediosPago(bool SoloActivos = false) : IConsulta<IReadOnlyList<Dtos.MedioPagoDto>>;
