using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearCuentaContableValidator : AbstractValidator<CrearCuentaContable>
{
    public CrearCuentaContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código contable es obligatorio.")
            .MaximumLength(30).WithMessage("El código contable no puede superar 30 caracteres.")
            .Matches(@"^[0-9]+(\.[0-9]+)*$").WithMessage("El código contable debe tener formato numérico jerárquico (ej. 1.1.01.01).");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la cuenta contable es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre de la cuenta contable no puede superar 150 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
