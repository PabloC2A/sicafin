using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearProcesoProgramado(string Nombre, string ExpresionCron, string? Descripcion, string UsuarioId) : IComando<Guid>;
