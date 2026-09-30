using System;
using FluentValidation;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class RegistrarMovimientoTurnoValidator : AbstractValidator<RegistrarMovimientoTurno>
{
    public RegistrarMovimientoTurnoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.TurnoId)
            .NotEmpty().WithMessage("El turno de caja es obligatorio.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de movimiento es obligatorio.")
            .IsEnumName(typeof(TipoMovimientoCaja), caseSensitive: false)
            .WithMessage("Tipo de movimiento de caja no válido.");

        When(x => x.Tipo.Equals(nameof(TipoMovimientoCaja.Ajuste), StringComparison.OrdinalIgnoreCase), () =>
        {
            // El ajuste es firmado: corrige en más o en menos, nunca cero.
            RuleFor(x => x.Monto)
                .NotEqual(0).WithMessage("El ajuste no puede ser cero.")
                .PrecisionScale(19, 2, ignoreTrailingZeros: false)
                .WithMessage("'{PropertyName}' admite como máximo 2 decimales en USD.");
            RuleFor(x => x.Descripcion)
                .NotEmpty().WithMessage("El ajuste exige descripción.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.Monto)
                .MontoPositivoMoneda();
        });

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
