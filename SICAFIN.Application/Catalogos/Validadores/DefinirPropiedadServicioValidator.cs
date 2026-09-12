using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class DefinirPropiedadServicioValidator : AbstractValidator<DefinirPropiedadServicio>
{
    public DefinirPropiedadServicioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ServicioId)
            .NotEmpty().WithMessage("El servicio externo es obligatorio.");

        RuleFor(x => x.Clave)
            .NotEmpty().WithMessage("La clave de la propiedad es obligatoria.")
            .MaximumLength(100).WithMessage("La clave no puede superar 100 caracteres.");

        RuleFor(x => x.Valor)
            .NotEmpty().WithMessage("El valor de la propiedad es obligatorio.")
            .MaximumLength(500).WithMessage("El valor no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
