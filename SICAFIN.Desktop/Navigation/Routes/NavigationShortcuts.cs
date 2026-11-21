using System;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Creditos;

namespace SICAFIN.Desktop.Navigation.Routes;

/// <summary>
/// Atajos de navegación a las pantallas más usadas, en un solo lugar.
/// Cambiar una ruta o sus parámetros aquí aplica a todas las pantallas.
/// </summary>
public static class NavigationShortcuts
{
    public static void IrACreditos(this NavigationStore store, Guid? creditoId = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.Prestamos, creditoId.HasValue ? new CreditoParams(creditoId.Value) : null);
    }

    public static void IrAAhorros(this NavigationStore store, string? numeroCuenta = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.Ahorros, numeroCuenta);
    }

    public static void IrAAportes(this NavigationStore store, Guid? socioId = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.Aportes, socioId);
    }

    public static void IrATurno(this NavigationStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.TurnoCaja);
    }

    public static void IrAFichaSocio(this NavigationStore store, Guid socioId)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.FichaSocio, socioId);
    }

    public static void IrASocios(this NavigationStore store, SociosPadronContext? contexto = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SolicitarNavegacion(Rutas.Socios, contexto);
    }
}
