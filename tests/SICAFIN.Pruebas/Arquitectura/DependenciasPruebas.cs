using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

/// <summary>
/// Fronteras de Clean Architecture (U-00 CA-2, ADR-034) y puerta de licencias de terceros
/// (U-00 CA-9, DEC-88, ADR-033), leídas del grafo resuelto: <c>packages.lock.json</c>,
/// <c>obj/project.assets.json</c>, los manifiestos <c>.nuspec</c>, <c>Directory.Packages.props</c>
/// y los <c>.csproj</c>.
/// </summary>
[Trait("Categoria", "Arquitectura")]
[Trait("Historia", "U-00")]
public sealed partial class DependenciasPruebas
{
    private const string ProyectoPruebas = "SICAFIN.Pruebas";

    /// <summary>Tabla U-00 con acceso a Contratos para pruebas gRPC aprobado por el PO (SCRUM-50).</summary>
    private static readonly Dictionary<string, string[]> Permitidas = new(StringComparer.Ordinal)
    {
        ["SICAFIN.Escritorio"] = ["SICAFIN.Contratos"],
        ["SICAFIN.Contratos"] = [],
        ["SICAFIN.Servicio"] =
        [
            "SICAFIN.Contratos", "SICAFIN.Aplicacion", "SICAFIN.Infraestructura.Datos",
            "SICAFIN.Infraestructura.Reportes", "SICAFIN.Infraestructura.Operacion",
        ],
        ["SICAFIN.Aplicacion"] = ["SICAFIN.Dominio"],
        ["SICAFIN.Dominio"] = [],
        ["SICAFIN.Infraestructura.Datos"] = ["SICAFIN.Aplicacion", "SICAFIN.Dominio"],
        ["SICAFIN.Infraestructura.Reportes"] = ["SICAFIN.Aplicacion", "SICAFIN.Dominio"],
        ["SICAFIN.Infraestructura.Operacion"] = ["SICAFIN.Aplicacion", "SICAFIN.Dominio", "SICAFIN.Infraestructura.Datos"],
        [ProyectoPruebas] =
        [
            "SICAFIN.Escritorio", "SICAFIN.Servicio", "SICAFIN.Contratos", "SICAFIN.Aplicacion", "SICAFIN.Dominio",
            "SICAFIN.Infraestructura.Datos", "SICAFIN.Infraestructura.Reportes", "SICAFIN.Infraestructura.Operacion",
        ],
    };

    /// <summary>Paquetes que nunca puede arrastrar el escritorio (ADR-002, ADR-033).</summary>
    private static readonly string[] ProhibidosEnEscritorio =
        ["Microsoft.Data.Sqlite", "SQLite3MC", "SQLitePCLRaw", "Dapper", "ClosedXML", "QuestPDF", "SixLabors"];

    /// <summary>Prefijos de motor SQLite y acceso a datos prohibidos en Dominio y Aplicación (SCRUM-26 CA-4).</summary>
    private static readonly string[] PrefijosMotorDatos =
        ["Microsoft.Data.Sqlite", "SQLite3MC", "SQLitePCLRaw", "Dapper"];

    /// <summary>Licencias permisivas admitidas sin condición (DEC-88). Cualquier otra exige ADR.</summary>
    private static readonly HashSet<string> LicenciasPermitidas = new(StringComparer.Ordinal)
    {
        "MIT", "Apache-2.0", "BSD-2-Clause", "BSD-3-Clause", "OFL-1.1", "CC0-1.0", "Zlib", "ISC", "Unlicense",
    };

    private static readonly string[] CarpetasDeCodigo = ["src", "tests"];

    public static TheoryData<string> Proyectos => new(Permitidas.Keys);

    public static TheoryData<string> ProyectosDeProducto => new(Permitidas.Keys.Where(p => p != ProyectoPruebas));

