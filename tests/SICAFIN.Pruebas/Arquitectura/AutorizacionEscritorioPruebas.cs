using System.Text.RegularExpressions;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

/// <summary>
/// Verifica que el cliente de escritorio dependa exclusivamente de capacidades emitidas por el servidor
/// y no interprete nombres de rol ni literales sueltos de permisos.
/// </summary>
[Trait("Categoria", "Arquitectura")]
[Trait("Historia", "U-00")]
public sealed partial class AutorizacionEscritorioPruebas
{
    private static readonly string[] MiembrosProhibidos =
    [
        "RolRequerido",
        "TieneRol",
        "PermiteLecturaAuditor",
        "PuedeOperar(",
        "PuedeOperarPantalla",
        "PuedeOperarOAuditarPantalla",
        "EsAuditor",
        "EsAdministrador",
        "EsRepresentante",
        "EsSecretario",
        "EsCajero",
        "EsSupervisor",
        "EsOficialCredito",
        "EsContador",
    ];

    private static readonly string[] LiteralesRolProhibidos =
    [
        "\"ADMINISTRADOR_SISTEMA\"",
        "\"REPRESENTANTE_LEGAL\"",
        "\"OFICIAL_CREDITO\"",
        "\"OFICIAL_CUMPLIMIENTO\"",
        "\"AUDITOR\"",
        "\"CAJERO\"",
        "\"SUPERVISOR\"",
        "\"SECRETARIO\"",
        "\"CONTADOR\"",
    ];

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void Escritorio_NoContieneReglasNiCadenasDeRolDeAutorizacion()
    {
        var raiz = RutasRepositorio.Raiz;
        var escritorio = RutasRepositorio.Ruta("src", "SICAFIN.Escritorio");
        var archivos = Directory
            .EnumerateFiles(escritorio, "*.cs", SearchOption.AllDirectories)
            .Where(ruta => !ruta.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !ruta.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .OrderBy(static r => r, StringComparer.Ordinal);

        var hallazgos = new List<string>();
        foreach (var archivo in archivos)
        {
            var lineas = File.ReadAllLines(archivo);
            for (var i = 0; i < lineas.Length; i++)
            {
                var linea = lineas[i];
                var relativo = Path.GetRelativePath(raiz, archivo);

                foreach (var miembro in MiembrosProhibidos)
                {
                    if (linea.Contains(miembro, StringComparison.Ordinal))
                    {
                        hallazgos.Add($"{relativo}:{i + 1}: miembro de rol prohibido '{miembro}'");
                    }
                }

                if (linea.Contains("MateriaResolucionContrato", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var literal in LiteralesRolProhibidos)
                {
                    if (linea.Contains(literal, StringComparison.Ordinal))
                    {
                        hallazgos.Add($"{relativo}:{i + 1}: literal de rol prohibido {literal}");
                    }
                }
            }
        }

        Assert.True(hallazgos.Count == 0,
            $"Se encontraron acoplamientos de rol en SICAFIN.Escritorio:{Environment.NewLine}{string.Join(Environment.NewLine, hallazgos)}");
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void Escritorio_NoContienePermisosComoCadenasSueltas()
    {
        var raiz = RutasRepositorio.Raiz;
        var escritorio = RutasRepositorio.Ruta("src", "SICAFIN.Escritorio");
        var archivos = Directory
            .EnumerateFiles(escritorio, "*.cs", SearchOption.AllDirectories)
            .Where(ruta => !ruta.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !ruta.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .OrderBy(static r => r, StringComparer.Ordinal);

        var hallazgos = new List<string>();
        foreach (var archivo in archivos)
        {
            var lineas = File.ReadAllLines(archivo);
            for (var i = 0; i < lineas.Length; i++)
            {
                var linea = lineas[i];
                var match = LiteralPermisoSuelto().Match(linea);
                if (match.Success)
                {
                    var relativo = Path.GetRelativePath(raiz, archivo);
                    hallazgos.Add($"{relativo}:{i + 1}: literal de permiso suelto {match.Value}");
                }
            }
        }

        Assert.True(hallazgos.Count == 0,
            $"Use CatalogoPermisos en lugar de cadenas sueltas en SICAFIN.Escritorio:{Environment.NewLine}{string.Join(Environment.NewLine, hallazgos)}");
    }

    [GeneratedRegex(@"""d\d+\.[a-z0-9_.:]+""")]
    private static partial Regex LiteralPermisoSuelto();
}
