using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Personal.Comandos;

[RequierePermiso(Permisos.AdminUsuarios)]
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
