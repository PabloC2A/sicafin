using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.RiesgoYProvisiones;
using SICAFIN.Dominio.TesoreriaEInversiones;
using SICAFIN.Dominio.TiposCompartidos;
using Xunit;

namespace SICAFIN.Pruebas.Dominio.Comun;

public sealed class IntegridadFinancieraFase2Pruebas
{
    [Fact]
    public void CierreEjercicio_Distribuir_UsaRestosMayoresPuroSinPenalizarCuotaExacta()
    {
        var s1 = Guid.CreateVersion7();
        var s2 = Guid.CreateVersion7();
        var s3 = Guid.CreateVersion7();

        var cierre = CierreEjercicio.Crear(
            Guid.CreateVersion7(),
            Dinero.DeCentavos(100),
            Dinero.Cero).Valor;
        Assert.True(cierre.AsignarReserva(Tasa.Cero, Tasa.Cero, Guid.CreateVersion7()).EsExito);

        var dist = cierre.Distribuir(
            BaseRepartoExcedente.AhorroPromedio,
            [
                new BaseSocioExcedente(s1, Dinero.DeCentavos(100)),
                new BaseSocioExcedente(s2, Dinero.DeCentavos(100)),
                new BaseSocioExcedente(s3, Dinero.DeCentavos(100)),
            ],
            Guid.CreateVersion7());

        Assert.True(dist.EsExito, dist.EsFallo ? dist.Error.Mensaje : null);
        Assert.Equal(100L, dist.Valor.DetalleSocios.Sum(static d => d.Valor.Centavos));
        Assert.Equal([34L, 33L, 33L], dist.Valor.DetalleSocios.Select(static d => d.Valor.Centavos).OrderByDescending(static v => v).ToArray());

        // Caso real que rompía el algoritmo viejo: Remanente = 7 centavos, bases [4, 2, 2, 2] (suma=10):
        // Cuotas exactas: 2.8, 1.4, 1.4, 1.4.
        // Hamilton puro: piso [2, 1, 1, 1] (suma=5, diff=+2) -> top 2 residuos -> [3, 2, 1, 1] (sA jamás recibe 4!).
        var cierreHamilton = CierreEjercicio.Crear(
            Guid.CreateVersion7(),
            Dinero.DeCentavos(7),
            Dinero.Cero).Valor;
        Assert.True(cierreHamilton.AsignarReserva(Tasa.Cero, Tasa.Cero, Guid.CreateVersion7()).EsExito);

        var sA = Guid.CreateVersion7();
        var sB = Guid.CreateVersion7();
        var sC = Guid.CreateVersion7();
        var sD = Guid.CreateVersion7();
        var distH = cierreHamilton.Distribuir(
            BaseRepartoExcedente.AhorroPromedio,
            [
                new BaseSocioExcedente(sA, Dinero.DeCentavos(4)),
                new BaseSocioExcedente(sB, Dinero.DeCentavos(2)),
                new BaseSocioExcedente(sC, Dinero.DeCentavos(2)),
                new BaseSocioExcedente(sD, Dinero.DeCentavos(2)),
            ],
            Guid.CreateVersion7());

        Assert.True(distH.EsExito);
        Assert.Equal(7L, distH.Valor.DetalleSocios.Sum(static d => d.Valor.Centavos));
        Assert.Equal(3L, distH.Valor.DetalleSocios.Single(d => d.SocioId == sA).Valor.Centavos);
    }

    [Fact]
    public void AsientoContable_ValidarEspejoDe_RechazaLineasDuplicadasIntercambiadas()
    {
        var fecha = new DateOnly(2026, 6, 1);
        var periodoId = Guid.CreateVersion7();
        var cuentaA = Guid.CreateVersion7();
        var cuentaB = Guid.CreateVersion7();
        var cuentaC = Guid.CreateVersion7();
        var usuario1 = Guid.CreateVersion7();
        var usuario2 = Guid.CreateVersion7();

        var origId = Guid.CreateVersion7();
        var original = AsientoContable.Reconstruir(
            origId,
            "AS-001",
            periodoId,
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Manual,
            "Original",
            EstadoAsiento.Aprobado,
            usuario1,
            usuario2,
            null,
            null,
            Dinero.DeDolares(300m),
            Dinero.DeDolares(300m),
            new string('a', 64),
            [
                new LineaAsiento(Guid.CreateVersion7(), cuentaA, null, Dinero.DeDolares(100m), Dinero.Cero, null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaA, null, Dinero.DeDolares(100m), Dinero.Cero, null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaB, null, Dinero.DeDolares(100m), Dinero.Cero, null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaC, null, Dinero.Cero, Dinero.DeDolares(300m), null),
            ]);

        var reversoMalo = AsientoContable.Reconstruir(
            Guid.CreateVersion7(),
            "AS-002",
            periodoId,
            fecha,
            TipoAsiento.Reverso,
            OrigenAsiento.Manual,
            "Reverso malo",
            EstadoAsiento.Borrador,
            usuario1,
            null,
            origId,
            "Error",
            Dinero.DeDolares(300m),
            Dinero.DeDolares(300m),
            new string('b', 64),
            [
                new LineaAsiento(Guid.CreateVersion7(), cuentaA, null, Dinero.Cero, Dinero.DeDolares(100m), null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaB, null, Dinero.Cero, Dinero.DeDolares(100m), null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaB, null, Dinero.Cero, Dinero.DeDolares(100m), null),
                new LineaAsiento(Guid.CreateVersion7(), cuentaC, null, Dinero.DeDolares(300m), Dinero.Cero, null),
            ]);

        var res = reversoMalo.ValidarEspejoDe(original);
        Assert.True(res.EsFallo);
        Assert.Equal(CodigosError.Con004, res.Error.Codigo);
    }

