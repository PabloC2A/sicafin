using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Puente de contabilización automática (= acc_gl_journal_entry generado
/// desde la operación, como en Fineract). Resuelve cada línea por
/// MapeoContable (producto → global) y crea UN asiento balanceado con
/// Origen = código de operación. No guarda: el llamador confirma todo en
/// la misma unidad de trabajo.
///
/// Reglas de tolerancia: sin mapeo o con período cerrado, la operación de
/// caja SIGUE (devuelve null; el asiento queda para registro manual).
/// Con candado por agencia (CierreContable) la regla es dura: si la fecha
/// valor está bloqueada se devuelve error para que ventanilla no contabilice
/// en fecha cerrada. Mapeo a cuenta inexistente/inactiva/agrupadora SÍ falla.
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

        if (cierres is not null && sucursalId.HasValue && sucursalId.Value != Guid.Empty)
        {
            var ultimo = await cierres.UltimoCierreAsync(sucursalId.Value, ct);
            if (ultimo is not null && ultimo.Bloquea(fecha))
                return Resultado<int?>.Fallido(
                    DomainError.BusinessRule(
                        $"La fecha valor {fecha:yyyy-MM-dd} está bloqueada por el cierre contable del {ultimo.FechaCierre:yyyy-MM-dd}."));
        }

        var pares = new List<(MapeoContable Mapeo, decimal Monto)>();
        foreach (var linea in utiles)
        {
            var mapeo = await mapeos.ObtenerAsync(
                linea.Operacion, productoId ?? MapeoContable.Global, ct);
            if (mapeo is not null)
                pares.Add((mapeo, linea.Monto));
        }

        if (pares.Count == 0)
            return (int?)null;

        var periodo = await periodos.ObtenerAsync(fecha.Year, fecha.Month, ct);
        if (periodo is null || !periodo.Abierto)
            return (int?)null;

        foreach (var (mapeo, _) in pares)
        {
            foreach (var codigo in new[] { mapeo.CuentaDebeCodigo, mapeo.CuentaHaberCodigo })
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

        foreach (var (mapeo, monto) in pares)
        {
            // invertir = asiento de reverso (partidas al espejo).
            asiento.AgregarPartida(mapeo.CuentaDebeCodigo, invertir ? 0 : monto, invertir ? monto : 0);
            asiento.AgregarPartida(mapeo.CuentaHaberCodigo, invertir ? monto : 0, invertir ? 0 : monto);
        }

        asiento.Publicar();
        asiento.EstablecerCreadoPor(usuarioId);
        await asientos.AgregarAsync(asiento, ct);
        return numero;
    }
}
