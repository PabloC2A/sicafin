using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record CrearProductoAhorro(
    string Nombre,
    string Tipo,
    decimal TasaInteresAnual,
    string UsuarioId,
    decimal SaldoMinimoApertura = 0,
    int? PlazoMeses = null,
    string? Descripcion = null) : IComando<Guid>;