    [Fact]
    public void CuentaInstitucional_Conciliar_DetectaErrorDeSignoInvertido()
    {
        var fecha = new DateOnly(2026, 6, 15);
        var txId = Guid.CreateVersion7();
        var cuentaInstId = Guid.CreateVersion7();

        var movBanco = MovimientoBancario.Crear(
            cuentaInstId,
            MovimientoBancario.TipoDeposito,
            fecha,
            Dinero.DeDolares(100m),
            "DEP-01",
            txId).Valor;

        var movLibro = new MovimientoContableCuenta(
            Guid.CreateVersion7(),
            txId,
            fecha,
            Dinero.Cero,
            Dinero.DeDolares(100m),
            "Error de signo",
            "D");

        var partidas = CuentaInstitucional.CalcularPartidasConciliatorias([movBanco], [movLibro]);
        var partida = Assert.Single(partidas);
        Assert.Equal(PartidaConciliatoria.CategoriaDiferenciaValor, partida.Categoria);
        Assert.Equal(20_000L, partida.Valor.Centavos);
    }

    [Fact]
    public void ArqueoCajaYTurno_ValidanMontoAsientoTipoCierreYSaldoActualizado()
    {
        var fecha = new DateOnly(2026, 6, 1);
        var cajero = Guid.CreateVersion7();
        var testigo = Guid.CreateVersion7();
        var turno = TurnoCaja.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            cajero,
            fecha,
            Dinero.DeDolares(100m),
            Dinero.DeDolares(100m),
            EstadoTurno.Abierto);

        var arqueo = ArqueoCaja.Crear(
            TipoArqueo.CierreDiario,
            turno,
            new DateTimeOffset(2026, 6, 1, 17, 0, 0, TimeSpan.Zero),
            cajero).Valor;
        arqueo.Contar(Dinero.DeDolares(10m), 9);
        Assert.True(arqueo.Cerrar(testigo, "Faltante detectado", exigeTestigo: true).EsExito);

        var asientoIncorrecto = AsientoContable.Reconstruir(
            Guid.CreateVersion7(),
            "AS-REG",
            Guid.CreateVersion7(),
            fecha,
            TipoAsiento.Ajuste,
            OrigenAsiento.Manual,
            "Ajuste parcial",
            EstadoAsiento.Aprobado,
            cajero,
            testigo,
            null,
            null,
            Dinero.DeDolares(5m),
            Dinero.DeDolares(5m),
            new string('c', 64),
            [
                new LineaAsiento(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Dinero.DeDolares(5m), Dinero.Cero, null),
                new LineaAsiento(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Dinero.Cero, Dinero.DeDolares(5m), null),
            ]);

        var regRes = arqueo.Regularizar(asientoIncorrecto);
        Assert.True(regRes.EsFallo);
        Assert.Equal("E-TES-ARQUEO-ASIENTO-MONTO", regRes.Error.Codigo);

        var sorpresivo = ArqueoCaja.Crear(
            TipoArqueo.Sorpresivo,
            turno,
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            testigo).Valor;
        sorpresivo.Contar(Dinero.DeDolares(10m), 10);
        Assert.True(sorpresivo.Cerrar(Guid.CreateVersion7(), null, exigeTestigo: true).EsExito);
        var acta = ArchivoDigital.RegistrarActa(
            Guid.CreateVersion7(),
            "acta.pdf",
            ClasificacionArchivo.Interna,
            [1, 2, 3],
            DateTimeOffset.UtcNow,
            cajero,
            Guid.CreateVersion7()).Valor;
        Assert.True(sorpresivo.AdjuntarActa(acta).EsExito);

