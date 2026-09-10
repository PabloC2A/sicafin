using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record CrearMoneda(string Codigo, string Nombre, int Decimales, decimal Multiplo, string UsuarioId) : IComando<Guid>;
