using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Punto único de asiento de las operaciones automáticas. Cada módulo (ahorro, cartera, aportes) resuelve las cuentas de
/// sus partidas por el rol de su producto o por una actividad financiera de la organización y las entrega ya resueltas;
/// aquí se aplican las reglas comunes: candado de cierre de la agencia, período abierto y cuentas posteables y activas.
/// No guarda: el llamador confirma todo en la misma unidad de trabajo.
///
/// Regla dura ("todo debe cuadrar"): si la operación mueve dinero y no puede asentarse —sin cuenta para un rol, sin
/// período, período cerrado, fecha bloqueada por CierreContable o cuenta inexistente/inactiva/agrupadora—, se RECHAZA y no
/// se mueve dinero sin asiento. Solo devuelve null cuando no hay monto que asentar.
/// </summary>
internal static class Contabilizador
{
    /// <summary>
    /// Asienta partidas ya resueltas a cuentas concretas, con el candado de cierre contable de la agencia y el período de la
    /// fecha. Cada partida es una pareja débito/crédito del mismo monto. Con <paramref name="soloValidar"/> comprueba lo
    /// mismo sin crear el asiento.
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
            detalle, usuarioId, origenId, origen, fecha, grupoTransaccionId, soloValidar, sucursalId, ct);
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
    /// Período abierto, cuentas posteables y activas, y un asiento publicado con partidas en el par debe/haber de cada
    /// línea.
    /// Con <paramref name="soloValidar"/> comprueba lo mismo y devuelve sin crear el asiento (null): permite a un lote
    /// saber, antes de mover dinero, si un cobro se podría asentar.
    /// </summary>
    private static async Task<Resultado<int?>> AsentarAsync(
        IAsientoRepositorio asientos,
        ICuentaContableRepositorio cuentas,
        IPeriodoRepositorio periodos,
        IReadOnlyList<(string Debe, string Haber, decimal Monto)> partidas,
        string detalle,
        string usuarioId,
        Guid origenId,
        string origen,
        DateOnly fecha,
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
            detalle, null, origen, origenId, grupoTransaccionId, sucursalId);

        foreach (var (debe, haber, monto) in partidas)
        {
            asiento.AgregarPartida(debe, monto, 0);
            asiento.AgregarPartida(haber, 0, monto);
        }

        asiento.Publicar();
        asiento.EstablecerCreadoPor(usuarioId);
        await asientos.AgregarAsync(asiento, ct);
        return numero;
    }
}
