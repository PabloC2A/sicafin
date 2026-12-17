using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio;

/// <summary>Acceso a una sección o a una pantalla autorizada.</summary>
public sealed record AccesoSeccion(
    string Titulo,
    IPantalla? Pantalla = null,
    MaterialIconKind? IconoExplicito = null,
    Action? AccionAlAbrir = null)
{
    /// <summary>Icono institucional compartido por las portadas y los menús.</summary>
    public MaterialIconKind Icono => IconoExplicito ?? (Titulo == "Créditos atrasados"
        ? MaterialIconKind.Finance
        : Pantalla is { } pantalla
            ? RegistroDescriptoresPantallas.ObtenerIcono(pantalla.GetType())
            : Titulo switch
            {
                "Institución" or "Organización" or "Gobierno" => MaterialIconKind.OfficeBuildingOutline,
                "Caja y ventanilla" => MaterialIconKind.CashRegister,
                "Créditos" => MaterialIconKind.CreditCardOutline,
                "Contabilidad" or "Registro y cierre" => MaterialIconKind.BookSearchOutline,
                "Tesorería" => MaterialIconKind.BankOutline,
                "Riesgo de cartera" or "Cumplimiento" or "Privacidad y seguridad" => MaterialIconKind.ShieldCheckOutline,
                "Historial de auditoría" => MaterialIconKind.History,
                "Auditoría interna" => MaterialIconKind.ScaleBalance,
                "Reportes" => MaterialIconKind.FileChartOutline,
                "Usuarios" or "Socios" => MaterialIconKind.AccountGroupOutline,
                "Productos" or "Ahorros" => MaterialIconKind.PiggyBankOutline,
                _ => MaterialIconKind.CogOutline,
            });
}

/// <summary>Portada de un nivel de navegación; no posee formularios de captura.</summary>
public sealed record PortadaSeccion(string Titulo, string Ruta, IReadOnlyList<AccesoSeccion> Accesos);

/// <summary>Entrada de navegación o acceso frecuente mostrado en la barra lateral.</summary>
public sealed record ElementoMenuLateral(
    string Clave,
    string Titulo,
    MaterialIconKind Icono,
    string? Seccion = null,
    IPantalla? Pantalla = null,
    bool Seleccionado = false);

