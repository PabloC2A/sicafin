using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    internal const string IdRecorridoPrincipal = "principal";
    internal const string IdRecorridoCaja = "preparar-caja";

    internal static string IdGuiaPantalla(Type tipo) => $"pantalla-{tipo.Name}";

    internal static IReadOnlyList<GrupoGuia> CrearGrupos(IReadOnlyList<IPantalla> pantallas, ContextoSesionCliente? contexto)
    {
        if (contexto is null || contexto.UsuarioId == Guid.Empty)
        {
            return [];
        }

        var autorizadas = pantallas
            .Where(pantalla => RegistroDescriptoresPantallas.Obtener(pantalla.GetType()) is { ModuloMenu: not ModuloMenuSuperior.Ninguno }
                && RegistroDescriptoresPantallas.PuedeAcceder(pantalla, contexto))
            .DistinctBy(pantalla => pantalla.GetType())
            .ToArray();
        var tiposAutorizados = autorizadas.Select(pantalla => pantalla.GetType()).ToHashSet();
        var grupos = new List<GrupoGuia> { CrearRecorridoPrincipal(autorizadas) };

        foreach (var modulo in new[] { ModuloMenuSuperior.Institucion, ModuloMenuSuperior.Contabilidad,
            ModuloMenuSuperior.Reportes, ModuloMenuSuperior.Administracion })
        {
            foreach (var pantalla in RegistroDescriptoresPantallas.FiltrarPorModulo(autorizadas, modulo))
            {
                var tipo = pantalla.GetType();
                if (ParaTipo(tipo) is not { } guia)
                {
                    continue;
                }

                var pasos = guia.Pasos.Select(paso => paso with { TipoPantalla = paso.TipoPantalla ?? tipo })
                    .Where(paso => paso.TipoPantalla is { } destino && tiposAutorizados.Contains(destino))
                    .ToArray();
                if (pasos.Length > 0)
                {
                    grupos.Add(new GrupoGuia(IdGuiaPantalla(tipo), NombreModulo(modulo),
                        guia.Titulo, $"Conozca las opciones de {pantalla.Titulo}.", pasos));
                }
            }
        }

        var configurarCaja = grupos.FirstOrDefault(grupo => grupo.Id == IdGuiaPantalla(typeof(PantallaCajasViewModel)));
        var operarCaja = grupos.FirstOrDefault(grupo => grupo.Id == IdGuiaPantalla(typeof(PantallaTurnosCajaViewModel)));
        if (configurarCaja is not null && operarCaja is not null)
        {
            AgregarRecorrido(IdRecorridoCaja, "Preparar y operar una caja",
                "Conozca la configuración, apertura, operaciones y supervisión disponibles para su sesión.",
                typeof(PantallaCajasViewModel), typeof(PantallaTurnosCajaViewModel),
                typeof(PantallaCobrosVentanillaViewModel), typeof(PantallaMovimientosBovedaViewModel),
                typeof(PantallaSupervisionCajaViewModel));
        }

        AgregarRecorrido("flujo-socios", "Flujo de socios", "Recorra el padrón, la ficha y las gestiones de socios disponibles.",
            typeof(PantallaSociosViewModel), typeof(PantallaFichaSocioViewModel), typeof(PantallaAdmisionSocioViewModel),
            typeof(PantallaConsentimientoViewModel), typeof(PantallaLiquidacionHaberesViewModel), typeof(PantallaMultasSociosViewModel));
        AgregarRecorrido("flujo-creditos", "Flujo de créditos", "Conozca la solicitud, el comité y el seguimiento de créditos autorizados.",
            typeof(PantallaListadoCreditoViewModel), typeof(PantallaSolicitudCreditoViewModel), typeof(PantallaComiteYDesembolsoViewModel),
            typeof(PantallaGarantiasYGarantesViewModel), typeof(PantallaCobranzaYPrecancelacionViewModel));
        AgregarRecorrido("ahorros-aportes", "Ahorros y aportes", "Conozca la apertura, las operaciones, los bloqueos y la recaudación disponibles.",
            typeof(PantallaAperturaAhorroViewModel), typeof(PantallaOperacionesAhorroViewModel),
            typeof(PantallaBloqueosCuentaViewModel), typeof(PantallaRecaudacionCompuestaViewModel));

        return grupos.AsReadOnly();

        void AgregarRecorrido(string id, string titulo, string descripcion, params Type[] tipos)
        {
            var disponibles = tipos.Select(tipo => grupos.FirstOrDefault(g => g.Id == IdGuiaPantalla(tipo)))
                .OfType<GrupoGuia>().ToArray();
            if (disponibles.Length >= 2)
            {
                grupos.Insert(1, new GrupoGuia(id, "Institución", titulo, descripcion,
                    disponibles.SelectMany(grupo => grupo.Pasos).ToArray()));
            }
        }
    }

    private static GrupoGuia CrearRecorridoPrincipal(IReadOnlyList<IPantalla> autorizadas)
    {
        var pasos = new List<PasoGuia>
        {
            new("Inicio", "Regrese al inicio para consultar el resumen y los accesos disponibles para su sesión.",
                Ancla: "BotonInicioBarraLateral"),
        };

        if (TieneModulo(ModuloMenuSuperior.Institucion))
        {
            pasos.Add(new("Institución", "Consulte las opciones de socios, ahorros, caja, créditos y otras áreas habilitadas para usted.",
                Ancla: "MenuInstitucion"));
        }

        if (TieneModulo(ModuloMenuSuperior.Contabilidad))
        {
            pasos.Add(new("Contabilidad", "Acceda al registro contable, los cierres y las consultas disponibles según sus permisos.",
                Ancla: "MenuContabilidad"));
        }

        if (TieneModulo(ModuloMenuSuperior.Reportes) || autorizadas.Any(pantalla => pantalla is PantallaCobranzaYPrecancelacionViewModel))
        {
            pasos.Add(new("Reportes", "Abra las consultas y reportes disponibles para su sesión.",
                Ancla: "MenuReportes"));
        }

        if (TieneModulo(ModuloMenuSuperior.Administracion))
        {
            pasos.Add(new("Administración", "Consulte las opciones autorizadas de seguridad, organización, configuración y productos.",
                Ancla: "MenuAdministracion"));
        }

        pasos.AddRange(
        [
            new("Búsqueda global", "Encuentre rápidamente las pantallas disponibles. También puede abrir la búsqueda con Ctrl+K.",
                Ancla: "AbrirBusquedaGlobal"),
            new("Apariencia y Mi cuenta", "Revise las opciones de su cuenta y elija el tema de la aplicación.",
                Ancla: "MenuMiCuenta"),
            new("Menú lateral", "Expanda o contraiga la barra lateral para acceder al inicio y a sus opciones de navegación.",
                Ancla: "AlternarMenuLateral"),
        ]);

        return new GrupoGuia(IdRecorridoPrincipal, "Inicio", "Pantalla principal y cabecera",
            "Conozca la navegación y las herramientas principales de SICAFIN.", pasos.AsReadOnly());

        bool TieneModulo(ModuloMenuSuperior modulo) => RegistroDescriptoresPantallas.FiltrarPorModulo(autorizadas, modulo).Count > 0;
    }

    private static string NombreModulo(ModuloMenuSuperior modulo) => modulo switch
    {
        ModuloMenuSuperior.Institucion => "Institución",
        ModuloMenuSuperior.Contabilidad => "Contabilidad",
        ModuloMenuSuperior.Reportes => "Reportes",
        ModuloMenuSuperior.Administracion => "Administración",
        _ => "Inicio",
    };
}
