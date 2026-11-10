using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class GenerarProvisionDiariaValidator : AbstractValidator<GenerarProvisionDiaria>
{
    public GenerarProvisionDiariaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que genera la provisión es obligatorio.");
    }
}
