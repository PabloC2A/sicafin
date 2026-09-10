using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ReversarPagoCreditoHandler
    : IManejadorComando<ReversarPagoCredito, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _planCuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public ReversarPagoCreditoHandler(
        ICreditoRepositorio creditos,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio planCuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _creditos = creditos;
        _turnos = turnos;
        _asientos = asientos;
        _planCuentas = planCuentas;
        _periodos = periodos;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(ReversarPagoCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");
        if (string.IsNullOrWhiteSpace(comando.Motivo))
            return DomainError.Invalid("La reversión exige motivo.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var turno = await _turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);
        if (!turno.EstaAbierto)
            return DomainError.BusinessRule("El turno de caja está cerrado.");

        try
        {
            var reversion = credito.ReversarUltimoPago(
                comando.Motivo.Trim(), comando.UsuarioId.Trim(), _fecha.Hoy);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);

            turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, reversion.Monto,
                comando.UsuarioId.Trim(), $"Reverso pago {credito.NumeroCredito}");
            _turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                _asientos, _planCuentas, _periodos, _mapeos, credito.ProductoCreditoId,
                [new("PCCR", reversion.ACapital), new("INCR", reversion.AInteres), new("MOCR", reversion.AMora), new("CGCR", reversion.ACargo)],
                $"Reverso pago {credito.NumeroCredito}: {comando.Motivo.Trim()}", null,
                comando.UsuarioId.Trim(), credito.Id, "PCCR", _fecha.Hoy, ct, invertir: true);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
