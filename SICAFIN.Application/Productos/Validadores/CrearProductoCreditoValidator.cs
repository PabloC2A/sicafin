using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class CrearProductoCreditoValidator : AbstractValidator<CrearProductoCredito>
{
    public CrearProductoCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del producto de crédito es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.TasaInteresAnual)
            .PorcentajeTasa(0.01m, 100);

        RuleFor(x => x.MontoMinimo)
            .MontoPositivoMoneda();

        RuleFor(x => x.MontoMaximo)
            .MontoPositivoMoneda()
            .GreaterThanOrEqualTo(x => x.MontoMinimo)
            .WithMessage("El monto máximo debe ser mayor o igual al monto mínimo.");

        RuleFor(x => x.PlazoMaximoMeses)
            .GreaterThan(0).WithMessage("El plazo máximo en meses debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
