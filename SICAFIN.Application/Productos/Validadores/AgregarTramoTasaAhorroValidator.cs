using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class AgregarTramoTasaAhorroValidator : AbstractValidator<AgregarTramoTasaAhorro>
{
    public AgregarTramoTasaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.Desde)
            .MontoNoNegativoMoneda("El saldo desde no puede ser negativo.");

        RuleFor(x => x.Tasa)
            .PorcentajeTasa(0, 100)
            .PrecisionScale(7, 3, ignoreTrailingZeros: false)
            .WithMessage("'Tasa' admite como máximo 3 decimales.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.");
    }
}
