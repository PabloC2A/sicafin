using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public enum BloqueInicio { Turno, Proyeccion, Socios, Mora, Resumen, Flujo, Ranking, Vencimientos, SupervisionCaja }

internal sealed record GrupoAccesoInicio(string Permiso, string Titulo, string Indicadores,
    string Alcance, IReadOnlyList<BloqueInicio> Bloques);

internal static class CatalogoInicio
{
    public static IReadOnlyList<GrupoAccesoInicio> Grupos { get; } =
    [
        new(Permisos.InicioInstitucional, "Resumen y flujo institucional",
            "Ahorros, capital pendiente, desembolsos del mes y flujo de caja.",
            "Incluye datos de todas las agencias.", [BloqueInicio.Resumen, BloqueInicio.Flujo]),
        new(Permisos.AhorrosOperar, "Mi caja y proyección",
            "Turno propio, saldo, aviso de cierre y estimación a siete días.",
            "También permite operar ahorros.", [BloqueInicio.Turno, BloqueInicio.Proyeccion]),
        new(Permisos.ClientesConsultar, "Socios",
            "Socios activos, altas del período y composición del padrón.",
            "También permite consultar el padrón.", [BloqueInicio.Socios]),
        new(Permisos.CreditosConsultar, "Mora y próximos vencimientos",
            "Deuda en mora y cuotas que vencen en los próximos siete días.",
            "Los vencimientos se limitan a la agencia vinculada, salvo con permiso institucional.",
            [BloqueInicio.Mora, BloqueInicio.Vencimientos]),
        new(Permisos.InicioSupervisionCaja, "Supervisión de caja",
            "Conteo de turnos abiertos y turnos pendientes de días anteriores.",
            "Solo lectura de la agencia vinculada al usuario.", [BloqueInicio.SupervisionCaja]),
        new(Permisos.InicioMayoresAhorros, "Mayores ahorros",
            "Nombres y saldos de los cinco socios con mayor ahorro.",
            "Acceso a datos financieros identificados.", [BloqueInicio.Ranking])
    ];

    public static IReadOnlyList<(BloqueInicio Bloque, string Permiso)> Bloques { get; } = Grupos
        .SelectMany(grupo => grupo.Bloques.Select(bloque => (bloque, grupo.Permiso))).ToArray();

    public static bool AfectaInicio(string permiso) =>
        Grupos.Any(grupo => string.Equals(grupo.Permiso, permiso, StringComparison.OrdinalIgnoreCase));
}
