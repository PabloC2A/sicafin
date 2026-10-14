using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Aportes.Comandos;

/// <summary>
/// Paga el excedente por pagar de una cuenta de aportes acreditándolo a una cuenta de ahorro del mismo socio, sin caja:
/// el pasivo de dividendos por pagar se debita y el control de la cuenta de ahorro se acredita. La cuenta de ahorro debe
/// estar activa, sin bloqueo de créditos y no ser un depósito a plazo. Devuelve el monto pagado.
/// </summary>
[RequierePermiso(Permisos.ContabilidadRegistrar)]
public sealed record PagarDividendoACuentaAhorro(
    Guid CuentaAporteId, Guid CuentaAhorroId, string UsuarioId) : IComando<decimal>;
