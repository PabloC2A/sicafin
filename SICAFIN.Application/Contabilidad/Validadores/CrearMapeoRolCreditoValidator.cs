using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearMapeoRolCreditoValidator : AbstractValidator<CrearMapeoRolCredito>
{
    public CrearMapeoRolCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoCreditoId)
            .NotEmpty().WithMessage("El producto de crédito es obligatorio.");

        RuleFor(x => x.Rol)
            .IsInEnum().WithMessage("El rol contable no es válido.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("La cuenta contable es obligatoria.")
            .MaximumLength(15).WithMessage("El código de cuenta no puede superar 15 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
