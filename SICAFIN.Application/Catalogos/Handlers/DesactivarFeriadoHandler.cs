using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarFeriadoHandler(IFeriadoRepositorio feriados, IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarFeriado, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarFeriado comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var feriado = await feriados.ObtenerPorIdAsync(comando.FeriadoId, ct);
        if (feriado is null)
            return DomainError.NotFound("Feriado", comando.FeriadoId);

        feriado.Desactivar();
        feriado.EstablecerModificadoPor(comando.UsuarioId.Trim());
        feriados.Actualizar(feriado);
        await unitOfWork.GuardarCambiosAsync(ct);
        return feriado.Id;
    }
}
