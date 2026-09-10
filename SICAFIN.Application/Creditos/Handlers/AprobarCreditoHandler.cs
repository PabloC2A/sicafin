using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AprobarCreditoHandler
    : IManejadorComando<AprobarCredito, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;
    private readonly ICalendarioRepositorio? _calendario;
    private readonly IFeriadoRepositorio? _feriados;

    public AprobarCreditoHandler(
        ICreditoRepositorio creditos,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha,
        ICalendarioRepositorio? calendario = null,
        IFeriadoRepositorio? feriados = null)
    {
        _creditos = creditos;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
        _calendario = calendario;
        _feriados = feriados;
    }

    public async Task<Resultado<Guid>> Handle(AprobarCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que aprueba es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            // Día hábil de la caja: si el calendario traslada, los vencimientos
            // que caigan en feriado/fin de semana corren al siguiente hábil.
            Func<DateOnly, bool>? esInhabil = null;
            var trasladar = false;
            if (_calendario is not null && _feriados is not null)
            {
                var cal = await _calendario.ObtenerUnicoAsync(ct);
                var fers = await _feriados.ListarAsync(true, ct);
                if (cal is not null && cal.TrasladaVencimiento)
                {
                    trasladar = true;
                    esInhabil = fecha =>
                        !cal.EsLaborable(fecha.DayOfWeek)
                        || fers.Any(f => f.Contiene(fecha));
                }
            }

            credito.AprobarConDiaHabil(comando.UsuarioId.Trim(), _fecha.Hoy, esInhabil, trasladar);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
