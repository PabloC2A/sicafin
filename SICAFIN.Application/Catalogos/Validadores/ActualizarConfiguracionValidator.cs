using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarConfiguracionValidator : AbstractValidator<ActualizarConfiguracion>
{
    public ActualizarConfiguracionValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Clave)
            .NotEmpty().WithMessage("La clave de configuración es obligatoria.")
            .MaximumLength(100).WithMessage("La clave no puede superar 100 caracteres.");

        RuleFor(x => x.Valor)
            .NotEmpty().WithMessage("El valor de configuración es obligatorio.")
            .MaximumLength(500).WithMessage("El valor no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });
    }
}
