using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearMapeoActividadFinancieraValidator : AbstractValidator<CrearMapeoActividadFinanciera>
{
    public CrearMapeoActividadFinancieraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Actividad)
            .IsInEnum().WithMessage("La actividad financiera no es válida.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("La cuenta contable es obligatoria.")
            .MaximumLength(15).WithMessage("El código de cuenta no puede superar 15 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
