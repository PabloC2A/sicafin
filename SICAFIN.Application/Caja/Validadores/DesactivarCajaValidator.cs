using FluentValidation;
using SICAFIN.Application.Caja.Comandos;

namespace SICAFIN.Application.Caja.Validadores;

public sealed class DesactivarCajaValidator : AbstractValidator<DesactivarCaja>
{
    public DesactivarCajaValidator()
    {
        RuleFor(x => x.CajaId)
            .NotEmpty().WithMessage("La caja es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
