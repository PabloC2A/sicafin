using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class CrearSucursalValidator : AbstractValidator<CrearSucursal>
{
    public CrearSucursalValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la sucursal es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de la sucursal es obligatorio.")
            .MaximumLength(20).WithMessage("El código no puede superar 20 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
