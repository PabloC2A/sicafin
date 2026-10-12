using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Regresión del lote de interés con cuentas abiertas a mitad del período. El lote usa el `Dias`
/// del operador para todas las cuentas; el valor esperado (días reales desde la apertura) es el
/// oráculo de la fase 6 del plan. Se deja en Skip hasta que el motor de interés por
/// saldo diario esté implementado: el valor actual es incorrecto (sale 9,86 en lugar de 3,62).
/// </summary>
public sealed class InteresLoteDiasTests
{
    [Fact(Skip = "Fase 6 del plan: el lote debe calcular por días reales desde FechaUltimoInteres (hoy sale 9,86).")]
    public async Task CuentaAbiertaAMitadDePeriodo_InteresPorDiasReales()
    {
        var corte = new DateOnly(2026, 10, 3);
        var cuenta = CuentaAhorro.Abrir("AHO-01-000077", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 12m, new DateOnly(2026, 9, 22));
        cuenta.Depositar(1000m, cuenta.FechaApertura, "CAJERO1");

        var cuentas = Substitute.For<ICuentaAhorroRepositorio>();
        cuentas.ListarActivasAsync(Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro> { cuenta });
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(corte);
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new EjecutarInteresMensualHandler(cuentas,
            Substitute.For<IGrupoImpuestoRepositorio>(),
            ContabilidadPruebas.Asientos(),
            ContabilidadPruebas.Plan(),
            ContabilidadPruebas.Periodos(),
            ContabilidadPruebas.Mapeos(),
            ContabilidadPruebas.MapeosRol(),
            Substitute.For<ICierreContableRepositorio>(),
            uow, fecha);
        var r = await handler.Handle(new EjecutarInteresMensual(30, "SISTEMA"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join(" | ", r.Errores.Select(e => e.Mensaje)));
        var interes = cuenta.Movimientos.Single(m => m.Tipo == TipoMovimientoAhorro.Interes).Monto;
        // Días reales desde la apertura hasta el corte: 11, así que el interés es 1000 × 12 % / 365 × 11 = 3,62.
        Assert.Equal(3.62m, interes);
    }
}
