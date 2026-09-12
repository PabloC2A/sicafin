using FluentValidation;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class ActualizarProductoCreditoValidator : AbstractValidator<ActualizarProductoCredito>
{
    public ActualizarProductoCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.TasaInteresAnual)
            .GreaterThanOrEqualTo(0).WithMessage("La tasa de interés anual no puede ser negativa.");

        RuleFor(x => x.MontoMinimo)
            .GreaterThan(0).WithMessage("El monto mínimo debe ser mayor a cero.");

        RuleFor(x => x.MontoMaximo)
            .GreaterThanOrEqualTo(x => x.MontoMinimo)
            .WithMessage("El monto máximo debe ser mayor o igual al monto mínimo.");

        RuleFor(x => x.PlazoMaximoMeses)
            .GreaterThan(0).WithMessage("El plazo máximo en meses debe ser mayor a cero.");

        RuleFor(x => x.TasaMoraAnual)
            .GreaterThanOrEqualTo(0).WithMessage("La tasa de mora anual no puede ser negativa.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
