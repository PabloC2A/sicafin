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
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que abre es obligatorio.");

        var existente = await periodos.ObtenerAsync(comando.Anio, comando.Mes, ct);
        if (existente is not null)
        {
            if (!existente.Abierto)
                return DomainError.BusinessRule(
                    $"El período {comando.Anio}-{comando.Mes:D2} está cerrado y no puede reabrirse.");

            return existente.Id;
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
