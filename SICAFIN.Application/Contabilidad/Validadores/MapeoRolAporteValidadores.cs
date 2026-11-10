using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearMapeoRolAporteValidator : AbstractValidator<CrearMapeoRolAporte>
{
    public CrearMapeoRolAporteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoAporteId)
            .NotEmpty().WithMessage("El producto de aporte es obligatorio.");

        RuleFor(x => x.Rol)
            .IsInEnum().WithMessage("El rol contable no es válido.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("La cuenta contable es obligatoria.")
            .MaximumLength(15).WithMessage("El código de cuenta no puede superar 15 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}

internal sealed class ActualizarMapeoRolAporteValidator : AbstractValidator<ActualizarMapeoRolAporte>
{
    public ActualizarMapeoRolAporteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.MapeoId)
            .NotEmpty().WithMessage("El mapeo es obligatorio.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("La cuenta contable es obligatoria.")
            .MaximumLength(15).WithMessage("El código de cuenta no puede superar 15 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
