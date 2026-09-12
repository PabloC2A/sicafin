using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class DesactivarCargoValidator : AbstractValidator<DesactivarCargo>
{
    public DesactivarCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoId)
            .NotEmpty().WithMessage("El cargo es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que desactiva es obligatorio.");
    }
}
