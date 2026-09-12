using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearRangoMoraHandler(
    IRangoMoraRepositorio rangos,
    ICanastaMoraRepositorio canastas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearRangoMora, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearRangoMora comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var canasta = await canastas.ObtenerPorIdAsync(comando.CanastaId, ct);
        if (canasta is null)
            return DomainError.NotFound("Canasta de mora", comando.CanastaId);

        var existente = await rangos.ObtenerPorCodigoAsync(comando.Codigo.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el rango '{comando.Codigo}'.");

        if (comando.DiasDesde.HasValue && comando.DiasHasta.HasValue)
        {
            var hermanos = await rangos.ListarPorCanastaAsync(comando.CanastaId, ct);
            foreach (var h in hermanos)
            {
                if (!h.DiasDesde.HasValue || !h.DiasHasta.HasValue)
                    continue;
                if (comando.DiasDesde.Value <= h.DiasHasta.Value && h.DiasDesde.Value <= comando.DiasHasta.Value)
                    return DomainError.BusinessRule($"El rango se traslapa con '{h.Codigo}' de la misma canasta.");
            }
        }

        try
        {
            var rango = RangoMora.Crear(
                comando.Codigo, comando.Nombre, comando.DiasDesde, comando.DiasHasta,
                comando.ProvisionPorcentaje, comando.CanastaId);
            rango.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await rangos.AgregarAsync(rango, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return rango.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
