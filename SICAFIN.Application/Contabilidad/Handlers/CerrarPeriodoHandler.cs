using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class CerrarPeriodoHandler(
    IPeriodoRepositorio periodos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CerrarPeriodo, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarPeriodo comando, CancellationToken ct)
    {
        var periodo = await periodos.ObtenerAsync(comando.Anio, comando.Mes, ct);
        if (periodo is null)
            return DomainError.NotFound("Periodo", $"{comando.Anio}-{comando.Mes:D2}");

        try
        {
            periodo.Cerrar(comando.UsuarioId);
            periodo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            periodos.Actualizar(periodo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return periodo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
