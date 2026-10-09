using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class EliminarCierreContableValidator : AbstractValidator<EliminarCierreContable>
{
    public EliminarCierreContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CierreId)
            .NotEmpty().WithMessage("El cierre es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que elimina el cierre es obligatorio.");
    }
}
