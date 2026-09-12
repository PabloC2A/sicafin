using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class QuitarPropiedadServicioValidator : AbstractValidator<QuitarPropiedadServicio>
{
    public QuitarPropiedadServicioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ServicioId)
            .NotEmpty().WithMessage("El servicio externo es obligatorio.");

        RuleFor(x => x.Clave)
            .NotEmpty().WithMessage("La clave de la propiedad es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que quita la propiedad es obligatorio.");
    }
}