public sealed partial class MainWindowViewModel
{
    /// <summary>Portada de navegación abierta en la región de contenido.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarPantallaActiva), nameof(ComandoGuiaPagina))]
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion), nameof(EsModuloContabilidad), nameof(EsModuloReportes), nameof(EsModuloAdministracion))]
    [NotifyPropertyChangedFor(nameof(AccesosRapidosBarraLateral), nameof(ElementosMenuLateral))]
    public partial PortadaSeccion? SeccionAbierta { get; private set; }

    /// <summary>Indica si se muestra la vista funcional en lugar de la portada.</summary>
    public bool MostrarPantallaActiva => SeccionAbierta is null;

    private static readonly Dictionary<string, string> PadresSeccion = new(StringComparer.Ordinal)
    {
        ["Institución"] = "Inicio",
        ["Socios"] = "Institución",
        ["Créditos"] = "Institución",
        ["Ahorros"] = "Institución",
        ["Caja y ventanilla"] = "Institución",
        ["Gobierno"] = "Institución",
        ["Cumplimiento"] = "Institución",
        ["Privacidad y seguridad"] = "Institución",
        ["Historial de auditoría"] = "Institución",
        ["Auditoría interna"] = "Institución",
        ["Contabilidad"] = "Inicio",
        ["Registro y cierre"] = "Contabilidad",
        ["Tesorería"] = "Contabilidad",
        ["Riesgo de cartera"] = "Contabilidad",
        ["Reportes"] = "Inicio",
        ["Administración"] = "Inicio",
        ["Usuarios"] = "Administración",
        ["Organización"] = "Administración",
        ["Sistema"] = "Administración",
        ["Catálogos"] = "Sistema",
        ["Productos"] = "Administración",
    };

    [RelayCommand]
    private void AbrirSeccion(string? seccion)
    {
        if (!EstaAutenticado || seccion is null || (seccion != "Inicio" && !PadresSeccion.ContainsKey(seccion)))
        {
            return;
        }

        var accesos = ObtenerAccesosSeccion(seccion);
        if (seccion != "Inicio" && accesos.Count == 0)
        {
            return;
        }

        var ruta = seccion;
        for (var nivel = seccion; PadresSeccion.TryGetValue(nivel, out var padre); nivel = padre)
        {
            ruta = $"{padre} › {ruta}";
        }

        SeccionAbierta = new(seccion, ruta, accesos);
    }

    [RelayCommand]
    private void AbrirAccesoSeccion(AccesoSeccion? acceso)
    {
        if (!EstaAutenticado || acceso is null)
        {
            return;
        }

        if (acceso.Pantalla is { } pantalla)
        {
            AbrirPantalla(pantalla);
            acceso.AccionAlAbrir?.Invoke();
        }
        else
        {
            AbrirSeccion(acceso.Titulo);
        }
    }

    internal IReadOnlyList<AccesoSeccion> ObtenerAccesosSeccion(string seccion)
    {
        var hojas = RegistroDescriptoresPantallas.FiltrarPorSeccion(Pantallas, seccion);
        if (string.Equals(seccion, "Socios", StringComparison.Ordinal))
        {
            return ObtenerAccesosSocios(hojas);
        }

        if (string.Equals(seccion, "Reportes", StringComparison.Ordinal))
        {
            var reportes = hojas.Select(p => new AccesoSeccion(p.Titulo, p)).ToList();
            if (AccesoCreditosAtrasadosReportes is { } creditosAtrasados)
            {
                reportes.Add(new AccesoSeccion("Créditos atrasados", creditosAtrasados));
            }

            return reportes;
        }

        return [.. hojas.Select(p => new AccesoSeccion(p.Titulo, p)),
            .. PadresSeccion.Where(par => par.Value == seccion && ObtenerAccesosSeccion(par.Key).Count > 0)
                .Select(par => new AccesoSeccion(par.Key))];
    }

    private static List<AccesoSeccion> ObtenerAccesosSocios(IReadOnlyList<IPantalla> hojas)
    {
        var resultado = new List<AccesoSeccion>();
        foreach (var pantalla in hojas)
        {
            if (pantalla is not PantallaSociosViewModel socios)
            {
                resultado.Add(new AccesoSeccion(pantalla.Titulo, pantalla));
                continue;
            }

            resultado.Add(new AccesoSeccion(
                "Lista de socios",
                socios,
                MaterialIconKind.AccountMultipleOutline,
                () => socios.NavegarVistaDirecta(null)));

            if (socios.PuedeGestionarPersona)
            {
                resultado.Add(new AccesoSeccion(
                    "Ficha de socio",
                    socios,
                    MaterialIconKind.CardAccountDetailsOutline,
                    () => socios.NavegarVistaDirecta(0)));
            }

            if (socios.PuedeAdmitirSocio)
            {
                resultado.Add(new AccesoSeccion(
                    "Admisión de socio",
                    socios,
                    MaterialIconKind.AccountCheckOutline,
                    () => socios.NavegarVistaDirecta(1)));
            }

            if (socios.PuedeDarDeBajaSocio)
            {
                resultado.Add(new AccesoSeccion(
                    "Baja de socio",
                    socios,
                    MaterialIconKind.AccountRemoveOutline,
                    () => socios.NavegarVistaDirecta(2)));
            }

            if (socios.PuedeVerLiquidacion)
            {
                resultado.Add(new AccesoSeccion(
                    "Liquidación de haberes",
                    socios,
                    MaterialIconKind.CashMultiple,
                    () => socios.NavegarVistaDirecta(3)));
            }
        }

        return resultado;
    }
}
