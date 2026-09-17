using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ReactivarFeriadoValidator : AbstractValidator<ReactivarFeriado>
{
    public ReactivarFeriadoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.FeriadoId)
            .NotEmpty().WithMessage("El feriado es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que reactiva es obligatorio.");
    }
}