    // ---------- CA-2 · Fronteras entre proyectos ----------
    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void Contratos_SoloSePermiteEnEscritorioServicioYPruebas()
    {
        var proyectosPermitidos = Permitidas
            .Where(p => p.Value.Contains("SICAFIN.Contratos", StringComparer.Ordinal))
            .Select(p => p.Key)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["SICAFIN.Escritorio", "SICAFIN.Pruebas", "SICAFIN.Servicio"], proyectosPermitidos);
    }

    [Theory]
    [MemberData(nameof(Proyectos))]
    [Trait("Criterio", "U-00/CA-2")]
    public void ReferenciasDeProyecto_SoloLasPermitidas(string proyecto)
    {
        var noPermitidas = ReferenciasDirectas(proyecto).Except(Permitidas[proyecto], StringComparer.Ordinal).ToArray();

        Assert.True(noPermitidas.Length == 0,
            $"{proyecto} referencia proyectos fuera de su columna «Puede depender de»: {string.Join(", ", noPermitidas)}");
    }

    [Theory]
    [MemberData(nameof(Proyectos))]
    [Trait("Criterio", "U-00/CA-2")]
    public void EnsambladoCompilado_SoloReferenciaEnsambladosPermitidos(string proyecto)
    {
        var propios = Assembly.Load(new AssemblyName(proyecto)).GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("SICAFIN.", StringComparison.Ordinal));

        var noPermitidos = propios.Except(Permitidas[proyecto], StringComparer.Ordinal).ToArray();

        Assert.True(noPermitidos.Length == 0,
            $"El ensamblado {proyecto} referencia {string.Join(", ", noPermitidos)}, que no está permitido.");
    }

    [Theory]
    [MemberData(nameof(Proyectos))]
    [Trait("Criterio", "U-00/CA-2")]
    public void ArchivoDeBloqueo_CoincideConLasReferenciasDelProyecto(string proyecto)
    {
        // Un packages.lock.json que no se regeneró tras quitar una referencia sigue listándola.
        var esperados = Cierre(proyecto).Select(p => p.ToLowerInvariant()).Order(StringComparer.Ordinal).ToArray();
        var enBloqueo = LeerBloqueo(proyecto)
            .Where(p => p.Tipo == "Project")
            .Select(p => p.Nombre.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(esperados, enBloqueo);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void Dominio_NoTienePaquetes()
    {
        Assert.Empty(LeerCsproj("SICAFIN.Dominio").Descendants("PackageReference"));
        Assert.Empty(PaquetesResueltos("SICAFIN.Dominio"));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void Escritorio_NoArrastraPersistenciaNiReportes()
    {
        var prohibidos = PaquetesResueltos("SICAFIN.Escritorio").Keys
            .Where(p => ProhibidosEnEscritorio.Any(x => p.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.True(prohibidos.Length == 0,
            $"SICAFIN.Escritorio arrastra paquetes de persistencia o reportes: {string.Join(", ", prohibidos)}");
    }

    [Theory]
    [MemberData(nameof(ProyectosDeProducto))]
    [Trait("Criterio", "U-00/CA-2")]
    public void Avalonia_SoloEnElEscritorio(string proyecto)
    {
        if (proyecto == "SICAFIN.Escritorio")
        {
            return;
        }

        var avalonia = PaquetesResueltos(proyecto).Keys
            .Where(p => p.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase) || p.StartsWith("FluentAvalonia", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.True(avalonia.Length == 0, $"{proyecto} arrastra Avalonia (S-01): {string.Join(", ", avalonia)}");
    }

    // ---------- CA-9 · Puerta de licencias ----------

    [Theory]
    [MemberData(nameof(Proyectos))]
    [Trait("Criterio", "U-00/CA-9")]
    public void TodoPaqueteResuelto_ConstaEnLaSeccionQueLeCorresponde(string proyecto)
    {
        // Los ejecutables y bibliotecas solo pueden usar dependencias distribuibles (§1); las
        // pruebas pueden usar además las herramientas de prueba (§3).
        var inventario = LeerInventario();
        var faltantes = PaquetesResueltos(proyecto).Keys
            .Where(p => !(inventario.TryGetValue(p, out var fila) && (proyecto == ProyectoPruebas || fila.Distribuida)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.True(faltantes.Length == 0,
            $"{proyecto} resuelve paquetes sin registro en la sección correspondiente de docs/LICENCIAS_TERCEROS.md: "
            + string.Join(", ", faltantes));
    }

    [Theory]
    [MemberData(nameof(Proyectos))]
    [Trait("Criterio", "U-00/CA-9")]
    public void TodoPaqueteResuelto_TieneLicenciaPermisiva(string proyecto)
    {
        // Se lee la licencia que publica cada paquete en su .nuspec, no la que dice el inventario.
        var inventario = LeerInventario();
        var raiz = CarpetaDePaquetes(proyecto);
        var vetados = new List<string>();
        foreach (var (paquete, version) in PaquetesResueltos(proyecto))
        {
            var licencia = LicenciaDelManifiesto(raiz, paquete, version);
            var aceptada = licencia switch
            {
                // Licencia en archivo: vale la revisada y registrada en el inventario.
                null => inventario.TryGetValue(paquete, out var fila) && LicenciasPermitidas.Contains(fila.Licencia),
                // Condición aceptada por el PO en un ADR (ADR-033): debe constar idéntica en el inventario.
                _ when licencia.StartsWith("LicenseRef-", StringComparison.Ordinal) =>
                    inventario.TryGetValue(paquete, out var fila) && fila.Licencia.Contains(licencia, StringComparison.Ordinal),
                _ => Regex.Split(licencia, @"\s+OR\s+").Any(alternativa =>
                        Regex.Split(alternativa.Trim('(', ')', ' '), @"\s+AND\s+").All(id => LicenciasPermitidas.Contains(id.Trim('(', ')', ' ')))),
            };

            if (!aceptada)
            {
                vetados.Add($"{paquete} {version} ({licencia ?? "licencia en archivo sin registrar"})");
            }
        }

        Assert.True(vetados.Count == 0, $"{proyecto} resuelve paquetes con licencia no admitida por DEC-88: " + string.Join(", ", vetados));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-9")]
    public void VersionesCentrales_ConstanEnElInventario()
    {
        var inventario = LeerInventario();
        var versiones = XDocument.Load(RutasRepositorio.Ruta("Directory.Packages.props")).Descendants("PackageVersion")
            .Select(v => (string)v.Attribute("Include")!)
            .Where(p => !inventario.ContainsKey(p))
            .ToArray();

        Assert.True(versiones.Length == 0, "Directory.Packages.props fija paquetes sin registro en el inventario: " + string.Join(", ", versiones));
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-9")]
    public void Sqlite_UsaSoloSqlite3MultipleCiphersConLasVersionesVerificadas()
    {
        var datos = PaquetesResueltos("SICAFIN.Infraestructura.Datos");

        Assert.True(Version.Parse(datos["SQLite3MC.PCLRaw.bundle"]) >= new Version(2, 7, 1), "SQLite3MC.PCLRaw.bundle debe ser >= 2.7.1 (ADR-031).");
        Assert.Equal("3.0.5", datos["SQLitePCLRaw.core"]);

        foreach (var proyecto in Permitidas.Keys)
        {
            var paquetes = PaquetesResueltos(proyecto).Keys;
            Assert.DoesNotContain("Microsoft.Data.Sqlite", paquetes, StringComparer.OrdinalIgnoreCase);
            var bundles = paquetes.Where(p => p.StartsWith("SQLitePCLRaw.bundle", StringComparison.OrdinalIgnoreCase)
                                           || p.StartsWith("SQLite3MC.PCLRaw.bundle", StringComparison.OrdinalIgnoreCase)).ToArray();
            Assert.True(bundles.Length <= 1, $"{proyecto} resuelve más de un bundle nativo de SQLite: {string.Join(", ", bundles)}");
        }
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-9")]
    public void NingunProyecto_UsaSixLaborsNiAvaloniaAccelerate()
    {
        var referenciasDirectas = Permitidas.Keys
            .SelectMany(p => LeerCsproj(p).Descendants("PackageReference").Select(r => (Proyecto: p, Paquete: (string)r.Attribute("Include")!)))
            .Where(r => r.Paquete.StartsWith("SixLabors.", StringComparison.OrdinalIgnoreCase))
            .Select(r => $"{r.Proyecto} → {r.Paquete}")
            .ToArray();
        Assert.True(referenciasDirectas.Length == 0, "PackageReference prohibido: " + string.Join(", ", referenciasDirectas));

        var accelerate = Permitidas.Keys
            .SelectMany(p => PaquetesResueltos(p).Keys)
            .Where(p => p.StartsWith("AvaloniaUI.", StringComparison.OrdinalIgnoreCase) || p.Contains("Accelerate", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Assert.True(accelerate.Length == 0, "Componentes de Avalonia Accelerate: " + string.Join(", ", accelerate));

        // Cualquier mención en código: using, global using, using static, alias o nombre calificado.
        var usos = CarpetasDeCodigo
            .SelectMany(c => Directory.EnumerateFiles(RutasRepositorio.Ruta(c), "*.cs", SearchOption.AllDirectories))
            .Where(f => !EsCarpetaDeCompilacion(f) && !f.EndsWith(nameof(DependenciasPruebas) + ".cs", StringComparison.Ordinal))
            .Where(f => MencionSixLabors().IsMatch(File.ReadAllText(f)))
            .ToArray();
        Assert.True(usos.Length == 0, "Código que usa SixLabors: " + string.Join(", ", usos));
    }

    // ---------- SCRUM-26 CA-4 · Independencia del motor de base de datos ----------

    [Theory]
    [InlineData("SICAFIN.Dominio")]
    [InlineData("SICAFIN.Aplicacion")]
    [Trait("Historia", "SCRUM-26")]
    [Trait("Criterio", "SCRUM-26/CA-4")]
    public void DominioYAplicacion_NoReferencianMotorNiAccesoADatos(string proyecto)
    {
        var paquetesProhibidos = PaquetesResueltos(proyecto).Keys
            .Where(EsPrefijoDeMotorDatos)
            .ToArray();

        Assert.True(paquetesProhibidos.Length == 0,
            $"{proyecto} resuelve paquetes del motor o acceso a datos (SCRUM-26/CA-4): {string.Join(", ", paquetesProhibidos)}");

        var ensambladosProhibidos = Assembly.Load(new AssemblyName(proyecto)).GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(EsPrefijoDeMotorDatos)
            .ToArray();

        Assert.True(ensambladosProhibidos.Length == 0,
            $"El ensamblado compilado {proyecto} referencia ensamblados del motor o acceso a datos (SCRUM-26/CA-4): {string.Join(", ", ensambladosProhibidos)}");
    }

    [Theory]
    [InlineData("SICAFIN.Dominio")]
    [InlineData("SICAFIN.Aplicacion")]
    [Trait("Historia", "SCRUM-26")]
    [Trait("Criterio", "SCRUM-26/CA-4")]
    public void DominioYAplicacion_NoExponenTiposDeMotorNiDapperEnFirmasPublicas(string proyecto)
    {
        var ensamblado = Assembly.Load(new AssemblyName(proyecto));
        var hallazgos = new List<string>();
        const BindingFlags miembrosPublicos = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (var tipo in ensamblado.GetExportedTypes())
        {
            InspeccionarTipoEnFirma(tipo.BaseType, $"{tipo.FullName} (base)", hallazgos);
            foreach (var interfaz in tipo.GetInterfaces())
            {
                InspeccionarTipoEnFirma(interfaz, $"{tipo.FullName} (interfaz)", hallazgos);
            }

            foreach (var argGenerico in tipo.GetGenericArguments())
            {
                foreach (var restriccion in argGenerico.GetGenericParameterConstraints())
                {
                    InspeccionarTipoEnFirma(restriccion, $"{tipo.FullName}<{argGenerico.Name}>", hallazgos);
                }
            }

            foreach (var ctor in tipo.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                foreach (var p in ctor.GetParameters())
                {
                    InspeccionarTipoEnFirma(p.ParameterType, $"{tipo.FullName}..ctor({p.Name})", hallazgos);
                }
            }

            foreach (var metodo in tipo.GetMethods(miembrosPublicos))
            {
                InspeccionarTipoEnFirma(metodo.ReturnType, $"{tipo.FullName}.{metodo.Name}() retorno", hallazgos);
                foreach (var p in metodo.GetParameters())
                {
                    InspeccionarTipoEnFirma(p.ParameterType, $"{tipo.FullName}.{metodo.Name}({p.Name})", hallazgos);
                }

                foreach (var arg in metodo.GetGenericArguments())
                {
                    foreach (var restriccion in arg.GetGenericParameterConstraints())
                    {
                        InspeccionarTipoEnFirma(restriccion, $"{tipo.FullName}.{metodo.Name}<{arg.Name}>", hallazgos);
                    }
                }
            }

            foreach (var propiedad in tipo.GetProperties(miembrosPublicos))
            {
                InspeccionarTipoEnFirma(propiedad.PropertyType, $"{tipo.FullName}.{propiedad.Name}", hallazgos);
                foreach (var p in propiedad.GetIndexParameters())
                {
                    InspeccionarTipoEnFirma(p.ParameterType, $"{tipo.FullName}.{propiedad.Name}[{p.Name}]", hallazgos);
                }
            }

            foreach (var campo in tipo.GetFields(miembrosPublicos))
            {
                InspeccionarTipoEnFirma(campo.FieldType, $"{tipo.FullName}.{campo.Name}", hallazgos);
            }

            foreach (var evento in tipo.GetEvents(miembrosPublicos))
            {
                InspeccionarTipoEnFirma(evento.EventHandlerType, $"{tipo.FullName}.{evento.Name}", hallazgos);
            }
        }

        Assert.True(hallazgos.Count == 0,
            $"{proyecto} expone tipos de SQLite/Dapper en firmas públicas (SCRUM-26/CA-4):\n" + string.Join("\n", hallazgos));
    }

    private static bool EsPrefijoDeMotorDatos(string? nombre) =>
        !string.IsNullOrWhiteSpace(nombre)
        && PrefijosMotorDatos.Any(p => nombre.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    private static void InspeccionarTipoEnFirma(Type? tipo, string contexto, List<string> hallazgos)
    {
        if (tipo is null)
        {
            return;
        }

        var pendientes = new Stack<Type>();
        var visitados = new HashSet<Type>();
        pendientes.Push(tipo);

        while (pendientes.TryPop(out var actual))
        {
            if (!visitados.Add(actual))
            {
                continue;
            }

            var nombreEnsamblado = actual.Assembly.GetName().Name;
            if (EsPrefijoDeMotorDatos(nombreEnsamblado) || EsPrefijoDeMotorDatos(actual.FullName))
            {
                hallazgos.Add($"{contexto} → {actual.FullName} ({nombreEnsamblado})");
            }

            if (actual.HasElementType && actual.GetElementType() is { } elemento)
            {
                pendientes.Push(elemento);
            }

            if (actual.IsGenericType)
            {
                if (!actual.IsGenericTypeDefinition)
                {
                    pendientes.Push(actual.GetGenericTypeDefinition());
                }

                foreach (var argumento in actual.GetGenericArguments())
                {
                    pendientes.Push(argumento);
                }
            }
        }
    }

    // ---------- Lectura del grafo ----------

    private sealed record Fila(string Licencia, bool Distribuida);

    private sealed record EntradaBloqueo(string Nombre, string Tipo, string? Version);

    private static bool EsCarpetaDeCompilacion(string ruta) =>
        ruta.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(s => s is "bin" or "obj");

    private static string RutaProyecto(string proyecto) =>
        proyecto == ProyectoPruebas ? RutasRepositorio.Ruta("tests", proyecto) : RutasRepositorio.Ruta("src", proyecto);

    private static XDocument LeerCsproj(string proyecto) =>
        XDocument.Load(Path.Combine(RutaProyecto(proyecto), proyecto + ".csproj"));

    private static string[] ReferenciasDirectas(string proyecto) =>
        LeerCsproj(proyecto).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/')))
            .ToArray();

    /// <summary>Proyectos que alcanza <paramref name="proyecto"/> directa o transitivamente.</summary>
    private static HashSet<string> Cierre(string proyecto)
    {
        var alcanzados = new HashSet<string>(StringComparer.Ordinal);
        var pendientes = new Stack<string>(ReferenciasDirectas(proyecto));
        while (pendientes.TryPop(out var actual))
        {
            if (alcanzados.Add(actual))
            {
                foreach (var siguiente in ReferenciasDirectas(actual))
                {
                    pendientes.Push(siguiente);
                }
            }
        }

        return alcanzados;
    }

    private static List<EntradaBloqueo> LeerBloqueo(string proyecto)
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Path.Combine(RutaProyecto(proyecto), "packages.lock.json")));
        var entradas = new List<EntradaBloqueo>();
        foreach (var marco in documento.RootElement.GetProperty("dependencies").EnumerateObject())
        {
            foreach (var paquete in marco.Value.EnumerateObject())
            {
                var version = paquete.Value.TryGetProperty("resolved", out var r) ? r.GetString() : null;
                entradas.Add(new EntradaBloqueo(paquete.Name, paquete.Value.GetProperty("type").GetString()!, version));
            }
        }

        return entradas;
    }

    /// <summary>Paquetes directos y transitivos de <c>packages.lock.json</c>, con su versión.</summary>
    private static Dictionary<string, string> PaquetesResueltos(string proyecto) =>
        LeerBloqueo(proyecto)
            .Where(e => e.Tipo != "Project")
            .GroupBy(e => e.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Version!, StringComparer.OrdinalIgnoreCase);

    /// <summary>Carpeta de paquetes que usó la restauración, según <c>obj/project.assets.json</c>.</summary>
    private static string CarpetaDePaquetes(string proyecto)
    {
        var ruta = Path.Combine(RutaProyecto(proyecto), "obj", "project.assets.json");
        using var documento = JsonDocument.Parse(File.ReadAllText(ruta));
        return documento.RootElement.GetProperty("packageFolders").EnumerateObject().First().Name;
    }

    /// <summary>Expresión SPDX del manifiesto, o <c>null</c> si el paquete trae su licencia en un archivo.</summary>
    private static string? LicenciaDelManifiesto(string raiz, string paquete, string version)
    {
        var carpeta = Path.Combine(raiz, paquete.ToLowerInvariant(), version.ToLowerInvariant());
        var nuspec = Directory.GetFiles(carpeta, "*.nuspec").Single();
        var licencia = XDocument.Load(nuspec).Descendants().FirstOrDefault(e => e.Name.LocalName == "license");
        return licencia is not null && (string?)licencia.Attribute("type") == "expression" ? licencia.Value.Trim() : null;
    }

    /// <summary>
    /// Paquetes del inventario con su licencia: §1 (distribuidos) y §3 (solo pruebas). Una fila
    /// puede registrar varios nombres; los transitivos entre paréntesis toman la licencia de la fila.
    /// </summary>
    private static Dictionary<string, Fila> LeerInventario()
    {
        var resultado = new Dictionary<string, Fila>(StringComparer.OrdinalIgnoreCase);
        string seccion = "";
        foreach (var linea in File.ReadLines(RutasRepositorio.InventarioLicencias))
        {
            if (linea.StartsWith("## ", StringComparison.Ordinal) || linea.StartsWith("### ", StringComparison.Ordinal))
            {
                seccion = linea;
                continue;
            }

            var distribuida = seccion.StartsWith("## 1.", StringComparison.Ordinal) || seccion.StartsWith("### 1.", StringComparison.Ordinal);
            var dePrueba = seccion.StartsWith("## 3.", StringComparison.Ordinal) || seccion.StartsWith("### 3.", StringComparison.Ordinal);
            if ((!distribuida && !dePrueba) || !linea.StartsWith("| `", StringComparison.Ordinal))
            {
                continue;
            }

            var columnas = linea.Split('|');
            if (columnas.Length < 5)
            {
                continue;
            }

            var licencia = columnas[3].Trim().Trim('`');
            foreach (Match nombre in NombreEntreTildes().Matches(columnas[1]))
            {
                resultado.TryAdd(nombre.Groups[1].Value, new Fila(licencia, distribuida));
            }
        }

        return resultado;
    }

    [GeneratedRegex(@"`([A-Za-z][A-Za-z0-9_.\-]+)`")]
    private static partial Regex NombreEntreTildes();

    [GeneratedRegex(@"\bSixLabors\s*\.")]
    private static partial Regex MencionSixLabors();
}
