using System.Text.RegularExpressions;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Tests.Desktop;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// El redondeo del sistema es el de Fineract: HALF_EVEN, el empate va al centavo par. Estas pruebas fijan el modo en
/// cada cálculo que redondea y vigilan que nadie vuelva a elegir uno propio con <c>MidpointRounding</c>.
/// </summary>
public sealed class RedondeoTests
{
    private static readonly string[] ProyectosDeNegocio = ["SICAFIN.Domain", "SICAFIN.Application", "SICAFIN.Infrastructure"];

    [Theory]
    [InlineData("0.125", "0.12")]   // empate: el 2 es par
    [InlineData("0.135", "0.14")]   // empate: el 3 es impar, sube al 4
    [InlineData("0.145", "0.14")]
    [InlineData("0.155", "0.16")]
    [InlineData("2.675", "2.68")]
    [InlineData("1.005", "1.00")]
    [InlineData("-0.125", "-0.12")] // el signo no cambia el empate
    [InlineData("-0.135", "-0.14")]
    [InlineData("0.1249", "0.12")]  // sin empate redondea al más cercano
    [InlineData("0.1251", "0.13")]
    public void ADosDecimales_LosEmpatesVanAlCentavoPar(string valor, string esperado)
    {
        Assert.Equal(Decimal(esperado), Redondeo.ADosDecimales(Decimal(valor)));
    }

    [Fact]
    public void InteresDelPeriodo_RedondeaElEmpateAlPar()
    {
        // 2,50 al 5 % por 365 días = 0,125 y 2,70 = 0,135.
        Assert.Equal(0.12m, CalculadoraInteres.InteresPeriodo(2.50m, 5m, 365));
        Assert.Equal(0.14m, CalculadoraInteres.InteresPeriodo(2.70m, 5m, 365));
    }

    [Fact]
    public void CuotaSinInteres_RedondeaElEmpateAlPar()
    {
        // 1,25 en 10 cuotas = 0,125 y 1,35 = 0,135.
        Assert.Equal(0.12m, CalculadoraCredito.CuotaMensual(1.25m, 0m, 10));
        Assert.Equal(0.14m, CalculadoraCredito.CuotaMensual(1.35m, 0m, 10));
    }

    [Fact]
    public void ProvisionDeCartera_RedondeaElEmpateAlPar()
    {
        var par = ProvisionCartera.Crear(new DateOnly(2026, 10, 31), Guid.CreateVersion7(), "A1", 12.50m, 1m, 0.12m);
        var impar = ProvisionCartera.Crear(new DateOnly(2026, 10, 31), Guid.CreateVersion7(), "A1", 13.50m, 1m, 0.14m);

        Assert.Equal(0.12m, par.Monto);
        Assert.Equal(0.14m, impar.Monto);
    }

    [Fact]
    public void ElCodigoDeNegocio_NoEligeUnModoDeRedondeoPropio()
    {
        var raiz = RepoRoot.Encontrar();
        var patron = new Regex(@"\bMidpointRounding\b|\bMath\.Round\([^;]*,\s*\d+\s*,", RegexOptions.CultureInvariant);

        var infractores = ProyectosDeNegocio
            .SelectMany(p => Directory.GetFiles(Path.Combine(raiz, p), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && Path.GetFileName(f) != "Redondeo.cs")
            .SelectMany(f => File.ReadAllLines(f).Select((linea, i) => (Archivo: Path.GetFileName(f), Numero: i + 1, Linea: linea)))
            .Where(x => patron.IsMatch(x.Linea))
            .Select(x => $"{x.Archivo}:{x.Numero}: {x.Linea.Trim()}")
            .ToList();

        Assert.Empty(infractores);
    }

    private static decimal Decimal(string valor) =>
        decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
}
