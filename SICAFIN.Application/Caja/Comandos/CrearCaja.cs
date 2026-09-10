using SICAFIN.Application.Common;

namespace SICAFIN.Application.Caja.Comandos;

public sealed record CrearCaja(
    string Nombre,
    Guid SucursalId,
    string UsuarioId,
    string? Descripcion = null,
    DateOnly? VigenteDesde = null,
    DateOnly? VigenteHasta = null) : IComando<Guid>;
