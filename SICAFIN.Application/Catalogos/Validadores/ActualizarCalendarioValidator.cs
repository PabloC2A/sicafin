using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarCalendarioValidator : AbstractValidator<ActualizarCalendario>
{
    public ActualizarCalendarioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza el calendario es obligatorio.");
    }
}
