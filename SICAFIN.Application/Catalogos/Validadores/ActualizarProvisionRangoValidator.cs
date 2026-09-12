using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarProvisionRangoValidator : AbstractValidator<ActualizarProvisionRango>
{
    public ActualizarProvisionRangoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.RangoId)
            .NotEmpty().WithMessage("El rango es obligatorio.");

        RuleFor(x => x.ProvisionPorcentaje)
            .InclusiveBetween(0, 100).WithMessage("El porcentaje de provisión debe estar entre 0 y 100.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
