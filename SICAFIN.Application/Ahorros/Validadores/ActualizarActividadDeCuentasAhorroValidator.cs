using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class ActualizarActividadDeCuentasAhorroValidator : AbstractValidator<ActualizarActividadDeCuentasAhorro>
{
    public ActualizarActividadDeCuentasAhorroValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
