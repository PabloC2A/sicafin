using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearMedioPago(string Nombre, bool EsEfectivo, string UsuarioId, int Orden = 0, string? Descripcion = null) : IComando<Guid>;
