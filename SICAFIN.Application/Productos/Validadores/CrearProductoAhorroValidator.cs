using FluentValidation;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class CrearProductoAhorroValidator : AbstractValidator<CrearProductoAhorro>
{
    public CrearProductoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del producto de ahorro es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de producto de ahorro es obligatorio.");

        RuleFor(x => x.TasaInteresAnual)
            .GreaterThanOrEqualTo(0).WithMessage("La tasa de interés anual no puede ser negativa.");

        RuleFor(x => x.SaldoMinimoApertura)
            .GreaterThanOrEqualTo(0).WithMessage("El saldo mínimo de apertura no puede ser negativo.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
