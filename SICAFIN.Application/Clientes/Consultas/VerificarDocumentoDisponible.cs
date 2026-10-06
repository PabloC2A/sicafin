using SICAFIN.Application.Common;
namespace SICAFIN.Application.Clientes.Consultas;
public sealed record VerificarDocumentoDisponible(string TipoDocumento, string Numero) : IConsulta<bool>;
