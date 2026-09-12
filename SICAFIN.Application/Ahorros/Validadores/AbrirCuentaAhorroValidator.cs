using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

public sealed class AbrirCuentaAhorroValidator : AbstractValidator<AbrirCuentaAhorro>
{
    public AbrirCuentaAhorroValidator()
    {
        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.ProductoAhorroId)
            .NotEmpty().WithMessage("El producto de ahorro es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
