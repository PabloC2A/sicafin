using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Personal.Handlers;

internal sealed class ListarPersonalHandler(IPersonalRepositorio personal)
    : IManejadorConsulta<ListarPersonal, IReadOnlyList<Dtos.PersonalDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.PersonalDto>>> Handle(
        ListarPersonal consulta, CancellationToken ct)
    {
        var items = await personal.ListarAsync(consulta.SoloActivos, consulta.SoloOficiales, ct);
        return items.Select(PersonalMapper.ADto).ToList().AsReadOnly();
    }
}
