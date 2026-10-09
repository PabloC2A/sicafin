using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class ActualizarMapeoActividadFinancieraValidator : AbstractValidator<ActualizarMapeoActividadFinanciera>
{
    public ActualizarMapeoActividadFinancieraValidator()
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

internal sealed class EliminarMapeoActividadFinancieraValidator : AbstractValidator<EliminarMapeoActividadFinanciera>
{
    public EliminarMapeoActividadFinancieraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.MapeoId)
            .NotEmpty().WithMessage("El mapeo es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que elimina es obligatorio.");
    }
}
