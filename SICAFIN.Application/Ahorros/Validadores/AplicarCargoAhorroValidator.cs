using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class AplicarCargoAhorroValidator : AbstractValidator<AplicarCargoAhorro>
{
    public AplicarCargoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
