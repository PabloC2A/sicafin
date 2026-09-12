using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class DesactivarFeriadoValidator : AbstractValidator<DesactivarFeriado>
{
    public DesactivarFeriadoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.FeriadoId)
            .NotEmpty().WithMessage("El feriado es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que desactiva es obligatorio.");
    }
}