        var cierreConSorpresivo = turno.Cerrar(sorpresivo);
        Assert.True(cierreConSorpresivo.EsFallo);
        Assert.Equal("E-TES-ARQUEO-TIPO-INVALIDO", cierreConSorpresivo.Error.Codigo);
    }

    [Fact]
    public void CuentaAhorro_ProtegeInactivaBloqueosYCierreConSaldo()
    {
        var fecha = new DateOnly(2026, 6, 1);
        var compId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();
        var cuenta = CuentaAhorro.Reconstruir(
            cuentaId,
            Guid.CreateVersion7(),
            "CTA-001",
            "V",
            "DA",
            new DateOnly(2025, 1, 1),
            Dinero.DeDolares(100m),
            Dinero.DeDolares(40m),
            Dinero.DeDolares(2m),
            Dinero.DeDolares(100m),
            new DateOnly(2025, 6, 1),
            EstadoCuentaAhorro.Inactiva,
            null,
            null,
            null,
            [new SaldoComponenteAhorro(cuentaId, compId, Dinero.DeDolares(100m))],
            1);

        var capRes = cuenta.CapitalizarInteres(Guid.CreateVersion7(), Guid.CreateVersion7(), compId, Dinero.DeDolares(2m), fecha);
        Assert.True(capRes.EsExito);
        Assert.Equal(EstadoCuentaAhorro.Inactiva, cuenta.Estado);
        Assert.Equal(new DateOnly(2025, 6, 1), cuenta.FechaUltimoMovimiento);

        var liqRes = cuenta.DebitarPorLiquidacion(Guid.CreateVersion7(), Guid.CreateVersion7(), compId, Dinero.DeDolares(80m), fecha);
        Assert.True(liqRes.EsFallo);
        Assert.Equal("E-AHO-SALDO-BLOQUEADO", liqRes.Error.Codigo);

        var cierreRes = cuenta.Cerrar(fecha, "RETIRO_SOCIO");
        Assert.True(cierreRes.EsFallo);
        Assert.Equal("E-AHO-CIERRE-CON-SALDO", cierreRes.Error.Codigo);
    }

    [Fact]
    public void MotorCalificacion_AplicaEfectoArrastrePorSocioYDoceavosTrasAnio()
    {
        var motor = new MotorCalificacion();
        var fechaCorte = new DateOnly(2026, 6, 30);
        var socioId = Guid.CreateVersion7();
        var segId = Guid.CreateVersion7();

        var bandaA1 = new BandaProvisionVigente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MotorCalificacion.TipoActivoCartera,
            segId,
            "A1",
            MotorCalificacion.MetodoDiasMora,
            0,
            0,
            1_000_000L,
            1_000_000L,
            1_000_000L,
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1),
            null);

        var bandaC1 = new BandaProvisionVigente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MotorCalificacion.TipoActivoCartera,
            segId,
            "C1",
            MotorCalificacion.MetodoDiasMora,
            31,
            60,
            20_000_000L,
            20_000_000L,
            20_000_000L,
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1),
            null);

        var bandas = new[] { bandaA1, bandaC1 };

        var entradaAlDia = new EntradaCalificacionCredito(
            Guid.CreateVersion7(), segId, fechaCorte, DiasMora: 0,
            Dinero.DeDolares(1000m), Dinero.Cero, Dinero.Cero,
            Dinero.Cero, Dinero.Cero, Dinero.Cero);
        var entradaEnMora = new EntradaCalificacionCredito(
            Guid.CreateVersion7(), segId, fechaCorte, DiasMora: 45,
            Dinero.Cero, Dinero.Cero, Dinero.DeDolares(500m),
            Dinero.Cero, Dinero.Cero, Dinero.Cero);

        var calAlDia = motor.CalificarCredito(entradaAlDia, bandas).Valor;
        var calMora = motor.CalificarCredito(entradaEnMora, bandas).Valor;
        Assert.Equal("A1", calAlDia.Categoria);
        Assert.Equal("C1", calMora.Categoria);

        var arrastradasRes = motor.AplicarArrastrePorSocio(
            [(socioId, entradaAlDia, calAlDia), (socioId, entradaEnMora, calMora)],
            bandas);
        Assert.True(arrastradasRes.EsExito);
        Assert.All(arrastradasRes.Valor, r => Assert.Equal("C1", r.Categoria));
        Assert.Equal(20_000L, arrastradasRes.Valor[0].ProvisionRequerida.Centavos);

        var bandaBienE = new BandaProvisionVigente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            MotorCalificacion.TipoActivoBienAdjudicado,
            null,
            "E",
            MotorCalificacion.MetodoDoceavos,
            null,
            null,
            0L,
            100_000_000L,
            100_000_000L,
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1),
            null);

        var bienRes = motor.CalificarActivo(
            new EntradaCalificacionActivo(
                fechaCorte,
                MotorCalificacion.TipoActivoBienAdjudicado,
                Guid.CreateVersion7(),
                null,
                Guid.CreateVersion7(),
                "BIEN-01",
                null,
                DiasMora: 389,
                null,
                Exento: false,
                null,
                Dinero.DeDolares(1200m)),
            [bandaBienE],
            diasAlertaCastigo: 365);

        Assert.True(bienRes.EsExito);
        Assert.Equal("E", bienRes.Valor.Categoria);
        Assert.Equal(10_000L, bienRes.Valor.ProvisionRequerida.Centavos);
    }
}
