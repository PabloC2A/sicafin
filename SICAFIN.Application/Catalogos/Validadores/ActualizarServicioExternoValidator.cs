using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarServicioExternoValidator : AbstractValidator<ActualizarServicioExterno>
{
    public ActualizarServicioExternoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ServicioId)
            .NotEmpty().WithMessage("El servicio externo es obligatorio.");

        RuleFor(x => x.Endpoint)
            .NotEmpty().WithMessage("El endpoint es obligatorio.")
            .MaximumLength(255).WithMessage("El endpoint no puede superar 255 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
