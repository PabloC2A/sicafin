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
    /// <summary>
    /// Una línea del asiento: la operación fija las cuentas por mapeo. <paramref name="CuentaHaberCodigo"/> permite que
    /// la línea acredite una cuenta propia en lugar de la del mapeo (la cuenta de ingreso de un cargo prevalece sobre
    /// la del producto, como en Fineract).
    /// </summary>
    public sealed record Linea(string Operacion, decimal Monto, string? CuentaHaberCodigo = null);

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
        Guid? grupoTransaccionId = null,
        bool soloValidar = false)
    {
        var utiles = lineas.Where(l => l.Monto > 0).ToList();
        if (utiles.Count == 0)
            return (int?)null;

        if (await CandadoDeCierre.VerificarAsync(cierres, sucursalId, fecha, ct) is { } bloqueo)
            return Resultado<int?>.Fallido(bloqueo);

        var partidas = new List<(string Debe, string Haber, decimal Monto)>();
        foreach (var linea in utiles)
        {
            var mapeo = await mapeos.ObtenerAsync(
                linea.Operacion, productoId ?? MapeoContable.Global, ct);
            if (mapeo is null)
                return Resultado<int?>.Fallido(DomainError.BusinessRule(
                    $"No hay mapeo contable para la operación '{linea.Operacion}'. Configúrelo antes de operar."));
            partidas.Add((mapeo.CuentaDebeCodigo, linea.CuentaHaberCodigo ?? mapeo.CuentaHaberCodigo, linea.Monto));
        }

        return await AsentarAsync(asientos, cuentas, periodos, partidas,
            detalle, beneficiario, usuarioId, origenId, origen, fecha, invertir, grupoTransaccionId, soloValidar,
            sucursalId, ct);
    }

    /// <summary>
    /// Asienta un monto entre dos lados: un rol del producto o una actividad financiera de la organización
    /// (p. ej. depósito: fondos del canal debe, control haber; transferencia: pasivo de transferencia debe, control haber).
    /// La cuenta de cada lado se resuelve con <see cref="ResolvedorCuentaContable"/>; si falta, se rechaza.
    /// <paramref name="invertir"/> genera el reverso (débito y crédito intercambiados, como en Fineract).
    /// </summary>
    /// <remarks>
    /// Todavía ninguna operación lo invoca: depósitos, retiros, interés y cargos asientan por código de operación
    /// (DEAH, REAH, INAH, NDAH). Los roles y actividades que se configuran no gobiernan esos asientos hasta que la
    /// fase 5 migre las operaciones; solo las pruebas lo ejercen. La pantalla de configuración debe decirlo.
    /// </remarks>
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

        if (await CandadoDeCierre.VerificarAsync(cierres, sucursalId, fecha, ct) is { } bloqueo)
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
            detalle, beneficiario, usuarioId, origenId, origen, fecha, invertir, grupoTransaccionId, false,
            sucursalId, ct);
    }

    /// <summary>
    /// Asienta partidas ya resueltas a cuentas concretas, con el candado de cierre contable de la agencia y el período de la
    /// fecha. Lo usan los renglones de ahorro, que resuelven cada lado por rol antes de llamar. Con
    /// <paramref name="soloValidar"/> comprueba lo mismo sin crear el asiento.
    /// </summary>
    public static async Task<Resultado<int?>> ContabilizarPartidasAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        ICierreContableRepositorio? cierres,
        Guid? sucursalId,
        IReadOnlyList<(string Debe, string Haber, decimal Monto)> partidas,
        string detalle,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
        CancellationToken ct,
        Guid? grupoTransaccionId = null,
        bool soloValidar = false)
    {
        var utiles = partidas.Where(p => p.Monto > 0).ToList();
        if (utiles.Count == 0)
            return (int?)null;

        if (await CandadoDeCierre.VerificarAsync(cierres, sucursalId, fecha, ct) is { } bloqueo)
            return Resultado<int?>.Fallido(bloqueo);

        return await AsentarAsync(asientos, cuentas, periodos, utiles,
            detalle, null, usuarioId, origenId, origen, fecha, false, grupoTransaccionId, soloValidar,
            sucursalId, ct);
    }

    /// <summary>
    /// El mes que sigue al último período existente se abre solo: es el paso de un mes al siguiente con la aplicación
    /// en marcha (el arranque ya asegura el del mes en curso) y, sin esto, la primera operación del mes rechazaría
    /// toda la caja. Cualquier otro mes sin período (anterior, salteado o lejano) sigue exigiendo apertura explícita:
    /// abrirlo solo permitiría contabilizar por error en meses que nadie ha abierto. Queda en la misma unidad de
    /// trabajo que la operación, así que si la operación se rechaza el período no se crea.
    /// </summary>
    private static async Task<PeriodoContable?> AbrirMesSiguienteAsync(
        IPeriodoRepositorio periodos, DateOnly fecha, string usuarioId, CancellationToken ct)
    {
        var ultimo = await periodos.ObtenerUltimoAsync(ct);
        if (ultimo is null)
            return null;

        var siguiente = new DateOnly(ultimo.Anio, ultimo.Mes, 1).AddMonths(1);
        if (siguiente.Year != fecha.Year || siguiente.Month != fecha.Month)
            return null;

        PeriodoContable nuevo;
        try
        {
            nuevo = PeriodoContable.Crear(fecha.Year, fecha.Month);
        }
        catch (DomainException)
        {
            return null; // Fuera del rango de años que admite un período: se pide abrirlo expresamente.
        }

        nuevo.EstablecerCreadoPor(usuarioId);
        await periodos.AgregarAsync(nuevo, ct);
        return nuevo;
    }

    /// <summary>
    /// Punto único de asiento: período abierto, cuentas posteables y activas,
    /// y un asiento publicado con partidas en el par debe/haber de cada línea.
    /// Con <paramref name="soloValidar"/> comprueba lo mismo y devuelve sin crear el asiento (null): permite a un lote
    /// saber, antes de mover dinero, si un cobro se podría asentar.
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
        bool soloValidar,
        Guid? sucursalId,
        CancellationToken ct)
    {
        var periodo = await periodos.ObtenerAsync(fecha.Year, fecha.Month, ct)
            ?? await AbrirMesSiguienteAsync(periodos, fecha, usuarioId, ct);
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

        if (soloValidar)
            return (int?)null;

        var numero = await asientos.SiguienteNumeroAsync(ct);
        var asiento = AsientoContable.Crear(numero, TipoAsiento.Diario, fecha,
            detalle, beneficiario, origen, origenId, grupoTransaccionId, sucursalId);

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
