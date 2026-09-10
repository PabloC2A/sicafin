using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Personal;

internal static class PersonalMapper
{
    public static Dtos.PersonalDto ADto(Domain.Personal.Personal p) => new(
        p.Id, p.Nombres, p.Apellidos, p.NombreCompleto, p.Cedula, p.Celular,
        p.Email, p.SucursalId, p.EsOficialCredito, p.Puesto, p.FechaIngreso,
        p.UsuarioId, p.Activo);
}
