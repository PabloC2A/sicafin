using FluentValidation;
using SICAFIN.Application.Notificaciones;

namespace SICAFIN.Application.Notificaciones.Validadores;

internal sealed class MarcarNotificacionLeidaValidator : AbstractValidator<MarcarNotificacionLeida>
{
    public MarcarNotificacionLeidaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.NotificacionId)
            .NotEmpty().WithMessage("La notificación es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.");
    }
}
