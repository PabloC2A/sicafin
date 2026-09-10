using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarServicioExterno(
    Guid ServicioId,
    string Endpoint,
    string? Parametros,
    bool Habilitado,
    string UsuarioId) : IComando<Guid>;
