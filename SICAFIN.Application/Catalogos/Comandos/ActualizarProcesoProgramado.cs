using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarProcesoProgramado(
    Guid ProcesoId,
    string ExpresionCron,
    DateTime? ProximaEjecucion,
    bool Activo,
    string UsuarioId) : IComando<Guid>;
