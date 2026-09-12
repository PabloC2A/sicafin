using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class DefinirParametroProcesoValidator : AbstractValidator<DefinirParametroProceso>
{
    public DefinirParametroProcesoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProcesoId)
            .NotEmpty().WithMessage("El proceso es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del parámetro es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Valor)
            .NotEmpty().WithMessage("El valor del parámetro es obligatorio.")
            .MaximumLength(500).WithMessage("El valor no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });
    }
}
