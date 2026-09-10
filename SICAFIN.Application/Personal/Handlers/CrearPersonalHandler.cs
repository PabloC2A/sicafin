using SICAFIN.Application.Common;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Personal.Handlers;

internal sealed class CrearPersonalHandler
    : IManejadorComando<CrearPersonal, Guid>
{
    private readonly IPersonalRepositorio _personal;
    private readonly ISucursalRepositorio _sucursales;
    private readonly IUnitOfWork _unitOfWork;

    public CrearPersonalHandler(
        IPersonalRepositorio personal,
        ISucursalRepositorio sucursales,
        IUnitOfWork unitOfWork)
    {
        _personal = personal;
        _sucursales = sucursales;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(CrearPersonal comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        var sucursal = await _sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", comando.SucursalId);
        if (!sucursal.Activa)
            return DomainError.BusinessRule("La sucursal no está activa.");

        var porCedula = await _personal.ObtenerPorCedulaAsync(comando.Cedula.Trim(), ct);
        if (porCedula is not null)
            return DomainError.Conflict($"Ya existe personal con la cédula '{comando.Cedula}'.");

        var porCelular = await _personal.ObtenerPorCelularAsync(comando.Celular.Trim(), ct);
        if (porCelular is not null)
            return DomainError.Conflict($"Ya existe personal con el celular '{comando.Celular}'.");

        try
        {
            var empleado = Domain.Personal.Personal.Crear(comando.Nombres, comando.Apellidos, comando.Cedula,
                comando.Celular, comando.SucursalId, comando.EsOficialCredito,
                comando.Email, comando.Puesto, comando.FechaIngreso);
            empleado.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _personal.AgregarAsync(empleado, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return empleado.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
