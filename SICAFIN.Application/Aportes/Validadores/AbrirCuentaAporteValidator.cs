using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;

namespace SICAFIN.Application.Aportes.Validadores;

public sealed class AbrirCuentaAporteValidator : AbstractValidator<AbrirCuentaAporte>
{
    public AbrirCuentaAporteValidator()
    {
        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.ProductoAporteId)
            .NotEmpty().WithMessage("El producto de aporte es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
