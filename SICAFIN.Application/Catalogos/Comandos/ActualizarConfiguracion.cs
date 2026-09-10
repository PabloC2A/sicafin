using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record ActualizarConfiguracion(string Clave, string Valor, string UsuarioId, string? Descripcion = null) : IComando<Guid>;
