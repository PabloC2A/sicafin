using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class AbrirPeriodoHandler(
    IPeriodoRepositorio periodos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AbrirPeriodo, Guid>
{
    public async Task<Resultado<Guid>> Handle(AbrirPeriodo comando, CancellationToken ct)
    {
        var existente = await periodos.ObtenerAsync(comando.Anio, comando.Mes, ct);
        if (existente is not null)
        {
            if (existente.Abierto)
                return existente.Id;

            try
            {
                existente.Reabrir(comando.UsuarioId.Trim());
                existente.EstablecerModificadoPor(comando.UsuarioId.Trim());
                periodos.Actualizar(existente);
                await unitOfWork.GuardarCambiosAsync(ct);
                return existente.Id;
            }
            catch (DomainException ex)
            {
                return DomainError.BusinessRule(ex.Message);
            }
        }

        try
        {
            var periodo = PeriodoContable.Crear(comando.Anio, comando.Mes);
            periodo.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await periodos.AgregarAsync(periodo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return periodo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
