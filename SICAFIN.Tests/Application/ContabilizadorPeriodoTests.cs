using NSubstitute;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Sin período contable no hay asiento y sin asiento no hay movimiento. El mes que sigue al último período existente
/// se abre solo (paso de mes con la aplicación en marcha); cualquier otro mes sin período exige apertura explícita.
/// </summary>
public sealed class ContabilizadorPeriodoTests
{
    private static readonly DateOnly Noviembre = new(2026, 11, 3);

    private static IPeriodoRepositorio Periodos(PeriodoContable? ultimo, params PeriodoContable[] existentes)
    {
        var periodos = Substitute.For<IPeriodoRepositorio>();
        periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => existentes.FirstOrDefault(p => p.Anio == (int)call[0]! && p.Mes == (int)call[1]!));
        periodos.ObtenerUltimoAsync(Arg.Any<CancellationToken>()).Returns(ultimo);
        return periodos;
    }

    private static Task<SICAFIN.Domain.Common.Resultado<int?>> Asentar(
        IAsientoRepositorio asientos, IPeriodoRepositorio periodos, DateOnly fecha) =>
        Contabilizador.ContabilizarAsync(
            asientos, ContabilidadPruebas.Plan(), periodos, ContabilidadPruebas.Mapeos(), null,
            [new Contabilizador.Linea("DEAH", 100m)], "Depósito", null, "CAJERO1",
            Guid.CreateVersion7(), "DEAH", fecha, CancellationToken.None);

    [Fact]
    public async Task PrimeraOperacionDelMesSiguiente_AbreSuPeriodoYAsienta()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var octubre = PeriodoContable.Crear(2026, 10);
        var periodos = Periodos(octubre, octubre);

        var r = await Asentar(asientos, periodos, Noviembre);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        await periodos.Received(1).AgregarAsync(
            Arg.Is<PeriodoContable>(p => p.Anio == 2026 && p.Mes == 11 && p.Abierto && p.CreadoPor == "CAJERO1"),
            Arg.Any<CancellationToken>());
        await asientos.Received(1).AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ElMesSiguienteSeAbreTambienSiElUltimoPeriodoEstaCerrado()
    {
        var octubre = PeriodoContable.Crear(2026, 10);
        octubre.Cerrar("CONTADOR");

        var r = await Asentar(ContabilidadPruebas.Asientos(), Periodos(octubre, octubre), Noviembre);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
    }

    [Fact]
    public async Task PasoDeAnio_AbreEnero()
    {
        var diciembre = PeriodoContable.Crear(2026, 12);
        var periodos = Periodos(diciembre, diciembre);

        var r = await Asentar(ContabilidadPruebas.Asientos(), periodos, new DateOnly(2027, 1, 2));

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        await periodos.Received(1).AgregarAsync(
            Arg.Is<PeriodoContable>(p => p.Anio == 2027 && p.Mes == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MesSalteado_SigueExigiendoAperturaExplicita()
    {
        var asientos = ContabilidadPruebas.Asientos();
        var septiembre = PeriodoContable.Crear(2026, 9);
        var periodos = Periodos(septiembre, septiembre);

        var r = await Asentar(asientos, periodos, Noviembre);

        Assert.False(r.EsExitoso);
        Assert.Contains("No existe el período contable 2026-11", r.Errores[0].Mensaje);
        await periodos.DidNotReceive().AgregarAsync(Arg.Any<PeriodoContable>(), Arg.Any<CancellationToken>());
        await asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MesAnteriorSinPeriodo_NoSeAbreSolo()
    {
        // Contabilizar en un mes que nadie abrió (p. ej. una fecha valor atrasada) es justo lo que se quiere impedir.
        var octubre = PeriodoContable.Crear(2026, 10);
        var periodos = Periodos(octubre, octubre);

        var r = await Asentar(ContabilidadPruebas.Asientos(), periodos, new DateOnly(2026, 8, 15));

        Assert.False(r.EsExitoso);
        Assert.Contains("No existe el período contable 2026-08", r.Errores[0].Mensaje);
        await periodos.DidNotReceive().AgregarAsync(Arg.Any<PeriodoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinNingunPeriodo_NoSeAbreNada()
    {
        var periodos = Periodos(ultimo: null);

        var r = await Asentar(ContabilidadPruebas.Asientos(), periodos, Noviembre);

        Assert.False(r.EsExitoso);
        await periodos.DidNotReceive().AgregarAsync(Arg.Any<PeriodoContable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PeriodoExistenteCerrado_NoSeReabreSolo()
    {
        var octubre = PeriodoContable.Crear(2026, 10);
        octubre.Cerrar("CONTADOR");
        var periodos = Periodos(octubre, octubre);

        var r = await Asentar(ContabilidadPruebas.Asientos(), periodos, new DateOnly(2026, 10, 9));

        Assert.False(r.EsExitoso);
        Assert.Contains("cerrado", r.Errores[0].Mensaje);
        Assert.False(octubre.Abierto);
    }
}
