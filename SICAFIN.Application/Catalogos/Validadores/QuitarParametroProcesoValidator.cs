using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class QuitarParametroProcesoValidator : AbstractValidator<QuitarParametroProceso>
{
    public QuitarParametroProcesoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProcesoId)
            .NotEmpty().WithMessage("El proceso es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del parámetro es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que quita el parámetro es obligatorio.");
    }
}
