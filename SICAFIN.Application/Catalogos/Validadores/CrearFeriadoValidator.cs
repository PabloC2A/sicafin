using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearFeriadoValidator : AbstractValidator<CrearFeriado>
{
    public CrearFeriadoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del feriado es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Hasta)
            .GreaterThanOrEqualTo(x => x.Desde)
            .WithMessage("La fecha fin no puede ser anterior a la fecha de inicio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });
    }
}
