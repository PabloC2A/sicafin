using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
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
            .PorcentajeTasa(0, 100);

        RuleFor(x => x.MontoMinimo)
            .MontoPositivoMoneda();

        RuleFor(x => x.MontoMaximo)
            .MontoPositivoMoneda()
            .GreaterThanOrEqualTo(x => x.MontoMinimo)
            .WithMessage("El monto máximo debe ser mayor o igual al monto mínimo.");

        RuleFor(x => x.PlazoMaximoMeses)
            .GreaterThan(0).WithMessage("El plazo máximo en meses debe ser mayor a cero.");

        RuleFor(x => x.TasaMoraAnual)
            .PorcentajeTasa(0, 100);

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
