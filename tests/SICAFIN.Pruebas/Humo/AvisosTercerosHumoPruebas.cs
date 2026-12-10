using SICAFIN.Escritorio;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Humo;

/// <summary>
/// Avisos de terceros de cada ejecutable. Se leen de la salida de la misma
/// configuración (Debug o Release) con que se compilaron las pruebas.
/// </summary>
[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
[Trait("Categoria", "Escritorio")]
public sealed class AvisosTercerosHumoPruebas
{
    private static readonly string Configuracion =
        new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name; // bin/<Configuración>/net10.0/

    [Fact]
    [Trait("Criterio", "U-00/CA-10")]
    public void Escritorio_IncrustaSoloLoQueDistribuye()
    {
        var texto = AvisosTerceros.Leer();

        Assert.Contains("Componente: SICAFIN.Escritorio", texto, StringComparison.Ordinal);
        Assert.Contains("Avalonia", texto, StringComparison.Ordinal);
        Assert.Contains("CommunityToolkit.Mvvm", texto, StringComparison.Ordinal);
        Assert.Contains("Grpc.Net.Client", texto, StringComparison.Ordinal);
        // El escritorio no distribuye persistencia, reportes ni sus avisos nativos.
        Assert.DoesNotContain("Dapper", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite3MC", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("QuestPDF", texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SICAFIN.Escritorio")]
    [InlineData("SICAFIN.Servicio")]
    [Trait("Criterio", "U-00/CA-10")]
    public void Ejecutable_CopiaAvisosASuSalidaSinLicenciasVetadas(string proyecto)
    {
        var texto = File.ReadAllText(Salida(proyecto));

        Assert.Contains("Componente: " + proyecto, texto, StringComparison.Ordinal);
        Assert.Contains("MIT License", texto, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"·\s*(A?GPL|LGPL)", texto);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-10")]
    public void Servicio_IncluyeLosAvisosNativosDeLaPersistenciaCifrada()
    {
        var texto = File.ReadAllText(Salida("SICAFIN.Servicio"));

        Assert.Contains("SQLite3MC.PCLRaw.bundle", texto, StringComparison.Ordinal);
        Assert.Contains("Dapper", texto, StringComparison.Ordinal);
        Assert.Contains("SQLite3 Multiple Ciphers", texto, StringComparison.Ordinal);
        Assert.Contains("Creative Commons Legal Code", texto, StringComparison.Ordinal); // CC0 de los componentes nativos
        Assert.Contains("QuestPDF", texto, StringComparison.Ordinal);
        Assert.Contains("ClosedXML", texto, StringComparison.Ordinal);
    }

    private static string Salida(string proyecto)
    {
        var ruta = RutasRepositorio.Ruta("src", proyecto, "bin", Configuracion, "net10.0", "AVISOS_TERCEROS.txt");
        Assert.True(File.Exists(ruta), $"No existe {ruta}.");
        return ruta;
    }
}
