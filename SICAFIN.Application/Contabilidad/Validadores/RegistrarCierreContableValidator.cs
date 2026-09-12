using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class RegistrarCierreContableValidator : AbstractValidator<RegistrarCierreContable>
{
    public RegistrarCierreContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra el cierre es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Comentario), () =>
        {
            RuleFor(x => x.Comentario)
                .MaximumLength(500).WithMessage("El comentario no puede superar 500 caracteres.");
        });
    }
}
