using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class CalificarMoraDiariaValidator : AbstractValidator<CalificarMoraDiaria>
{
    public CalificarMoraDiariaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que califica la mora es obligatorio.");
    }
}
