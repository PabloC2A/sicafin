using SICAFIN.Application.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosAprobar)]
public sealed record AplicarCargoCredito(
    Guid CreditoId,
    Guid CargoId,
    string Nombre,
    TipoCargoCredito Tipo,
    MomentoCargoCredito Momento,
    decimal Monto,
    string UsuarioId,
    int? CuotaNumero = null) : IComando<int>;
