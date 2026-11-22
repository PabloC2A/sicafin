using System.Collections.Generic;
using System;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;
using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Permiso (matriz RBAC de <see cref="Permisos"/>) que exige cada ruta del Shell.
/// Es la cara de presentación del RBAC: oculta del sidebar y bloquea la navegación a
/// pantallas no autorizadas. La barrera real está en el pipeline
/// (AutorizacionBehavior), que rechaza el comando aunque la UI fallara.
/// Solo las rutas declaradas expresamente en <see cref="SoloSesion"/> omiten un
/// permiso granular. Una ruta desconocida se deniega por defecto.
/// </summary>
public static class PermisosPorRuta
{
    private static readonly string[] Captaciones =
    [
        Rutas.Ahorros, Rutas.AperturaAhorro, Rutas.SolicitudesAhorro, Rutas.TransferenciaAhorro,
        Rutas.DepositoAhorro, Rutas.RetiroAhorro, Rutas.MantenimientoAhorro, Rutas.Aportes,
        Rutas.AperturaAporte, Rutas.CompraCertificados, Rutas.CierreAporte,
        Rutas.DepositoPlazoFijo, Rutas.PagosPlazoFijo
    ];
    private static readonly string[] Caja = [Rutas.TurnoCaja, Rutas.ArqueoCaja, Rutas.HistorialTurnos];
    private static readonly string[] Administracion = [Rutas.UsuariosSistema, Rutas.Organizacion, Rutas.Sistema, Rutas.Productos];

    private static readonly Dictionary<string, string[]> Portadas = new(StringComparer.OrdinalIgnoreCase)
    {
        [Rutas.MenuSocios] = [Rutas.Socios, Rutas.RegistrarSocio, Rutas.FichaSocio],
        [Rutas.MenuPrestamos] = [Rutas.Creditos, Rutas.SolicitudCredito, Rutas.CobroCredito,
            Rutas.AprobacionCredito, Rutas.DesembolsoCredito, Rutas.CarteraCredito],
        [Rutas.MenuAhorros] = Captaciones,
        [Rutas.MenuAportes] = Captaciones,
        [Rutas.MenuDPF] = Captaciones,
        [Rutas.MenuVentanilla] = Caja,
        [Rutas.Caja] = Caja,
        [Rutas.MenuProductos] = [Rutas.ProductosCredito, Rutas.ProductosAhorro, Rutas.ProductosAporte],
        [Rutas.MenuPuntosCaja] = Administracion,
        [Rutas.MenuCatalogos] = Administracion,
        [Rutas.Administracion] = Administracion,
        [Rutas.Contabilidad] = [Rutas.LibroDiario, Rutas.AsientoManual, Rutas.Balance, Rutas.PlanCuentas,
            Rutas.ResumenesAnuales, Rutas.CierresContables, Rutas.PeriodoContable],
        [Rutas.Organizacion] = [Rutas.Sucursales, Rutas.Personal, Rutas.TerminalesCaja],
        [Rutas.Sistema] = [Rutas.RolesPermisos, Rutas.ConfiguracionGeneral, Rutas.Respaldos],
    };

    internal static bool EsPortada(string ruta) => Portadas.ContainsKey(ruta);

    private static readonly HashSet<string> SoloSesion = new(StringComparer.OrdinalIgnoreCase)
    {
        Rutas.Inicio,
        Rutas.CentroNotificaciones,
        Rutas.CambiarClave,
    };

