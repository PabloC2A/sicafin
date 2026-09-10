using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearCargo(
    string Nombre,
    decimal Monto,
    string AplicaA,
    string Momento,
    string UsuarioId,
    bool EsMulta = false,
    string? Descripcion = null) : IComando<Guid>;
