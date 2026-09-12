using FluentValidation;
using SICAFIN.Application.Caja.Comandos;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class CrearCajaValidator : AbstractValidator<CrearCaja>
{
    public CrearCajaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la caja es obligatorio.")
            .MaximumLength(50).WithMessage("El nombre de la caja no puede superar 50 caracteres.");

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.VigenteDesde.HasValue && x.VigenteHasta.HasValue, () =>
        {
            RuleFor(x => x.VigenteHasta)
                .GreaterThanOrEqualTo(x => x.VigenteDesde)
                .WithMessage("La fecha final de vigencia debe ser mayor o igual a la inicial.");
        });
    }
}
