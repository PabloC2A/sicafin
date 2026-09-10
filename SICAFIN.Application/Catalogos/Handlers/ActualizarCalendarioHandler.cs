using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarCalendarioHandler
    : IManejadorComando<ActualizarCalendario, Guid>
{
    private readonly ICalendarioRepositorio _calendarios;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarCalendarioHandler(ICalendarioRepositorio calendarios, IUnitOfWork unitOfWork)
    {
        _calendarios = calendarios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarCalendario comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        try
        {
            var calendario = await _calendarios.ObtenerUnicoAsync(ct);
            if (calendario is null)
            {
                calendario = CalendarioLaboral.Crear(
                    comando.Lunes, comando.Martes, comando.Miercoles, comando.Jueves,
                    comando.Viernes, comando.Sabado, comando.Domingo, comando.TrasladaVencimiento);
                calendario.EstablecerCreadoPor(comando.UsuarioId.Trim());
                await _calendarios.AgregarAsync(calendario, ct);
            }
            else
            {
                calendario.Actualizar(
                    comando.Lunes, comando.Martes, comando.Miercoles, comando.Jueves,
                    comando.Viernes, comando.Sabado, comando.Domingo, comando.TrasladaVencimiento);
                calendario.EstablecerModificadoPor(comando.UsuarioId.Trim());
                _calendarios.Actualizar(calendario);
            }

            await _unitOfWork.GuardarCambiosAsync(ct);
            return calendario.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
