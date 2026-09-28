using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosSolicitar)]
public sealed record AgregarGarantia(
    Guid CreditoId,
    string Descripcion,
    decimal ValorDeclarado,
    string UsuarioId) : IComando<Guid>;
