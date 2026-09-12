using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class DesactivarCuentaContableValidator : AbstractValidator<DesactivarCuentaContable>
{
    public DesactivarCuentaContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de la cuenta contable es obligatorio.")
            .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El usuario que ejecuta la desactivación es obligatorio.");
    }
}
