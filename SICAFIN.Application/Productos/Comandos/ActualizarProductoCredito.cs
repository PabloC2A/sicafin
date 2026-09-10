using SICAFIN.Application.Common;

namespace SICAFIN.Application.Productos.Comandos;

public sealed record ActualizarProductoCredito(
    Guid ProductoId,
    decimal TasaInteresAnual,
    decimal MontoMinimo,
    decimal MontoMaximo,
    int PlazoMaximoMeses,
    string UsuarioId,
    decimal TasaMoraAnual = 0,
    int? BaseMoraAnualDias = null) : IComando<Guid>;
