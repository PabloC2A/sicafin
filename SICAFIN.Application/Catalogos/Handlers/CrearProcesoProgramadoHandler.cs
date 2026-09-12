using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearProcesoProgramadoHandler(IProcesoProgramadoRepositorio procesos, IUnitOfWork unitOfWork)
    : IManejadorComando<CrearProcesoProgramado, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearProcesoProgramado comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await procesos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe el proceso '{comando.Nombre}'.");

        try
        {
            var proceso = ProcesoProgramado.Crear(comando.Nombre, comando.ExpresionCron, comando.Descripcion);
            proceso.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await procesos.AgregarAsync(proceso, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return proceso.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
