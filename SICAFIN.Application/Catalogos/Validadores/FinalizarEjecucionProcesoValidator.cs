using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class FinalizarEjecucionProcesoValidator : AbstractValidator<FinalizarEjecucionProceso>
{
    public FinalizarEjecucionProcesoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.EjecucionId)
            .NotEmpty().WithMessage("La ejecución es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que finaliza la ejecución es obligatorio.");
    }
}
