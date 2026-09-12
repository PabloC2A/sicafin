using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class RegistrarEjecucionProcesoValidator : AbstractValidator<RegistrarEjecucionProceso>
{
    public RegistrarEjecucionProcesoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProcesoId)
            .NotEmpty().WithMessage("El proceso es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra la ejecución es obligatorio.");
    }
}
