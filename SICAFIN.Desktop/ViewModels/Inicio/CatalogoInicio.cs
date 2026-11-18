using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public enum BloqueInicio { Turno, Proyeccion, Socios, Mora, Resumen, Flujo, Ranking }

internal static class CatalogoInicio
{
    public static readonly (BloqueInicio Bloque, string Permiso)[] Bloques =
    [
        (BloqueInicio.Resumen, Permisos.InicioInstitucional),
        (BloqueInicio.Turno, Permisos.AhorrosOperar),
        (BloqueInicio.Proyeccion, Permisos.AhorrosOperar),
        (BloqueInicio.Socios, Permisos.ClientesConsultar),
        (BloqueInicio.Mora, Permisos.CreditosConsultar),
        (BloqueInicio.Flujo, Permisos.InicioInstitucional),
        (BloqueInicio.Ranking, Permisos.InicioMayoresAhorros),
    ];

}
