using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Ahorros.Comandos;

/// <summary>
/// Transfiere dinero de una cuenta de ahorro a otra, en una sola operación: sale de la cuenta de origen (con sus reglas de
/// retiro: piso, fondos retenidos, bloqueos y comisión de retiro si el producto la cobra en transferencias) y entra a la
/// de destino. No usa caja ni medio de pago. Los dos movimientos comparten operación y cada uno asienta contra el pasivo
/// de transferencias, que debe estar configurado. No se deshace por un solo lado. Un depósito a plazo no transfiere.
/// Devuelve el identificador de la operación, el mismo de los dos movimientos.
/// </summary>
[RequierePermiso(Permisos.AhorrosOperar)]
public sealed record TransferirEntreCuentasAhorro(
    Guid CuentaOrigenId,
    Guid CuentaDestinoId,
    decimal Monto,
    string UsuarioId,
    string? Concepto = null) : IComando<Guid>;
