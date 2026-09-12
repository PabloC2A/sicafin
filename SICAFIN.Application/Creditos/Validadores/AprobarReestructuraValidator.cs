using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AprobarReestructuraValidator : AbstractValidator<AprobarReestructura>
{
    public AprobarReestructuraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.SolicitudId)
            .NotEmpty().WithMessage("La solicitud de reestructura es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que aprueba es obligatorio.");
    }
}
