using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class PagarCuotaHandler
    : IManejadorComando<PagarCuota, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IMedioPagoRepositorio _medios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly ICierreContableRepositorio _cierres;
    private readonly IAuditoriaRepositorio _auditoria;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public PagarCuotaHandler(
        ICreditoRepositorio creditos,
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha,
        ICierreContableRepositorio? cierres = null,
        IAuditoriaRepositorio? auditoria = null)
    {
        _creditos = creditos;
        _medios = medios;
        _turnos = turnos;
        _asientos = asientos;
        _cuentas = cuentas;
        _periodos = periodos;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
        _cierres = cierres!;
        _auditoria = auditoria!;
    }

    public async Task<Resultado<Guid>> Handle(PagarCuota comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cobra es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var ventanilla = await Ventanilla.ResolverAsync(_medios, _turnos,
            comando.MedioPagoId, comando.TurnoId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            // Imputación de caja: mora → cargos → interés → capital; excedente a favor.
            var (aCapital, aInteres, aMora, aCargo, sobrepago) = credito.AplicarPagoConCargos(
                comando.Monto, _fecha.Hoy, medio.Id, comando.UsuarioId.Trim(),
                comando.PermitirExcedente, turno?.Id, comando.Referencia, comando.Banco);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Entrada, comando.Monto,
                comando.UsuarioId.Trim(), $"Pago {credito.NumeroCredito}");
            if (turno is not null)
                _turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarConCierreAsync(
                _asientos, _cuentas, _periodos, _mapeos, _cierres, credito.SucursalId,
                credito.ProductoCreditoId,
                [new("PCCR", aCapital), new("INCR", aInteres), new("MOCR", aMora), new("CGCR", aCargo)],
                $"Pago {credito.NumeroCredito}", null,
                comando.UsuarioId.Trim(), credito.Id, "PCCR", _fecha.Hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            if (sobrepago > 0)
            {
                var sobre = await Contabilizador.ContabilizarConCierreAsync(
                    _asientos, _cuentas, _periodos, _mapeos, _cierres, credito.SucursalId,
                    credito.ProductoCreditoId,
                    [new("SBCR", sobrepago)],
                    $"Valor a favor {credito.NumeroCredito}", null,
                    comando.UsuarioId.Trim(), credito.Id, "SBCR", _fecha.Hoy, ct);
                if (!sobre.EsExitoso)
                    return Resultado<Guid>.Fallido(sobre.Errores);
            }

            if (_auditoria is not null)
                await _auditoria.AgregarAsync(AuditoriaComando.Registrar(
                    comando.UsuarioId.Trim(), "Credito.PagarCuota", "Credito",
                    _fecha.Hoy, true, credito.Id.ToString(),
                    $"{{\"monto\":{comando.Monto},\"capital\":{aCapital},\"interes\":{aInteres},\"mora\":{aMora},\"cargo\":{aCargo},\"favor\":{sobrepago}}}"), ct);

            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
