using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.ProductosYAhorro;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio;

[Trait("Categoria", "Dominio")]
public sealed class Fase5DominioYConsolidacionPruebas
{
    [Fact]
    public void CreditoDesembolsar_DescuentosQueDisparanTiePorEncimaDelTope_EsRechazado()
    {
        var fecha = new DateOnly(2026, 3, 1);
        var (credito, segmento) = CrearCreditoConcedido(
            tasaNominalPorc: 15m,
            tasaMaximaPorc: 18m,
            pctEncajeProductoPorc: 0m,
            fechaConcesion: fecha);

        // Un descuento adicional del 20% sobre $1.000 a 12 meses dispara la TIE muy por encima del 18%.
        var res = credito.Desembolsar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            fecha,
            segmento,
            Tasa.Cero,
            otrosDescuentos: Dinero.DeCentavos(20_000L));

        Assert.True(res.EsFallo);
        Assert.Equal(EstadoCredito.Concedido, credito.Estado);
    }

    [Fact]
    public void CreditoRevertirPago_RestauraCuotaCargoMoraYSaldoYEstadoCartera()
    {
        var fechaConcesion = new DateOnly(2026, 1, 1);
        var (credito, segmento) = CrearCreditoConcedido(
            tasaNominalPorc: 12m,
            tasaMaximaPorc: 20m,
            pctEncajeProductoPorc: 0m,
            fechaConcesion: fechaConcesion);

        var desembolso = credito.Desembolsar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            fechaConcesion,
            segmento,
            Tasa.Cero);
        Assert.True(desembolso.EsExito);

        var primeraCuota = credito.Cuotas[0];
        var cargoMora = CargoCredito.CrearMora(
            Guid.CreateVersion7(),
            primeraCuota.CuotaId,
            primeraCuota.Capital,
            primeraCuota.Capital,
            Dinero.DeCentavos(500L)).Valor;

        var montoPago = Dinero.DeCentavos(500L + primeraCuota.TotalCuota.Centavos);
        var fechaPago = primeraCuota.Vencimiento.AddDays(10);
        var pagoRes = credito.AplicarPago(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            montoPago,
            fechaPago,
            [cargoMora]);
        Assert.True(pagoRes.EsExito);
        Assert.Equal(Dinero.Cero, cargoMora.SaldoPendiente);
        Assert.Equal(EstadoCuotaCredito.Pagada, credito.Cuotas[0].Estado);

        var reversoRes = credito.RevertirPago(pagoRes.Valor.Pago.Detalles, [cargoMora], fechaPago);
        Assert.True(reversoRes.EsExito);
        Assert.Equal(Dinero.DeCentavos(500L), cargoMora.SaldoPendiente);
        Assert.Equal(Dinero.Cero, cargoMora.Pagado);
        Assert.Equal(EstadoCuotaCredito.Vencida, credito.Cuotas[0].Estado);
        Assert.Equal(credito.Monto, credito.SaldoCapital);
        Assert.Equal(EstadoCarteraCredito.Vencida, credito.EstadoCartera);
        Assert.Equal(10, credito.DiasMora);
    }

    [Fact]
    public void Transaccion_RevertirYReconstruir_GobiernaEstadoYSeparacionDeFunciones()
    {
        var tipo = new TipoTransaccionDatos(
            Guid.CreateVersion7(),
            "DEP_AHO",
            "AHORRO",
            "I",
            AfectaEfectivo: true,
            PermitidaNorma: true,
            RequiereDobleFirma: false,
            MontoDobleFirma: Dinero.Cero);

        var operador = Guid.CreateVersion7();
        var txRes = Transaccion.Registrar(
            tipo,
            "COMP-001",
            Dinero.DeCentavos(10_000L),
            new DateOnly(2026, 3, 10),
            DateTimeOffset.UtcNow,
            operador,
            turnoId: Guid.CreateVersion7(),
            socioId: Guid.CreateVersion7());
        Assert.True(txRes.EsExito);
        var tx = txRes.Valor;

        // Mismo usuario no puede auto-aprobar el reverso.
        var autoAprobacion = tx.Revertir(Guid.CreateVersion7(), operador, aprobadoPor: operador);
        Assert.True(autoAprobacion.EsFallo);
        Assert.Equal(EstadoTransaccion.Vigente, tx.Estado);

        var supervisor = Guid.CreateVersion7();
        var rev = tx.Revertir(Guid.CreateVersion7(), operador, aprobadoPor: supervisor);
        Assert.True(rev.EsExito);
        Assert.Equal(EstadoTransaccion.Revertida, tx.Estado);
        Assert.Equal("R", tx.EstadoCodigo);

        // No permite doble reverso.
        Assert.True(tx.Revertir(Guid.CreateVersion7(), operador, aprobadoPor: supervisor).EsFallo);

        // Reconstrucción preserva estado Revertida.
        var reconstruida = Transaccion.Reconstruir(
            tx.TransaccionId,
            tx.Comprobante,
            tx.TurnoId,
            tx.TipoId,
            tx.SocioId,
            tx.ProveedorId,
            tx.DocumentoSoporte,
            tx.FechaContable,
            tx.FechaHoraRealUtc,
            tx.Valor,
            EstadoTransaccion.Revertida,
            tx.RegistradoPor,
            tx.AprobadoPor,
            tx.SolicitudAprobacionId,
            tx.AsientoId,
            tx.HashRegistro);
        Assert.True(reconstruida.EsExito);
        Assert.Equal(EstadoTransaccion.Revertida, reconstruida.Valor.Estado);
    }

    [Fact]
    public void LiquidacionHaberes_PreservaIdentidadContableConRetencionDeGarantia()
    {
        var liqRes = LiquidacionHaberes.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            new DateOnly(2026, 3, 1),
            saldoAhorro: Dinero.DeCentavos(100_000L),
            interesPendiente: Dinero.DeCentavos(5_000L),
            deudaCreditos: Dinero.DeCentavos(40_000L),
            deudaCargos: Dinero.DeCentavos(2_000L),
            retencionGarantia: Dinero.DeCentavos(20_000L),
            fechaLimite: new DateOnly(2026, 3, 31));

        Assert.True(liqRes.EsExito);
        var liq = liqRes.Valor;
        Assert.Equal(Dinero.DeCentavos(105_000L), liq.HaberesBrutos);
        Assert.Equal(Dinero.DeCentavos(20_000L), liq.RetencionGarantia);
        Assert.Equal(Dinero.DeCentavos(42_000L), liq.DeudasCompensadas);
        Assert.Equal(Dinero.DeCentavos(43_000L), liq.ValorNeto);
        Assert.Equal(
            liq.HaberesBrutos.Centavos,
            liq.RetencionGarantia.Centavos + liq.DeudasCompensadas.Centavos + liq.ValorNeto.Centavos);
    }

    [Fact]
    public void AlertaCumplimientoYPersona_SinFallbacksNiFechasSinteticas()
    {
        var alertaInvalida = AlertaCumplimiento.Rehidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DateTimeOffset.UtcNow,
            (EstadoAlertaCumplimiento)999,
            Guid.CreateVersion7(),
            null);
        Assert.Throws<ArgumentOutOfRangeException>(() => alertaInvalida.EstadoComoTexto());

        var personaParcial = Persona.Reconstruir(
            Guid.CreateVersion7(),
            "N",
            "C",
            "1710034065",
            "Ana",
            "Perez",
            null);
        Assert.Equal(default, personaParcial.FechaNacimiento);

        var personaPorObjetos = Persona.Crear(
            new DatosIdentidadPersona(
                Guid.CreateVersion7(),
                "N",
                "C",
                "1710034065",
                "Maria",
                "Lopez",
                null,
                new DateOnly(1992, 5, 14),
                "F",
                "SOLTERO"),
            new DatosPerfilSocioeconomicoPersona(
                "ECU",
                "ECU",
                "SUPERIOR",
                "EMPLEADO",
                "COMERCIO",
                Dinero.DeCentavos(150_000L)),
            DateTimeOffset.UtcNow);
        Assert.True(personaPorObjetos.EsExito);
        Assert.Equal(new DateOnly(1992, 5, 14), personaPorObjetos.Valor.FechaNacimiento);
    }

    [Fact]
    public void AlertaLavadoReportar_ConFeriadosVigentes_DesplazaFechaLimiteUafe()
    {
        var viernes = new DateOnly(2026, 4, 3);
        var lunesFeriado = new DateOnly(2026, 4, 6);
        var feriados = new HashSet<DateOnly> { lunesFeriado };

        var alerta = AlertaLavado.CrearManualCerradaParaReportar(
            Guid.CreateVersion7(),
            contraparteId: null,
            Guid.CreateVersion7(),
            transaccionId: null,
            viernes,
            Dinero.DeCentavos(500_000L),
            "Operación inusual",
            "Análisis documentado",
            Guid.CreateVersion7()).Valor;

        var ros = alerta.Reportar(Guid.CreateVersion7(), viernes, plazoRosDiasTermino: 2, feriadosVigentes: feriados);
        Assert.True(ros.EsExito);

        var limiteSinFeriado = ReporteRos.CalcularFechaLimiteEnvio(viernes, 2).Valor;
        var limiteConFeriado = ReporteRos.CalcularFechaLimiteEnvio(viernes, 2, feriados).Valor;
        Assert.Equal(new DateOnly(2026, 4, 7), limiteSinFeriado);
        Assert.Equal(new DateOnly(2026, 4, 8), limiteConFeriado);
    }

    private static (SICAFIN.Dominio.Credito.Credito Credito, SegmentoCredito Segmento) CrearCreditoConcedido(
        decimal tasaNominalPorc,
        decimal tasaMaximaPorc,
        decimal pctEncajeProductoPorc,
        DateOnly fechaConcesion)
    {
        var segmentoId = Guid.CreateVersion7();
        var tasaMax = TasaMaxima.Rehidratar(
            Guid.CreateVersion7(),
            segmentoId,
            Guid.CreateVersion7(),
            Tasa.DePorcentaje(tasaMaximaPorc).Millonesimas,
            fechaConcesion.AddDays(-30),
            null,
            DateTimeOffset.UtcNow);
        var segmento = SegmentoCredito.Crear(segmentoId, "CONS", "Consumo", [tasaMax]).Valor;

        var productoId = Guid.CreateVersion7();
        var producto = ProductoCredito.Rehidratar(
            productoId,
            "CONS-STD",
            "Consumo Estándar",
            "ACTIVO",
            segmentoId,
            "FRANCES",
            Tasa.DePorcentaje(tasaNominalPorc).Millonesimas,
            10_000L,
            5_000_000L,
            36,
            Tasa.DePorcentaje(pctEncajeProductoPorc).Millonesimas,
            0,
            Guid.CreateVersion7(),
            null,
            null,
            fechaConcesion.AddDays(-30),
            null);

        var manual = ManualCredito.Crear(Guid.CreateVersion7()).Valor;
        var versionId = Guid.CreateVersion7();
        var nivel = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.Cero,
            Dinero.DeCentavos(5_000_000L),
            NivelRiesgoAprobacion.Bajo,
            Guid.CreateVersion7(),
            1,
            DateTimeOffset.UtcNow).Valor;
        Assert.True(manual.NuevaVersion(versionId, Guid.CreateVersion7(), fechaConcesion.AddDays(-30), [nivel]).EsExito);

        var socioId = Guid.CreateVersion7();
        var solicitud = SolicitudCredito.Reconstruir(
            Guid.CreateVersion7(),
            socioId,
            productoId,
            versionId,
            Dinero.DeCentavos(100_000L),
            12,
            "Consumo personal",
            Dinero.DeCentavos(50_000L),
            Tasa.DePorcentaje(5m),
            false,
            Guid.CreateVersion7(),
            EstadoSolicitudCredito.Aprobada);

        var creditoRes = SICAFIN.Dominio.Credito.Credito.Conceder(new SolicitudConcesionCredito(
            Guid.CreateVersion7(),
            "OP-2026-001",
            solicitud,
            producto,
            segmento,
            manual,
            new MetodoAmortizacionFrances(),
            360,
            fechaConcesion,
            new DatosTituloConcesion(TipoTituloCredito.Pagare, "PAG-001", "TESORERO"),
            new MetadatosOperacionCredito("170101")));

        Assert.True(creditoRes.EsExito, creditoRes.EsFallo ? creditoRes.Error.Mensaje : null);
        return (creditoRes.Valor, segmento);
    }
}
