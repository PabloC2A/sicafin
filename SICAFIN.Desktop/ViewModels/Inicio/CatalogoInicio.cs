using Material.Icons;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.ViewModels.Navigation;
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

    public static readonly LandingLink[] Accesos =
    [
        new("Ventanilla", "Turno y operaciones", MaterialIconKind.CashRegister, Rutas.TurnoCaja),
        new("Cobrar cuota", "Pago del crédito", MaterialIconKind.CashCheck, Rutas.CobroCredito),
        new("Registrar socio", "Nuevo registro", MaterialIconKind.AccountPlusOutline, Rutas.RegistrarSocio),
        new("Solicitar crédito", "Nueva solicitud", MaterialIconKind.CreditCardPlusOutline, Rutas.SolicitudCredito),
        new("Ver socios", "Padrón", MaterialIconKind.AccountGroupOutline, Rutas.Socios),
        new("Ver cartera", "Seguimiento de créditos", MaterialIconKind.Finance, Rutas.CarteraCredito),
        new("Contabilidad", "Registros y cierres", MaterialIconKind.Calculator, Rutas.Contabilidad),
        new("Reportes", "Documentos y exportaciones", MaterialIconKind.FileChartOutline, Rutas.Reportes),
        new("Administración", "Configuración", MaterialIconKind.CogOutline, Rutas.Administracion),
    ];
}
