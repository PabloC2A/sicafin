using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class SubordinarSucursalValidator : AbstractValidator<SubordinarSucursal>
{
    public SubordinarSucursalValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza la operación es obligatorio.");

        When(x => x.PadreId.HasValue, () =>
        {
            RuleFor(x => x.PadreId!.Value)
                .NotEmpty().WithMessage("La sucursal padre no puede ser un identificador vacío.")
                .NotEqual(x => x.SucursalId).WithMessage("Una sucursal no puede ser padre de sí misma.");
        });
    }
}
