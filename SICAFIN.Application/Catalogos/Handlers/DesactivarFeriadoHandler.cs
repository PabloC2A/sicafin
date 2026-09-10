using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarFeriadoHandler
    : IManejadorComando<DesactivarFeriado, Guid>
{
    private readonly IFeriadoRepositorio _feriados;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarFeriadoHandler(IFeriadoRepositorio feriados, IUnitOfWork unitOfWork)
    {
        _feriados = feriados;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarFeriado comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var feriado = await _feriados.ObtenerPorIdAsync(comando.FeriadoId, ct);
        if (feriado is null)
            return DomainError.NotFound("Feriado", comando.FeriadoId);

        feriado.Desactivar();
        feriado.EstablecerModificadoPor(comando.UsuarioId.Trim());
        _feriados.Actualizar(feriado);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return feriado.Id;
    }
}
