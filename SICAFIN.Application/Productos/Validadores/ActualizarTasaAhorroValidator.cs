using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class ActualizarTasaAhorroValidator : AbstractValidator<ActualizarTasaAhorro>
{
    public ActualizarTasaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.NuevaTasa)
            .PorcentajeTasa(0, 100);

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
