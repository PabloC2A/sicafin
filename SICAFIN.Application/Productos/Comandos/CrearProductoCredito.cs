using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record CrearProductoCredito(
    string Nombre,
    decimal TasaInteresAnual,
    decimal MontoMinimo,
    decimal MontoMaximo,
    int PlazoMaximoMeses,
    string UsuarioId,
    decimal TasaMoraAnual = 0,
    bool RequiereGarante = false,
    string? Descripcion = null,
    int BaseMoraAnualDias = 365) : IComando<Guid>;
