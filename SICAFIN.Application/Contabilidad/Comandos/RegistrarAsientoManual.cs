using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

/// <summary>
/// Asiento que registra una persona. <paramref name="SucursalId"/> es la agencia contra cuyo cierre contable se valida;
/// sin ella se usa la matriz, la única oficina que hoy opera.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record RegistrarAsientoManual(
    string Tipo,
    DateOnly Fecha,
    string Detalle,
    string? Beneficiario,
    string UsuarioId,
    IReadOnlyList<PartidaDto> Partidas,
    Guid? SucursalId = null
) : IComando<int>;
