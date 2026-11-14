using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;

namespace SICAFIN.Tests.E2E;

public sealed class DatosDesarrolloFase0Tests : E2EJourneyTest
{
    [Fact]
    public async Task HistoriaDeCajaPorPipelineRespetaFechaOperativaSinCambiarAuditoriaUtc()
    {
        var mundo = await MundoLogueadoAsync("desarrollo-fase0-historia");
        var inicio = new DateOnly(2025, 5, 13); FijarFecha(mundo, inicio);
        var id = await TurnoAbiertoAsync(mundo, 1000m);
        var apertura = await Send(mundo, new ObtenerTurnoDelOperador()); Exitoso(apertura, "Consultar apertura histórica");
        Assert.Equal(inicio.ToDateTime(new TimeOnly(12, 0)).ToUniversalTime(), apertura.Valor!.AperturaEn);
        Assert.Equal(inicio, Assert.Single(apertura.Valor.Movimientos).FechaValor);
        Exitoso(await Send(mundo, new RegistrarMovimientoTurno(id, "Entrada", 100m, mundo.Usuario, "Ingreso de ventanilla")), "Movimiento histórico");
        FijarFecha(mundo, inicio.AddDays(1));
        Exitoso(await Send(mundo, new CerrarTurno(id, 1100m, mundo.Usuario)), "Cierre histórico");
        var lista = await Send(mundo, new ListarTurnos(apertura.Valor.CajaId)); Exitoso(lista, "Historial persistido");
        var cerrado = Assert.Single(lista.Valor);
        Assert.Equal("Cerrado", cerrado.Estado); Assert.Equal(1100m, cerrado.SaldoSistema);
        Assert.Equal(inicio.AddDays(1).ToDateTime(new TimeOnly(12, 0)).ToUniversalTime(), cerrado.CierreEn);
        Assert.All(cerrado.Movimientos, movimiento => Assert.Equal(inicio, movimiento.FechaValor));
        var auditado = await Db(mundo, db => db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == id));
        Assert.True(auditado.CreadoEn > auditado.AperturaEn);
        Assert.True(auditado.ModificadoEn > auditado.CierreEn);
        Assert.Null((await Send(mundo, new ObtenerTurnoDelOperador())).Valor);
    }
}
