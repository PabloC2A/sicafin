using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearFeriadoHandler(
    IFeriadoRepositorio feriados,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearFeriado, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearFeriado comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var existente = await feriados.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un feriado '{comando.Nombre}'.");

        try
        {
            var feriado = Feriado.Crear(comando.Nombre, comando.Desde, comando.Hasta,
                comando.TrasladaVencimientoA, comando.Descripcion);
            feriado.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await feriados.AgregarAsync(feriado, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return feriado.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
