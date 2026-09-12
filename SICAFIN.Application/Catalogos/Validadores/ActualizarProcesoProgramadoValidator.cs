using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarProcesoProgramadoValidator : AbstractValidator<ActualizarProcesoProgramado>
{
    public ActualizarProcesoProgramadoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProcesoId)
            .NotEmpty().WithMessage("El proceso es obligatorio.");

        RuleFor(x => x.ExpresionCron)
            .NotEmpty().WithMessage("La expresión Cron es obligatoria.")
            .MaximumLength(50).WithMessage("La expresión Cron no puede superar 50 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
