using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class RegistrarAsientoManualHandler
    : IManejadorComando<RegistrarAsientoManual, int>
{
    private readonly IAsientoRepositorio _asientos;
    private readonly ICuentaContableRepositorio _cuentas;
    private readonly IPeriodoRepositorio _periodos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public RegistrarAsientoManualHandler(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _asientos = asientos;
        _cuentas = cuentas;
        _periodos = periodos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<int>> Handle(RegistrarAsientoManual comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        if (!Enum.TryParse<TipoAsiento>(comando.Tipo, true, out var tipo))
            return DomainError.Invalid($"Tipo de asiento '{comando.Tipo}' no válido.");

        if (comando.Partidas.Count == 0)
            return DomainError.Invalid("El asiento debe tener al menos una partida.");

        var periodo = await _periodos.ObtenerAsync(comando.Fecha.Year, comando.Fecha.Month, ct);
        if (periodo is null || !periodo.Abierto)
            return DomainError.BusinessRule(
                $"El período {comando.Fecha.Year}-{comando.Fecha.Month:D2} no está abierto.");

        try
        {
            var numero = await _asientos.SiguienteNumeroAsync(ct);
            var asiento = AsientoContable.Crear(
                numero, tipo, comando.Fecha, comando.Detalle, comando.Beneficiario);

            foreach (var p in comando.Partidas)
            {
                var cuenta = await _cuentas.ObtenerPorCodigoAsync(p.CuentaCodigo, ct);
                if (cuenta is null)
                    return DomainError.Invalid($"La cuenta '{p.CuentaCodigo}' no existe.");

                if (!cuenta.Posteable)
                    return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' es agrupadora; use una cuenta posteable.");

                if (!cuenta.Activa)
                    return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' no está activa.");

                asiento.AgregarPartida(cuenta.Codigo, p.Debe, p.Haber, p.Descripcion);
            }

            asiento.Publicar();
            asiento.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await _asientos.AgregarAsync(asiento, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return asiento.Numero;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
