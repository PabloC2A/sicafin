using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class RegistrarVerificacionBuroValidator : AbstractValidator<RegistrarVerificacionBuro>
{
    public RegistrarVerificacionBuroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Fuente)
            .NotEmpty().WithMessage("La fuente de verificación es obligatoria.")
            .MaximumLength(50).WithMessage("La fuente no puede superar 50 caracteres.");

        RuleFor(x => x.ScoreMinimo)
            .GreaterThanOrEqualTo(0).WithMessage("El puntaje mínimo no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra la verificación es obligatorio.");
    }
}
