using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class CambiarClaveValidator : AbstractValidator<CambiarClave>
{
    public CambiarClaveValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.");

        RuleFor(x => x.ClaveActualPlana)
            .NotEmpty().WithMessage("La clave actual es obligatoria.");

        RuleFor(x => x.ClaveNuevaPlana)
            .NotEmpty().WithMessage("La clave nueva es obligatoria.")
            .MinimumLength(6).WithMessage("La clave nueva debe tener al menos 6 caracteres.");
    }
}
