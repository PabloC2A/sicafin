using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record CrearProductoAporte(
    string Nombre,
    decimal ValorNominal,
    string UsuarioId,
    int MinimoCertificados = 1,
    string? Descripcion = null) : IComando<Guid>;
