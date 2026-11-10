using NSubstitute;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// El asiento de una operación guarda la agencia contra cuyo cierre se validó: es el dato
/// con el que después se sabe a qué cierre contable pertenece.
/// </summary>
public sealed class ContabilizadorAgenciaTests
{
    private static readonly DateOnly Fecha = new(2026, 10, 3);

    private static Task<SICAFIN.Domain.Common.Resultado<int?>> Asentar(
        IAsientoRepositorio asientos, ICierreContableRepositorio cierres, Guid agencia) =>
        Contabilizador.ContabilizarPartidasAsync(
            asientos, ContabilidadPruebas.Plan(), ContabilidadPruebas.Periodos(), cierres, agencia,
            [("1.1.01.05.05", "2.1.01.35.05", 100m)], "Depósito", "CAJERO1",
            Guid.CreateVersion7(), "AHORRO_DEPOSITO", Fecha, CancellationToken.None);

    [Fact]
    public async Task ElAsientoDeUnaOperacion_GuardaLaAgenciaDeLaOperacion()
    {
        var agencia = Guid.CreateVersion7();
        var asientos = ContabilidadPruebas.Asientos();

        var r = await Asentar(asientos, Substitute.For<ICierreContableRepositorio>(), agencia);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        await asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.SucursalId == agencia && a.Origen == "AHORRO_DEPOSITO" && !a.EsManual),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ElCierreDeOtraAgencia_NoBloqueaLaOperacion()
    {
        var agencia = Guid.CreateVersion7();
        var otra = Guid.CreateVersion7();
        var cierres = Substitute.For<ICierreContableRepositorio>();
        cierres.UltimoCierreAsync(otra, Arg.Any<CancellationToken>())
            .Returns(CierreContable.Crear(otra, Fecha.AddDays(10), "admin"));

        var r = await Asentar(ContabilidadPruebas.Asientos(), cierres, agencia);

        Assert.True(r.EsExitoso);
    }
}
