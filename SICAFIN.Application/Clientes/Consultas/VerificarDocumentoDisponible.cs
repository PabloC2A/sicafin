using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Consultas;

[RequierePermiso(Permisos.ClientesCrear)]
public sealed record VerificarDocumentoDisponible(string TipoDocumento, string Numero) : IConsulta<bool>;
