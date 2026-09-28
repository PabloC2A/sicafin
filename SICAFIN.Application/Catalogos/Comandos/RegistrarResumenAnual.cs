using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record RegistrarResumenAnual(
    int Anio,
    string CuentaCodigo,
    string OficinaCodigo,
    string MonedaCodigo,
    decimal Debe,
    decimal Haber,
    string UsuarioId) : IComando<Guid>;
