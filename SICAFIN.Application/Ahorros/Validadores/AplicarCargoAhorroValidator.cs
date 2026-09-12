using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

public sealed class AplicarCargoAhorroValidator : AbstractValidator<AplicarCargoAhorro>
{
    public AplicarCargoAhorroValidator()
    {
        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto del cargo debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
