using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class ActualizarCuentaContableValidator : AbstractValidator<ActualizarCuentaContable>
{
    public ActualizarCuentaContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de la cuenta contable es obligatorio.")
            .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");

        // Fineract (anyOfNotNull): un cambio sin ningún dato no tiene sentido.
        RuleFor(x => x)
            .Must(x => x.Nombre is not null || x.Descripcion is not null || x.PermiteAsientoManual is not null)
            .WithMessage("Indique al menos un dato a cambiar: nombre, descripción o si admite asientos manuales.");

        When(x => x.Nombre is not null, () =>
        {
            RuleFor(x => x.Nombre)
                .NotEmpty().WithMessage("El nombre de la cuenta contable no puede quedar vacío.")
                .MaximumLength(150).WithMessage("El nombre de la cuenta contable no puede superar 150 caracteres.");
        });

        When(x => x.Descripcion is not null, () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(500).WithMessage("La descripción no puede superar 500 caracteres.");
        });
    }
}

internal sealed class ReactivarCuentaContableValidator : AbstractValidator<ReactivarCuentaContable>
{
    public ReactivarCuentaContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de la cuenta contable es obligatorio.")
            .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El usuario que ejecuta la reactivación es obligatorio.");
    }
}
