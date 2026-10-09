using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Puente de contabilización automática (= acc_gl_journal_entry generado
/// desde la operación, como en Fineract). Hay dos caminos que terminan en el
/// mismo asiento balanceado:
/// - por código de operación (MapeoContable: producto → global), para los
///   dominios que aún no migran a roles;
/// - por rol del producto (MapeoRolProducto), para ahorro: el canal de pago
///   elige la cuenta de fondos (equiv. getLinkedGLAccountForSavingsProduct).
/// No guarda: el llamador confirma todo en la misma unidad de trabajo.
///
/// Regla dura ("todo debe cuadrar"): si la operación mueve dinero y no puede
/// asentarse —sin mapeo, sin período, período cerrado, fecha bloqueada por
/// CierreContable o cuenta inexistente/inactiva/agrupadora—, se RECHAZA y no
/// se mueve dinero sin asiento. Solo devuelve null cuando no hay monto que
/// asentar.
/// </summary>
internal static class Contabilizador
{
    public sealed record Linea(string Operacion, decimal Monto);

    public static Task<Resultado<int?>> ContabilizarAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        Guid? productoId,
        IReadOnlyList<Linea> lineas,
        string detalle,
        string? beneficiario,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        CancellationToken ct,
        bool invertir = false,
        Guid? grupoTransaccionId = null)
        => ContabilizarConCierreAsync(asientos, cuentas, periodos, mapeos, null, null,
            productoId, lineas, detalle, beneficiario, usuarioId, origenId, origen, fecha, ct, invertir,
            grupoTransaccionId);

    public static async Task<Resultado<int?>> ContabilizarConCierreAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IMapeoContableRepositorio mapeos,
        ICierreContableRepositorio? cierres,
        Guid? sucursalId,
        Guid? productoId,
        IReadOnlyList<Linea> lineas,
        string detalle,
        string? beneficiario,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        CancellationToken ct,
        bool invertir = false,
        Guid? grupoTransaccionId = null)
    {
        var utiles = lineas.Where(l => l.Monto > 0).ToList();
        if (utiles.Count == 0)
            return (int?)null;

        if (await BloqueadoPorCierreAsync(cierres, sucursalId, fecha, ct) is { } bloqueo)
            return Resultado<int?>.Fallido(bloqueo);

        var partidas = new List<(string Debe, string Haber, decimal Monto)>();
        foreach (var linea in utiles)
        {
            var mapeo = await mapeos.ObtenerAsync(
                linea.Operacion, productoId ?? MapeoContable.Global, ct);
            if (mapeo is null)
                return Resultado<int?>.Fallido(DomainError.BusinessRule(
                    $"No hay mapeo contable para la operación '{linea.Operacion}'. Configúrelo antes de operar."));
            partidas.Add((mapeo.CuentaDebeCodigo, mapeo.CuentaHaberCodigo, linea.Monto));
        }

        return await AsentarAsync(asientos, cuentas, periodos, partidas,
            detalle, beneficiario, usuarioId, origenId, origen, fecha, invertir, grupoTransaccionId, ct);
    }

    /// <summary>
    /// Asienta un monto entre dos lados: un rol del producto o una actividad financiera de la organización
    /// (p. ej. depósito: fondos del canal debe, control haber; transferencia: pasivo de transferencia debe, control haber).
    /// La cuenta de cada lado se resuelve con <see cref="ResolvedorCuentaContable"/>; si falta, se rechaza.
    /// <paramref name="invertir"/> genera el reverso (débito y crédito intercambiados, como en Fineract).
    /// </summary>
    public static async Task<Resultado<int?>> ContabilizarPorRolesAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IMapeoRolProductoRepositorio mapeosRol,
        IMapeoActividadFinancieraRepositorio actividades,
        ICierreContableRepositorio? cierres,
        Guid? sucursalId,
        Guid productoId,
        Guid medioPagoId,
        LadoContable ladoDebe,
        LadoContable ladoHaber,
        decimal monto,
        string detalle,
        string? beneficiario,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        CancellationToken ct,
        bool invertir = false,
        Guid? grupoTransaccionId = null)
    {
        if (monto <= 0)
            return (int?)null;

        if (await BloqueadoPorCierreAsync(cierres, sucursalId, fecha, ct) is { } bloqueo)
            return Resultado<int?>.Fallido(bloqueo);

        var debe = await ResolvedorCuentaContable.ResolverAsync(
            mapeosRol, actividades, productoId, ladoDebe, medioPagoId, ct);
        if (!debe.EsExitoso)
            return Resultado<int?>.Fallido(debe.Errores);

        var haber = await ResolvedorCuentaContable.ResolverAsync(
            mapeosRol, actividades, productoId, ladoHaber, medioPagoId, ct);
        if (!haber.EsExitoso)
            return Resultado<int?>.Fallido(haber.Errores);

        return await AsentarAsync(asientos, cuentas, periodos,
            [(debe.Valor, haber.Valor, monto)],
            detalle, beneficiario, usuarioId, origenId, origen, fecha, invertir, grupoTransaccionId, ct);
    }

    /// <summary>Candado por agencia: la fecha valor no puede caer en un período ya cerrado por CierreContable.</summary>
    private static async Task<DomainError?> BloqueadoPorCierreAsync(
        ICierreContableRepositorio? cierres,
        Guid? sucursalId,
        DateOnly fecha,
        CancellationToken ct)
    {
        if (cierres is null || sucursalId is not { } sucursal || sucursal == Guid.Empty)
            return null;

        var ultimo = await cierres.UltimoCierreAsync(sucursal, ct);
        if (ultimo is null || !ultimo.Bloquea(fecha))
            return null;

        return DomainError.BusinessRule(
            $"La fecha valor {fecha:yyyy-MM-dd} está bloqueada por el cierre contable del {ultimo.FechaCierre:yyyy-MM-dd}.");
    }

    /// <summary>
    /// Punto único de asiento: período abierto, cuentas posteables y activas,
    /// y un asiento publicado con partidas en el par debe/haber de cada línea.
    /// </summary>
    private static async Task<Resultado<int?>> AsentarAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IReadOnlyList<(string Debe, string Haber, decimal Monto)> partidas,
        string detalle,
        string? beneficiario,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        bool invertir,
        Guid? grupoTransaccionId,
        CancellationToken ct)
    {
        var periodo = await periodos.ObtenerAsync(fecha.Year, fecha.Month, ct);
        if (periodo is null)
            return Resultado<int?>.Fallido(DomainError.BusinessRule(
                $"No existe el período contable {fecha:yyyy-MM}. Ábralo antes de operar."));
        if (!periodo.Abierto)
            return Resultado<int?>.Fallido(DomainError.BusinessRule(
                $"El período contable {fecha:yyyy-MM} está cerrado; la operación no se puede contabilizar."));

        foreach (var (debe, haber, _) in partidas)
        {
            foreach (var codigo in new[] { debe, haber })
            {
                var cuenta = await cuentas.ObtenerPorCodigoAsync(codigo, ct);
                if (cuenta is null)
                    return Resultado<int?>.Fallido(
                        DomainError.Invalid($"La cuenta '{codigo}' del mapeo no existe."));
                if (!cuenta.Posteable)
                    return Resultado<int?>.Fallido(
                        DomainError.BusinessRule($"La cuenta '{codigo}' es agrupadora."));
                if (!cuenta.Activa)
                    return Resultado<int?>.Fallido(
                        DomainError.BusinessRule($"La cuenta '{codigo}' no está activa."));
            }
        }

        var numero = await asientos.SiguienteNumeroAsync(ct);
        var asiento = AsientoContable.Crear(numero, TipoAsiento.Diario, fecha,
            detalle, beneficiario, origen, origenId, grupoTransaccionId);

        foreach (var (debe, haber, monto) in partidas)
        {
            // invertir = asiento de reverso (partidas al espejo).
            asiento.AgregarPartida(debe, invertir ? 0 : monto, invertir ? monto : 0);
            asiento.AgregarPartida(haber, invertir ? monto : 0, invertir ? 0 : monto);
        }

        asiento.Publicar();
        asiento.EstablecerCreadoPor(usuarioId);
        await asientos.AgregarAsync(asiento, ct);
        return numero;
    }
}
