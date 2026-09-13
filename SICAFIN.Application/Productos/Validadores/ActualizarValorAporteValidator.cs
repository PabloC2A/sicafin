using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class ActualizarValorAporteValidator : AbstractValidator<ActualizarValorAporte>
{
    public ActualizarValorAporteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.NuevoValor)
            .MontoPositivoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");
    }
}
