using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class GuardarMapeosContablesProductoValidator : AbstractValidator<GuardarMapeosContablesProducto>
{
    public GuardarMapeosContablesProductoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de producto contable es obligatorio.")
            .Must(t => t is "Ahorro" or "Credito" or "Aporte")
            .WithMessage("El tipo de producto contable no es válido.");

        RuleFor(x => x.Cuentas)
            .NotEmpty().WithMessage("Debe especificar al menos una cuenta contable.");

        RuleForEach(x => x.Cuentas)
            .NotNull().WithMessage("El detalle del rol contable es obligatorio.")
            .ChildRules(item =>
            {
                item.RuleLevelCascadeMode = CascadeMode.Stop;
                item.RuleFor(c => c.Rol)
                    .NotEmpty().WithMessage("El rol contable es obligatorio.")
                    .MaximumLength(60).WithMessage("El rol contable no puede superar 60 caracteres.");
                item.RuleFor(c => c.CuentaCodigo)
                    .NotEmpty().WithMessage("El código de cuenta es obligatorio.")
                    .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");
            });

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.")
            .MaximumLength(100).WithMessage("El usuario no puede superar 100 caracteres.");
    }
}
