using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Personal.Handlers;

internal sealed class ListarPersonalHandler
    : IManejadorConsulta<ListarPersonal, IReadOnlyList<Dtos.PersonalDto>>
{
    private readonly IPersonalRepositorio _personal;

    public ListarPersonalHandler(IPersonalRepositorio personal)
    {
        _personal = personal;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.PersonalDto>>> Handle(
        ListarPersonal consulta, CancellationToken ct)
    {
        var items = await _personal.ListarAsync(consulta.SoloActivos, consulta.SoloOficiales, ct);
        return items.Select(PersonalMapper.ADto).ToList().AsReadOnly();
    }
}
