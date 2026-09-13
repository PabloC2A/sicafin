using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearServicioExternoValidator : AbstractValidator<CrearServicioExterno>
{
    public CrearServicioExternoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del servicio externo es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de servicio externo es obligatorio.")
            .IsEnumName(typeof(TipoServicioExterno), caseSensitive: false)
            .WithMessage("Tipo de servicio externo no válido.");

        RuleFor(x => x.Endpoint)
            .NotEmpty().WithMessage("El endpoint es obligatorio.")
            .MaximumLength(255).WithMessage("El endpoint no puede superar 255 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
