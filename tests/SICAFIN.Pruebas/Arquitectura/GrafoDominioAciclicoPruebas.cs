using System.Reflection;
using System.Text.RegularExpressions;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

/// <summary>
/// Verifica que los contextos de negocio de <c>SICAFIN.Dominio</c> formen un grafo acíclico
/// y sigan taxonomía pura de negocio (sin prefijos <c>D1..D16</c> ni conectores compuestos <c>Y</c>/<c>E</c>).
/// </summary>
[Trait("Categoria", "Arquitectura")]
public sealed partial class GrafoDominioAciclicoPruebas
{
    private const string PrefijoDominio = "SICAFIN.Dominio.";

    [Fact]
    public void ContextosDeDominio_NoTienenCiclosEntreSi()
    {
        var ensamblado = typeof(Dinero).Assembly;
        var grafo = ConstruirGrafoContextos(ensamblado);
        var ciclos = EncontrarComponentesFuertementeConexasConCiclo(grafo);

        if (ciclos.Count > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(Environment.NewLine, ciclos.Select(c => string.Join(" → ", c))));
        }
        Assert.Empty(ciclos);
    }

    [Fact]
    public void ContextosDeDominio_UsanTaxonomiaPuraDeNegocioSinPrefijosDiagramaNiConectores()
    {
        var ensamblado = typeof(Dinero).Assembly;
        var contextos = ensamblado
            .GetTypes()
            .Select(ExtraerContexto)
            .Where(static c => c is not null)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static c => c, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(contextos);

        var conPrefijoDiagrama = contextos.Where(c => RegexPrefijoDiagrama().IsMatch(c!)).ToArray();
        var conConectorCompuesto = contextos.Where(c => RegexConectorCompuesto().IsMatch(c!)).ToArray();

        if (conPrefijoDiagrama.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conPrefijoDiagrama));
        }
        Assert.Empty(conPrefijoDiagrama);
        if (conConectorCompuesto.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conConectorCompuesto));
        }
        Assert.Empty(conConectorCompuesto);
    }

    [Fact]
    public void ContextosDeAplicacion_UsanTaxonomiaPuraDeNegocioSinPrefijosDiagramaNiConectores()
    {
        var ensamblado = typeof(SICAFIN.Aplicacion.Comun.EjecutorComandoIdempotente).Assembly;
        var segmentos = ensamblado
            .GetTypes()
            .Select(static t => t.Namespace)
            .Where(static ns => !string.IsNullOrEmpty(ns) && ns.StartsWith("SICAFIN.Aplicacion.", StringComparison.Ordinal))
            .SelectMany(static ns => ns!["SICAFIN.Aplicacion.".Length..].Split('.'))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static s => s, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(segmentos);

        var conPrefijoDiagrama = segmentos.Where(s => RegexPrefijoDiagrama().IsMatch(s)).ToArray();
        var conConectorCompuesto = segmentos.Where(s => RegexConectorCompuesto().IsMatch(s)).ToArray();

        if (conPrefijoDiagrama.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conPrefijoDiagrama));
        }
        Assert.Empty(conPrefijoDiagrama);
        if (conConectorCompuesto.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conConectorCompuesto));
        }
        Assert.Empty(conConectorCompuesto);
    }

    [Fact]
    public void ModulosDeServicioYRepositorios_UsanTaxonomiaPuraDeNegocioSinPrefijosDiagramaNiConectores()
    {
        VerificarTaxonomiaPura(
            typeof(SICAFIN.Servicio.Host.InterceptorErroresGrpc).Assembly,
            "SICAFIN.Servicio.Modulos.");
        VerificarTaxonomiaPura(
            typeof(SICAFIN.Infraestructura.Datos.Persistencia.ManejadoresDeTipo).Assembly,
            "SICAFIN.Infraestructura.Datos.Repositorios.");
        VerificarTaxonomiaPura(
            typeof(SICAFIN.Contratos.Comun.ComandoId).Assembly,
            "SICAFIN.Contratos.");
    }

    private static void VerificarTaxonomiaPura(Assembly ensamblado, string prefijo)
    {
        var segmentos = ensamblado
            .GetTypes()
            .Select(static t => t.Namespace)
            .Where(ns => !string.IsNullOrEmpty(ns) && ns.StartsWith(prefijo, StringComparison.Ordinal))
            .SelectMany(ns => ns![prefijo.Length..].Split('.'))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static s => s, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(segmentos);

        var conPrefijoDiagrama = segmentos.Where(s => RegexPrefijoDiagrama().IsMatch(s)).ToArray();
        var conConectorCompuesto = segmentos.Where(s => RegexConectorCompuesto().IsMatch(s)).ToArray();

        if (conPrefijoDiagrama.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conPrefijoDiagrama));
        }
        Assert.Empty(conPrefijoDiagrama);
        if (conConectorCompuesto.Length > 0)
        {
            TestContext.Current.TestOutputHelper?.WriteLine(string.Join(" → ", conConectorCompuesto));
        }
        Assert.Empty(conConectorCompuesto);
    }

    private static Dictionary<string, HashSet<string>> ConstruirGrafoContextos(Assembly ensamblado)
    {
        var grafo = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (var tipo in ensamblado.GetTypes())
        {
            var origen = ExtraerContexto(tipo);
            if (origen is null)
            {
                continue;
            }

            if (!grafo.TryGetValue(origen, out var vecinos))
            {
                vecinos = new HashSet<string>(StringComparer.Ordinal);
                grafo[origen] = vecinos;
            }

            void RegistrarTipo(Type? destinoTipo)
            {
                if (destinoTipo is null)
                {
                    return;
                }

                if (destinoTipo.IsByRef || destinoTipo.IsPointer || destinoTipo.IsArray)
                {
                    RegistrarTipo(destinoTipo.GetElementType());
                    return;
                }

                if (destinoTipo.IsGenericType)
                {
                    foreach (var arg in destinoTipo.GetGenericArguments())
                    {
                        RegistrarTipo(arg);
                    }
                }

                var destino = ExtraerContexto(destinoTipo);
                if (destino is not null && !string.Equals(origen, destino, StringComparison.Ordinal))
                {
                    vecinos.Add(destino);
                }
            }

            RegistrarTipo(tipo.BaseType);
            foreach (var iface in tipo.GetInterfaces())
            {
                RegistrarTipo(iface);
            }

            foreach (var campo in tipo.GetFields(flags))
            {
                RegistrarTipo(campo.FieldType);
            }

            foreach (var prop in tipo.GetProperties(flags))
            {
                RegistrarTipo(prop.PropertyType);
            }

            foreach (var ctor in tipo.GetConstructors(flags))
            {
                foreach (var param in ctor.GetParameters())
                {
                    RegistrarTipo(param.ParameterType);
                }
            }

            foreach (var metodo in tipo.GetMethods(flags))
            {
                RegistrarTipo(metodo.ReturnType);
                foreach (var param in metodo.GetParameters())
                {
                    RegistrarTipo(param.ParameterType);
                }
            }
        }

        return grafo;
    }

    private static string? ExtraerContexto(Type tipo)
    {
        var ns = tipo.Namespace;
        if (string.IsNullOrEmpty(ns) || !ns.StartsWith(PrefijoDominio, StringComparison.Ordinal))
        {
            return null;
        }

        var resto = ns[PrefijoDominio.Length..];
        var punto = resto.IndexOf('.');
        return punto >= 0 ? resto[..punto] : resto;
    }

    private static List<List<string>> EncontrarComponentesFuertementeConexasConCiclo(Dictionary<string, HashSet<string>> grafo)
    {
        var indice = 0;
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowlink = new Dictionary<string, int>(StringComparer.Ordinal);
        var enPila = new HashSet<string>(StringComparer.Ordinal);
        var pila = new Stack<string>();
        var ciclos = new List<List<string>>();

        void Visitar(string nodo)
        {
            indices[nodo] = indice;
            lowlink[nodo] = indice;
            indice++;
            pila.Push(nodo);
            enPila.Add(nodo);

            if (grafo.TryGetValue(nodo, out var vecinos))
            {
                foreach (var vecino in vecinos)
                {
                    if (!indices.TryGetValue(vecino, out var indiceVecino))
                    {
                        Visitar(vecino);
                        lowlink[nodo] = Math.Min(lowlink[nodo], lowlink[vecino]);
                    }
                    else if (enPila.Contains(vecino))
                    {
                        lowlink[nodo] = Math.Min(lowlink[nodo], indiceVecino);
                    }
                }
            }

            if (lowlink[nodo] == indices[nodo])
            {
                var componente = new List<string>();
                string actual;
                do
                {
                    actual = pila.Pop();
                    enPila.Remove(actual);
                    componente.Add(actual);
                }
                while (!string.Equals(actual, nodo, StringComparison.Ordinal));

                if (componente.Count > 1)
                {
                    componente.Sort(StringComparer.Ordinal);
                    ciclos.Add(componente);
                }
            }
        }

        foreach (var nodo in grafo.Keys.OrderBy(static k => k, StringComparer.Ordinal))
        {
            if (!indices.ContainsKey(nodo))
            {
                Visitar(nodo);
            }
        }

        return ciclos;
    }

    [GeneratedRegex(@"^D\d+", RegexOptions.CultureInvariant)]
    private static partial Regex RegexPrefijoDiagrama();

    [GeneratedRegex(@"(?<=[a-z])[YE](?=[A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex RegexConectorCompuesto();
}
