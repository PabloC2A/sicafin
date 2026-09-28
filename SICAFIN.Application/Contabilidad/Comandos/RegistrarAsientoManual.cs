using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Contabilidad.Comandos;

[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record RegistrarAsientoManual(
    string Tipo,
    DateOnly Fecha,
    string Detalle,
    string? Beneficiario,
    string UsuarioId,
    IReadOnlyList<PartidaDto> Partidas
) : IComando<int>;
