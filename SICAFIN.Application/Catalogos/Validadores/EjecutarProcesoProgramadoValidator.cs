using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class EjecutarProcesoProgramadoValidator : AbstractValidator<EjecutarProcesoProgramado>
{
    public EjecutarProcesoProgramadoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProcesoId)
            .NotEmpty().WithMessage("El proceso programado es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.")
            .MaximumLength(100).WithMessage("El usuario no puede superar 100 caracteres.");
    }
}
