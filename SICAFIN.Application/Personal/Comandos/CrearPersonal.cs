using SICAFIN.Application.Common;

namespace SICAFIN.Application.Personal.Comandos;

public sealed record CrearPersonal(
    string Nombres,
    string Apellidos,
    string Cedula,
    string Celular,
    Guid SucursalId,
    bool EsOficialCredito,
    string UsuarioId,
    string? Email = null,
    string? Puesto = null,
    DateOnly? FechaIngreso = null) : IComando<Guid>;
