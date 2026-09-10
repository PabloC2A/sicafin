using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class DesembolsarCreditoHandler
    : IManejadorComando<DesembolsarCredito, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IMedioPagoRepositorio _medios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _planCuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public DesembolsarCreditoHandler(
        ICreditoRepositorio creditos,
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio planCuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _creditos = creditos;
        _medios = medios;
        _turnos = turnos;
        _asientos = asientos;
        _planCuentas = planCuentas;
        _periodos = periodos;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(DesembolsarCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que desembolsa es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var ventanilla = await Ventanilla.ResolverAsync(_medios, _turnos, comando.MedioPagoId, comando.TurnoId, ct);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            credito.Desembolsar(comando.UsuarioId.Trim(), _fecha.Hoy, medio.Id, turno?.Id);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, credito.MontoAprobado,
                comando.UsuarioId.Trim(), $"Desembolso {credito.NumeroCredito}");
            if (turno is not null)
                _turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                _asientos, _planCuentas, _periodos, _mapeos, credito.ProductoCreditoId,
                [new("DECR", credito.MontoAprobado)],
                $"Desembolso {credito.NumeroCredito}", null,
                comando.UsuarioId.Trim(), credito.Id, "DECR", _fecha.Hoy, ct);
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
