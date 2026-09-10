using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class PagarCargoHandler
    : IManejadorComando<PagarCargo, Guid>
{
    private readonly ICargoClienteRepositorio _cargos;
    private readonly IMedioPagoRepositorio _medios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _planCuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IMapeoContableRepositorio _mapeos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public PagarCargoHandler(
        ICargoClienteRepositorio cargos,
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio planCuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _cargos = cargos;
        _medios = medios;
        _turnos = turnos;
        _asientos = asientos;
        _planCuentas = planCuentas;
        _periodos = periodos;
        _mapeos = mapeos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(PagarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que cobra es obligatorio.");

        var cargo = await _cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        var ventanilla = await Ventanilla.ResolverAsync(_medios, _turnos,
            comando.MedioPagoId, comando.TurnoId, ct, comando.Referencia, comando.Banco);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            cargo.Pagar(comando.Monto, medio.Id, comando.UsuarioId.Trim(), turno?.Id,
                comando.Referencia, comando.Banco);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _cargos.Actualizar(cargo);

            turno?.RegistrarMovimiento(
                TipoMovimientoCaja.Entrada, comando.Monto, comando.UsuarioId.Trim(), $"Pago {cargo.Nombre}");
            if (turno is not null)
                _turnos.Actualizar(turno);

            var contabilizado = await Contabilizador.ContabilizarAsync(
                _asientos, _planCuentas, _periodos, _mapeos, null,
                [new("PGCA", comando.Monto)],
                $"Pago {cargo.Nombre}", null,
                comando.UsuarioId.Trim(), cargo.Id, "PGCA", _fecha.Hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            await _unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
