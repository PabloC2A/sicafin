using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
public sealed class EscenariosCajaPilotoPruebas
{
    [Theory]
    [InlineData(500_000, 1_000_000, 2_000_000, 1, true)]
    [InlineData(500_001, 1_000_000, 2_000_000, 1, false)]
    [InlineData(500_000, 1_000_001, 2_000_000, 1, false)]
    [InlineData(500_000, 1_000_000, 2_000_001, 1, false)]
    [InlineData(500_000, 1_000_000, 2_000_000, 2, false)]
    public void LimitesSinExcepcionDeArranque(long ahorro, long credito, long fijos, int oficinas, bool permitido)
    {
        var parametros = new ParametrosLimitesNormativos(
            PctAhorroSocio: Tasa.DePorcentaje(5), PctCreditoSocio: Tasa.DePorcentaje(5),
            PctActivoFijo: Tasa.DePorcentaje(10), Lim5RegimenArranque: false);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeCentavos(ahorro), DepositosTotales: Dinero.DeDolares(100_000),
            CreditoSocioProyectado: Dinero.DeCentavos(credito), ActivosTotales: Dinero.DeDolares(200_000),
            ActivosFijosProyectados: Dinero.DeCentavos(fijos), CantidadOficinasProyectadas: oficinas,
            SociosConSaldoActuales: 40, TotalDepositosActuales: Dinero.DeDolares(100_000));
        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
        Assert.Equal(4, resultado.Valor.Evaluaciones.Count);
        Assert.Equal(permitido, resultado.Valor.Permitida);
        Assert.Equal(permitido ? 0 : 1, resultado.Valor.Bloqueos.Count);
    }

    [Fact]
    public void ReservaCompletaDelExcedenteDeSociosNoDejaRemanenteDistribuible()
    {
        var cierre = CierreEjercicio.Crear(Guid.CreateVersion7(), Dinero.DeCentavos(10_001), default).Valor;
        var total = Tasa.DePorcentaje(100);
        var reserva = cierre.AsignarReserva(total, total, Guid.CreateVersion7());
        Assert.True(reserva.EsExito, reserva.EsFallo ? reserva.Error.Mensaje : null);
        Assert.Equal(10_001, reserva.Valor.Valor.Centavos);
        Assert.True(cierre.Aprobar(Guid.CreateVersion7()).EsExito);
        Assert.Null(cierre.DistribucionExcedente);
    }
}
