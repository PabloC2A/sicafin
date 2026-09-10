using SICAFIN.Application.Common;

namespace SICAFIN.Application.Catalogos.Comandos;

public sealed record AgregarTramoImpuesto(
    Guid GrupoId,
    string Nombre,
    decimal Porcentaje,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo,
    string UsuarioId) : IComando<Guid>;