    private static readonly Dictionary<string, string> Requeridos = new(StringComparer.OrdinalIgnoreCase)
    {
        // Socios
        [Rutas.Socios] = Permisos.ClientesConsultar,
        [Rutas.Clientes] = Permisos.ClientesConsultar,
        [Rutas.PadronClientes] = Permisos.ClientesConsultar,
        [Rutas.FichaSocio] = Permisos.ClientesConsultar,
        [Rutas.FichaCliente] = Permisos.ClientesConsultar,
        [Rutas.ActualizarCliente] = Permisos.ClientesConsultar,
        [Rutas.RegistrarSocio] = Permisos.ClientesCrear,
        [Rutas.RegistrarCliente] = Permisos.ClientesCrear,
        [Rutas.EditarSocio] = Permisos.ClientesEditar,

        // Captaciones: consulta vs operación de ventanilla
        [Rutas.Ahorros] = Permisos.AhorrosConsultar,
        [Rutas.PagosPlazoFijo] = Permisos.AhorrosConsultar,
        [Rutas.Aportes] = Permisos.AhorrosConsultar,
        [Rutas.AperturaAhorro] = Permisos.AhorrosOperar,
        [Rutas.SolicitudesAhorro] = Permisos.AhorrosConsultar,
        [Rutas.TransferenciaAhorro] = Permisos.AhorrosOperar,
        [Rutas.DepositoAhorro] = Permisos.AhorrosOperar,
        [Rutas.RetiroAhorro] = Permisos.AhorrosOperar,
        [Rutas.MantenimientoAhorro] = Permisos.AhorrosOperar,
        [Rutas.LiquidacionAhorro] = Permisos.AhorrosOperar,
        [Rutas.DepositoPlazoFijo] = Permisos.AhorrosOperar,
        [Rutas.InteresAnticipado] = Permisos.AhorrosOperar,
        [Rutas.AperturaAporte] = Permisos.AhorrosOperar,
        [Rutas.CompraCertificados] = Permisos.AhorrosOperar,
        [Rutas.CierreAporte] = Permisos.AhorrosOperar,
        [Rutas.LiquidacionAporte] = Permisos.AhorrosOperar,
        [Rutas.ExcedentesAporte] = Permisos.ContabilidadRegistrar,

        // Créditos
        [Rutas.Creditos] = Permisos.CreditosConsultar,
        [Rutas.Prestamos] = Permisos.CreditosConsultar,
        [Rutas.CarteraCredito] = Permisos.CreditosConsultar,
        [Rutas.Restructuracion] = Permisos.CreditosConsultar,
        [Rutas.CobranzaRecuperacion] = Permisos.CreditosConsultar,
        [Rutas.SolicitudCredito] = Permisos.CreditosSolicitar,
        [Rutas.NuevoCredito] = Permisos.CreditosSolicitar,
        [Rutas.AprobacionCredito] = Permisos.CreditosAprobar,
        [Rutas.DesembolsoCredito] = Permisos.CreditosDesembolsar,
        [Rutas.CobroCredito] = Permisos.AhorrosOperar,
        [Rutas.AjustesCobranzaCredito] = Permisos.CreditosAprobar,

        // Ventanilla / caja
        [Rutas.TurnoCaja] = Permisos.AhorrosOperar,
        [Rutas.AperturaTurno] = Permisos.AhorrosOperar,
        [Rutas.ArqueoCaja] = Permisos.AhorrosOperar,
        [Rutas.HistorialTurnos] = Permisos.AhorrosOperar,

        // Contabilidad y reportes
        [Rutas.LibroDiario] = Permisos.ContabilidadConsultar,
        [Rutas.Balance] = Permisos.ContabilidadConsultar,
        [Rutas.PlanCuentas] = Permisos.ContabilidadConsultar,
        [Rutas.AsientoManual] = Permisos.ContabilidadRegistrar,
        [Rutas.PeriodoContable] = Permisos.ContabilidadCerrar,
        [Rutas.CierresContables] = Permisos.ContabilidadConsultar,
        [Rutas.ResumenesAnuales] = Permisos.ContabilidadConsultar,
        [Rutas.Respaldos] = Permisos.AdminUsuarios,
        [Rutas.Reportes] = Permisos.ReportesVer,

        // Administración
        [Rutas.Seguridad] = Permisos.AdminUsuarios,
        [Rutas.UsuariosSistema] = Permisos.AdminUsuarios,
        [Rutas.Personal] = Permisos.AdminUsuarios,
        [Rutas.RolesPermisos] = Permisos.AdminRoles,
        [Rutas.Productos] = Permisos.CatalogosGestionar,
        [Rutas.ProductosCredito] = Permisos.CatalogosGestionar,
        [Rutas.ProductosAhorro] = Permisos.CatalogosGestionar,
        [Rutas.ProductosAporte] = Permisos.CatalogosGestionar,
        [Rutas.TerminalesCaja] = Permisos.CatalogosGestionar,
        [Rutas.Sucursales] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosCargos] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosMediosPago] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosCalendario] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosRiesgo] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosProcesos] = Permisos.CatalogosGestionar,
        [Rutas.CatalogosFinancieros] = Permisos.CatalogosGestionar,
        [Rutas.ServiciosExternos] = Permisos.CatalogosGestionar,
        [Rutas.ConfiguracionGeneral] = Permisos.CatalogosGestionar,
    };

    /// <summary>Permiso principal declarado para la ruta. PuedeNavegar evalúa las condiciones de acceso completas.</summary>
    public static string? Requerido(string ruta)
        => Requeridos.TryGetValue(ruta, out var permiso) ? permiso : null;

    public static bool PuedeNavegar(string ruta, Func<string, bool> tienePermiso)
    {
        ArgumentNullException.ThrowIfNull(tienePermiso);
        if (string.IsNullOrWhiteSpace(ruta)) return false;
        if (string.Equals(ruta, Rutas.AjustesCobranzaCredito, StringComparison.OrdinalIgnoreCase))
            return tienePermiso(Permisos.CreditosAprobar) && tienePermiso(Permisos.CreditosConsultar);
        if (string.Equals(ruta, Rutas.CobroCredito, StringComparison.OrdinalIgnoreCase))
            return tienePermiso(Permisos.AhorrosOperar) && tienePermiso(Permisos.CreditosConsultar);
        if (string.Equals(ruta, Rutas.DepositoAhorro, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ruta, Rutas.RetiroAhorro, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ruta, Rutas.TransferenciaAhorro, StringComparison.OrdinalIgnoreCase)
            || string.Equals(ruta, Rutas.CompraCertificados, StringComparison.OrdinalIgnoreCase))
            return tienePermiso(Permisos.AhorrosOperar) && tienePermiso(Permisos.AhorrosConsultar);
        if (Requerido(ruta) is { } permiso) return tienePermiso(permiso);
        if (Portadas.TryGetValue(ruta, out var destinos))
            return Array.Exists(destinos, destino => PuedeNavegar(destino, tienePermiso));
        return SoloSesion.Contains(ruta);
    }
}
