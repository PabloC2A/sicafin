using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.CalificacionYProvisiones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.CreditoYCobranza;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.ReportesEIndicadores;
using SICAFIN.Dominio.TesoreriaEInversiones;
using Xunit;

namespace SICAFIN.Pruebas.Dominio.Comun;

public sealed class NucleoFase1Pruebas
{
    [Fact]
    public void Dinero_CrearYAplicarTasa_RespetaCotasYRedondeoInt128()
    {
        Assert.True(Dinero.Crear(Dinero.MaximoCentavos).EsExito);
        Assert.True(Dinero.Crear(Dinero.MinimoCentavos).EsExito);
        Assert.True(Dinero.Crear(Dinero.MaximoCentavos + 1).EsFallo);
        Assert.True(Dinero.Crear(Dinero.MinimoCentavos - 1).EsFallo);

        // 0.5 centavos redondea alejándose de cero en positivo y negativo.
        var tasaMitad = Tasa.DeMillonesimas(500_000L);
        Assert.Equal(1L, Dinero.DeCentavos(1).AplicarTasa(tasaMitad).Centavos);
        Assert.Equal(-1L, Dinero.DeCentavos(-1).AplicarTasa(tasaMitad).Centavos);

        // Multiplicación que habría desbordado decimal si no usara Int128.
        var montoGrande = Dinero.DeCentavos(Dinero.MaximoCentavos);
        var tasaDiezPorCiento = Tasa.DePorcentaje(10m);
        Assert.Equal(100_000_000_000_000L, montoGrande.AplicarTasa(tasaDiezPorCiento).Centavos);
    }

    [Fact]
    public void Tasa_ConversionTnaATeaYViceversa_EsExactaYBloqueaUsuraEnSegmento()
    {
        var tna16 = Tasa.DePorcentaje(16m);
        var teaRes = tna16.ANominalEfectivaAnual(12);
        Assert.True(teaRes.EsExito);
        // (1 + 0.16 / 12)^12 - 1 = 0.172270798... -> 172_271 millonésimas (17.2271 %)
        Assert.Equal(172_271L, teaRes.Valor.Millonesimas);

        var tnaVuelta = teaRes.Valor.AEfectivaNominalAnual(12);
        Assert.True(tnaVuelta.EsExito);
        Assert.InRange(Math.Abs(tnaVuelta.Valor.Millonesimas - tna16.Millonesimas), 0, 1);

        Assert.True(tna16.ANominalEfectivaAnual(0).EsFallo);
        Assert.True(Tasa.DeMillonesimas(-1).ANominalEfectivaAnual(12).EsFallo);

        // Tope legal TEA de 16.77 %: una TNA de 16.00 % equivale a 17.2271 % TEA y DEBE rechazarse.
        var fecha = new DateOnly(2026, 6, 1);
        var segmentoId = Guid.CreateVersion7();
        var tasaMax = TasaMaxima.Crear(
            Guid.CreateVersion7(),
            segmentoId,
            Guid.CreateVersion7(),
            Tasa.DePorcentaje(16.77m),
            new DateOnly(2026, 1, 1),
            null,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)).Valor;

        var segmento = SegmentoCredito.Crear(
            segmentoId,
            "CONSUMO",
            "Crédito de consumo",
            [tasaMax]).Valor;

        var verificacionNominal = segmento.VerificarTasaNominalPermitida(tna16, fecha, 12);
        Assert.True(verificacionNominal.EsFallo);
        Assert.Equal("E-CRE-TASA-SUPERA-MAXIMA", verificacionNominal.Error.Codigo);

