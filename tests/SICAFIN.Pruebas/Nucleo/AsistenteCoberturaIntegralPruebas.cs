using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;
using Xunit;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class AsistenteCoberturaIntegralPruebas(ITestOutputHelper salida)
{
    [Fact]
    public Task TodosLosPasosDePantallasNavegablesTienenUnObjetivoExistente() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
            var catalogo = new CatalogoPantallas(canal);
            var localizador = new LocalizadorVistas();
            List<string> faltantes = [];
            var pantallas = 0;
            var pasos = 0;
            try
            {
                foreach (var pantalla in catalogo.Pantallas)
                {
                    if (RegistroDescriptoresPantallas.Obtener(pantalla.GetType()) is not { ModuloMenu: not ModuloMenuSuperior.Ninguno })
                    {
                        continue;
                    }

                    if (GuiasEscritorio.Para(pantalla) is not { } guia)
                    {
                        faltantes.Add($"{pantalla.GetType().Name}: sin guía registrada.");
                        continue;
                    }

                    ++pantallas;
                    var vista = Assert.IsAssignableFrom<Control>(localizador.Build(pantalla));
                    vista.DataContext = pantalla;
                    var controles = vista.GetLogicalDescendants().OfType<Control>()
                        .Concat(vista.GetVisualDescendants().OfType<Control>()).Distinct().ToArray();

                    foreach (var paso in guia.Pasos)
                    {
                        ++pasos;
                        var anclaValida = paso.Ancla is { } ancla && (vista.FindControl<Control>(ancla) is not null || controles.Any(c => c.Name == ancla));
                        var nombreValido = paso.NombreObjetivo is { } nombre
                            && controles.Any(control => AutomationProperties.GetName(control) == nombre
                                || control is CampoBusqueda busqueda && busqueda.MarcadorPosicion == nombre
                                || control is EncabezadoPagina encabezado
                                    && (encabezado.TextoAccionPrimaria == nombre || encabezado.TextoAccionSecundaria == nombre
                                        || (nombre == "Actualizar datos" && encabezado.ComandoRecargar is not null)));
                        if (!anclaValida && !nombreValido)
                        {
                            faltantes.Add($"{pantalla.GetType().Name}: {paso.Titulo} ({paso.Ancla ?? paso.NombreObjetivo})");
                        }

                        if (pantalla is PantallaConciliacionBancariaViewModel && paso == guia.Pasos[0])
                        {
                            var objetivo = paso.Ancla is { } id ? vista.FindControl<Control>(id)
                                : controles.FirstOrDefault(c => AutomationProperties.GetName(c) == paso.NombreObjetivo);
                            if (objetivo is not SelectorBuscable)
                            {
                                faltantes.Add("La conciliación no señala un selector de cuenta.");
                            }
                        }
                    }
                }

                salida.WriteLine($"Pantallas con guía: {pantallas}; pasos: {pasos}.");
                Assert.NotEqual(0, pantallas);
                Assert.True(faltantes.Count is 0, string.Join(Environment.NewLine, faltantes));
            }
            finally
            {
                foreach (var pantalla in catalogo.Pantallas.OfType<IDisposable>())
                {
                    pantalla.Dispose();
                }
            }

            return Task.CompletedTask;
        });

    [Fact]
    public void CadaRecorridoRespetaLosDestinosAutorizadosInclusoEnSoloLectura()
    {
        using var canal = new ConstructorSesionEscritorio().ConstruirCanal();
        var catalogo = new CatalogoPantallas(canal);
        var capacidades = CatalogoPermisosEscritorio.Codigos
            .SelectMany(codigo => new[] { codigo, ContextoSesionCliente.CapacidadLectura(codigo) })
            .Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            Assert.Empty(GuiasEscritorio.CrearGrupos(catalogo.Pantallas, contexto: null));
            Comprobar([]);
            Comprobar(capacidades);
            foreach (var capacidad in capacidades)
            {
                Comprobar([capacidad]);
            }
        }
        finally
        {
            foreach (var pantalla in catalogo.Pantallas.OfType<IDisposable>())
            {
                pantalla.Dispose();
            }
        }

        void Comprobar(string[] concedidas)
        {
            var sesion = new ContextoSesionCliente(new ResultadoInicioSesionCliente(
                Guid.CreateVersion7(), Guid.CreateVersion7(), "operador", "sesion-sintetica", [], [], concedidas));
            var permitidas = catalogo.Pantallas
                .Where(p => RegistroDescriptoresPantallas.Obtener(p.GetType()) is { ModuloMenu: not ModuloMenuSuperior.Ninguno }
                    && RegistroDescriptoresPantallas.PuedeAcceder(p, sesion))
                .Select(p => p.GetType()).ToHashSet();
            var grupos = GuiasEscritorio.CrearGrupos(catalogo.Pantallas, sesion);
            Assert.All(grupos.SelectMany(g => g.Pasos).Select(p => p.TipoPantalla).OfType<Type>(),
                tipo => Assert.Contains(tipo, permitidas));
            Assert.All(grupos.Where(g => g.Id.StartsWith("pantalla-", StringComparison.Ordinal)),
                grupo => Assert.Contains(permitidas, tipo => GuiasEscritorio.IdGuiaPantalla(tipo) == grupo.Id));
        }
    }
}
