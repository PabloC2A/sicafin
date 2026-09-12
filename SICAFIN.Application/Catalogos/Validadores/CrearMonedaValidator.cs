using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearMonedaValidator : AbstractValidator<CrearMoneda>
{
    public CrearMonedaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de la moneda es obligatorio.")
            .Length(3).WithMessage("El código de moneda ISO debe tener 3 caracteres.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la moneda es obligatorio.")
            .MaximumLength(50).WithMessage("El nombre no puede superar 50 caracteres.");

        RuleFor(x => x.Decimales)
            .InclusiveBetween(0, 4).WithMessage("Los decimales deben estar entre 0 y 4.");

        RuleFor(x => x.Multiplo)
            .GreaterThan(0).WithMessage("El múltiplo debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