        // Una TNA de 15.50 % equivale a ~16.65 % TEA <= 16.77 % y sí se admite.
        var tnaAdmisible = Tasa.DePorcentaje(15.50m);
        Assert.True(segmento.VerificarTasaNominalPermitida(tnaAdmisible, fecha, 12).EsExito);
    }

    [Fact]
    public void CalendarioHabil_RespetaFinesDeSemanaYFeriadosYSePropagaAReporteRos()
    {
        // Viernes 2026-05-01 (feriado) + lunes 2026-05-04 (feriado):
        // 2 días término desde jueves 2026-04-30 -> martes 2026-05-05 y miércoles 2026-05-06.
        var feriados = new HashSet<DateOnly> { new(2026, 5, 1), new(2026, 5, 4) };
        var limiteRes = CalendarioHabil.SumarDiasTermino(new DateOnly(2026, 4, 30), 2, feriados);
        Assert.True(limiteRes.EsExito);
        Assert.Equal(new DateOnly(2026, 5, 6), limiteRes.Valor);

        var conteoRes = CalendarioHabil.ContarDiasHabiles(new DateOnly(2026, 4, 30), new DateOnly(2026, 5, 6), feriados);
        Assert.True(conteoRes.EsExito);
        Assert.Equal(3, conteoRes.Valor); // jue 30, mar 5, mie 6

        var limiteRosRes = ReporteRos.CalcularFechaLimiteEnvio(
            new DateOnly(2026, 4, 30),
            plazoRosDiasTermino: 2,
            feriados: feriados);
        Assert.True(limiteRosRes.EsExito);
        Assert.Equal(new DateOnly(2026, 5, 6), limiteRosRes.Valor);

        var rosRes = ReporteRos.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            new DateOnly(2026, 4, 30),
            Guid.CreateVersion7(),
            plazoRosDiasTermino: 2,
            feriadosVigentes: feriados);
        Assert.True(rosRes.EsExito);
    }

    [Fact]
    public void Encapsulacion_ColeccionesExpuestasNoPermitenMutacionPorDowncast()
    {
        var fecha = new DateOnly(2026, 6, 1);
        var turno = TurnoCaja.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            fecha,
            Dinero.DeDolares(100m),
            Dinero.DeDolares(100m),
            EstadoTurno.Abierto);
        var arqueo = ArqueoCaja.Crear(
            TipoArqueo.CierreDiario,
            turno,
            new DateTimeOffset(2026, 6, 1, 17, 0, 0, TimeSpan.Zero),
            turno.CajeroId).Valor;
        arqueo.Contar(Dinero.DeDolares(10m), 10);

        Assert.False(arqueo.Detalles is List<DetalleArqueo>);
        Assert.Throws<NotSupportedException>(() => ((ICollection<DetalleArqueo>)arqueo.Detalles).Clear());

        var listaExternaPartidas = new List<PartidaConciliatoria>
        {
            new(null, null, null, "CHEQUE_EN_TRANSITO", fecha, Dinero.DeDolares(5m), "CH-01", "Cheque pendiente", "LIBROS"),
        };
        var conciliacion = ConciliacionBancaria.Crear(
            Guid.CreateVersion7(),
            "2026-06",
            Dinero.DeDolares(105m),
            Dinero.DeDolares(100m),
            Guid.CreateVersion7(),
            partidas: listaExternaPartidas).Valor;
        listaExternaPartidas.Clear();
        Assert.Single(conciliacion.Partidas);
        Assert.Throws<NotSupportedException>(() => ((ICollection<PartidaConciliatoria>)conciliacion.Partidas).Clear());

        var medida = MedidaAlivio.Rehidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "ALIVIO-01",
            fecha,
            null,
            null,
            new List<TerritorioAlivio> { TerritorioAlivio.Crear(Guid.CreateVersion7(), "17").Valor });
        Assert.False(medida.Territorios is List<TerritorioAlivio>);
        Assert.Throws<NotSupportedException>(() => ((ICollection<TerritorioAlivio>)medida.Territorios).Clear());

        var asiento = AsientoContable.Reconstruir(
            Guid.CreateVersion7(),
            "AS-0001",
            Guid.CreateVersion7(),
            fecha,
            TipoAsiento.Diario,
            OrigenAsiento.Manual,
            "Asiento de prueba",
            EstadoAsiento.Borrador,
            Guid.CreateVersion7(),
            null,
            null,
            null,
            Dinero.DeDolares(10m),
            Dinero.DeDolares(10m),
            new string('a', 64),
            [
                new LineaAsiento(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Dinero.DeDolares(10m), Dinero.Cero, null),
                new LineaAsiento(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Dinero.Cero, Dinero.DeDolares(10m), null),
            ]);
        Assert.False(asiento.Lineas is List<LineaAsiento>);
        Assert.Throws<NotSupportedException>(() => ((ICollection<LineaAsiento>)asiento.Lineas).Clear());
    }

    [Fact]
    public void FailFast_ReglaCumplimientoMatrizYReporteEmitido_RechazanValoresInvalidosSinFallback()
    {
        var reglaSinOperador = ReglaCumplimiento.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            "R-001",
            "Regla mal formada",
            TipoControlCumplimiento.Preventivo,
            MomentoControlCumplimiento.Transaccion,
            "sin operador relacional",
            SeveridadReglaCumplimiento.Bloqueo);
        Assert.True(reglaSinOperador.EsFallo);
        Assert.Equal("E-REG-REGLA-EXPRESION", reglaSinOperador.Error.Codigo);

        var reglaRehidratadaCorrupta = ReglaCumplimiento.Rehidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            "R-002",
            "Regla corrupta",
            TipoControlCumplimiento.Preventivo,
            MomentoControlCumplimiento.Transaccion,
            "texto sin operador",
            SeveridadReglaCumplimiento.Bloqueo);
        var evalCorrupta = reglaRehidratadaCorrupta.Evaluar(10, 100);
        Assert.True(evalCorrupta.EsFallo);
        Assert.Equal("E-REG-REGLA-EXPRESION", evalCorrupta.Error.Codigo);

        var matrizInvalida = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            (TipoActivoCalificacion)999,
            null,
            "A",
            MetodoCalificacion.DiasMora,
            0,
            15,
            0,
            1_000_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(matrizInvalida.EsFallo);

        Assert.True(ReporteEmitido.ParsearEstado("ESTADO_CORRUPTO").EsFallo);
        Assert.True(ReporteEmitido.ParsearTipo("TIPO_CORRUPTO").EsFallo);
        Assert.True(ReporteEmitido.ParsearClase("CLASE_CORRUPTA").EsFallo);
        Assert.Equal(EstadoReporteEmitido.Firmado, ReporteEmitido.ParsearEstado("FIRMADO").Valor);
        Assert.Equal(ClaseReporteEmitido.Normativo, ReporteEmitido.ParsearClase("NORMATIVO").Valor);
    }
}
