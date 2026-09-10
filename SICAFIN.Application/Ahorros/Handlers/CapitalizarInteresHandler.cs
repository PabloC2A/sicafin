using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Capitaliza el interés al corte (tasa pactada, base 365, prorrateo diario).
/// Si el cálculo da cero, no registra nada (éxito sin cambios).
/// </summary>
internal sealed class CapitalizarInteresHandler
    : IManejadorComando<CapitalizarInteres, Guid>
{
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _planCuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public CapitalizarInteresHandler(
        ICuentaAhorroRepositorio cuentas,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio planCuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _cuentas = cuentas;
        _asientos = asientos;
        _planCuentas = planCuentas;
        _periodos = periodos;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(CapitalizarInteres comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cuenta = await _cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);
        if (!cuenta.EstaActiva)
            return DomainError.BusinessRule("La cuenta está cerrada.");

        var dias = _fecha.Hoy.DayNumber - cuenta.FechaUltimoInteres.DayNumber;
        if (dias <= 0)
            return cuenta.Id;

        var interes = CalculadoraInteres.InteresPeriodo(cuenta.Saldo, cuenta.TasaPactada, dias);
        if (interes <= 0)
            return cuenta.Id;

        try
        {
            cuenta.AplicarInteres(interes, _fecha.Hoy, comando.UsuarioId.Trim());
            cuenta.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _cuentas.Actualizar(cuenta);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                _asientos, _planCuentas, _periodos, _mapeos, cuenta.ProductoAhorroId,
                [new("INAH", interes)],
                $"Interés {cuenta.NumeroCuenta}", null,
                comando.UsuarioId.Trim(), cuenta.Id, "INAH", _fecha.Hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await _unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
