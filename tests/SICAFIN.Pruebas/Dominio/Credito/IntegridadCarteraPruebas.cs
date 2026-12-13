using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Garantias;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.RiesgoCrediticio;
using Prestamo = SICAFIN.Dominio.Credito.Credito;

namespace SICAFIN.Pruebas.Dominio.Credito;

[Trait("Categoria", "Dominio")]
public sealed class IntegridadCarteraPruebas
{
    private static readonly DateOnly Inicio = new(2026, 1, 15);

    [Fact]
    public void PagoQueRegularizaCuotaSaleDeNoDevenga()
    {
        var credito = CrearCredito(cartera: EstadoCarteraCredito.NoDevenga);
        var pago = credito.AplicarPago(Id(), Id(), Id(), Valor(5100), Inicio.AddDays(40), []);
        Assert.True(pago.EsExito);
        Assert.Equal(EstadoCredito.Vigente, credito.Estado);
        Assert.Equal(EstadoCarteraCredito.PorVencer, credito.EstadoCartera);
        Assert.Equal(0, credito.DiasMora);
        Assert.Equal(Valor(5000), credito.SaldoCapital);
    }

    [Fact]
    public void ReversoDeInteresReabreCreditoSinCapitalYRestituyeMora()
    {
        var credito = CrearCredito(EstadoCredito.Cancelado);
        var detalle = PagoDetalleCredito.Crear(Id(), Id(), credito.Cuotas[0].CuotaId,
            1, null, ComponentePago.Interes, Valor(100)).Valor;

        var reverso = credito.RevertirPago([detalle], [], Inicio.AddMonths(1).AddDays(3));

        Assert.True(reverso.EsExito);
        Assert.Equal(EstadoCredito.Vigente, credito.Estado);
        Assert.Equal(Dinero.Cero, credito.SaldoCapital);
        Assert.Equal(Valor(100), credito.Cuotas[0].InteresPendiente);
        Assert.Equal(3, credito.DiasMora);
    }

    [Fact]
    public void ReversoSumaMoraPorCargoAntesDeMutar()
    {
        var credito = CrearCredito(EstadoCredito.Cancelado);
        var cuota = credito.Cuotas[0];
        var cargo = CargoCredito.Reconstruir(Id(), cuota.CuotaId, cuota.Capital,
            Valor(100), Valor(100), Dinero.Cero, null);
        var pago = Id();
        PagoDetalleCredito Mora(long valor) => PagoDetalleCredito.Crear(
            Id(), pago, cuota.CuotaId, 1, cargo.CargoId, ComponentePago.Mora, Valor(valor)).Valor;

        var invalido = credito.RevertirPago([Mora(60), Mora(60)], [cargo], Inicio.AddMonths(3));
        Assert.Equal("E-CRE-CARGO-REVERSO", invalido.Error.Codigo);
        Assert.Equal(Valor(100), cargo.Pagado);
        Assert.Same(cuota, credito.Cuotas[0]);
        Assert.Equal(EstadoCredito.Cancelado, credito.Estado);

        var valido = credito.RevertirPago([Mora(40), Mora(60)], [cargo], Inicio.AddMonths(3));
        Assert.True(valido.EsExito);
        Assert.Single(valido.Valor.CargosRestaurados);
        Assert.Equal(Dinero.Cero, cargo.Pagado);
        Assert.Equal(EstadoCredito.Vigente, credito.Estado);
    }

    [Fact]
    public void PagoNoAceptaDetallesAjenosNiCargosDuplicados()
    {
        var credito = CrearCredito();
        var cuota = credito.Cuotas[0];
        var detalle = PagoDetalleCredito.Crear(Id(), Id(), cuota.CuotaId, 1, null, ComponentePago.Capital, Valor(1)).Valor;
        Assert.True(PagoCredito.Crear(Id(), Id(), credito.CreditoId, Id(), Valor(1), [detalle]).EsFallo);
        var cargo = CargoCredito.CrearMora(Id(), cuota.CuotaId, cuota.Capital, cuota.Capital, Valor(10)).Valor;
        var pago = credito.AplicarPago(Id(), Id(), Id(), Valor(20), Inicio.AddMonths(2), [cargo, cargo]);
        Assert.True(pago.EsFallo);
        Assert.Equal(Dinero.Cero, cargo.Pagado);
        Assert.Same(cuota, credito.Cuotas[0]);
    }

    [Fact]
    public void DesembolsoConNovacionVerificaElFlujoNetoReal()
    {
        var credito = CrearCredito(EstadoCredito.Concedido);
        var segmentoId = Id();
        var maxima = TasaMaxima.Rehidratar(Id(), segmentoId, Id(), 200_000, Inicio, null, DateTimeOffset.UnixEpoch);
        var segmento = SegmentoCredito.Crear(segmentoId, "CONS", "Consumo", [maxima]).Valor;
        var res = credito.Desembolsar(Id(), Id(), Id(), Inicio, segmento, Tasa.Cero, credito.Monto, Valor(5000));
        Assert.True(res.EsFallo);
        Assert.Equal(EstadoCredito.Concedido, credito.Estado);
        Assert.Null(credito.Desembolso);
    }

    [Fact]
    public void BloqueoConFechaInvalidaPreservaSaldo()
    {
        var cuenta = Cuenta();
        var res = ReglasGarantiaCredito.BloquearAhorroGarante(
            CrearCredito(), cuenta.SocioId, Tasa.CienPorCiento, cuenta, cuenta.SaldoDisponible, default);
        Assert.Equal("E-AHO-FECHA-INVALIDA", res.Error.Codigo);
        Assert.Equal(Dinero.Cero, cuenta.SaldoBloqueado);
    }

    [Fact]
    public void LiberacionValidaTodoElLoteAntesDeModificarVinculosYBloqueos()
    {
        var credito = CrearCredito(EstadoCredito.Cancelado);
        var cuenta = Cuenta(100);
        var vinculo = VinculoGarantiaCredito.Crear(credito.CreditoId, Id(), Valor(100), Inicio, Valor(100)).Valor;
        BloqueoAhorro Bloqueo(Guid id) => BloqueoAhorro.CrearBloqueoCredito(
            Id(), cuenta.CuentaAhorroId, TipoBloqueoAhorro.Garante, id, Valor(60), Inicio).Valor;
        var bloqueo = Bloqueo(credito.CreditoId);
        var cuentas = new Dictionary<Guid, CuentaAhorro> { [cuenta.CuentaAhorroId] = cuenta };
        var fecha = Inicio.AddMonths(4);

        Assert.True(ReglasGarantiaCredito.LiberarAlCancelarCredito(credito, fecha, [vinculo], [bloqueo, Bloqueo(Id())], cuentas).EsFallo);
        Assert.True(ReglasGarantiaCredito.LiberarAlCancelarCredito(credito, fecha, [vinculo], [bloqueo], new Dictionary<Guid, CuentaAhorro>()).EsFallo);
        Assert.True(ReglasGarantiaCredito.LiberarAlCancelarCredito(credito, fecha, [vinculo], [bloqueo, Bloqueo(credito.CreditoId)], cuentas).EsFallo);
        Assert.Null(vinculo.Hasta);
        Assert.Equal(EstadoBloqueoAhorro.Vigente, bloqueo.Estado);
        Assert.Equal(Valor(100), cuenta.SaldoBloqueado);
        Assert.True(ReglasGarantiaCredito.LiberarAlCancelarCredito(credito, fecha, [vinculo], [bloqueo], cuentas).EsExito);
        Assert.Equal(fecha, vinculo.Hasta);
        Assert.Equal(EstadoBloqueoAhorro.Liberado, bloqueo.Estado);
        Assert.Equal(Valor(40), cuenta.SaldoBloqueado);
    }

    [Fact]
    public void ParcialConservaAbonosYVencimientosPrevios()
    {
        var credito = CrearCredito();
        Assert.True(credito.AplicarPago(Id(), Id(), Id(), Valor(200), Inicio.AddDays(2), []).EsExito);
        var calc = CancelacionAnticipada.Calcular(credito, Inicio.AddDays(3), false,
            TipoRecalculoPrecancelacion.ReduceCuota, Valor(500), [], 360, MetodoAmortizacion.Aleman);
        Assert.True(calc.EsExito);
        var cuotas = calc.Valor.CuotasActualizadas;
        Assert.Equal(Valor(100), cuotas[0].CapitalPagado);
        Assert.Equal(Valor(100), cuotas[0].InteresPagado);
        Assert.Equal(EstadoCuotaCredito.Parcial, cuotas[0].Estado);
        Assert.Equal(9400, cuotas.Sum(c => c.Capital.Centavos - c.CapitalPagado.Centavos));
        Assert.Equal(credito.Cuotas.Select(c => c.Vencimiento), cuotas.Select(c => c.Vencimiento));
    }

    [Fact]
    public void ParcialNoReprogramaDeudaVencida()
    {
        var credito = CrearCredito();
        var calc = CancelacionAnticipada.Calcular(credito, Inicio.AddDays(40), false,
            TipoRecalculoPrecancelacion.ReduceCuota, Valor(500), [], 360);
        Assert.True(calc.EsFallo);
        Assert.Equal(Inicio.AddMonths(1), credito.Cuotas[0].Vencimiento);
    }

    [Fact]
    public void IndicadoresAcotanCoberturaAntesDeConvertir()
    {
        var indicadores = RevisionCartera.CalcularIndicadores([
            new(long.MaxValue, long.MaxValue, 1, long.MaxValue), new(1, 0, 0, 1)]);
        Assert.Equal(RevisionCartera.MaximoPorcentajePermitido, indicadores.CoberturaProvisiones);
        Assert.Equal(RevisionCartera.MaximoPorcentajeMorosidad, indicadores.MorosidadAmpliada);
        Assert.Throws<ArgumentException>(() => RevisionCartera.CalcularIndicadores([new(1, 0, -1, 0)]));
    }

    [Fact]
    public void InformeExigeVinculoDeAsientoAlAprobarAjuste()
    {
        var informe = InformeCalificacion.CrearBorrador(Id(), new(2026, 3, 31), Id()).Valor;
        Assert.True(informe.AgregarRenglon("CARTERA", Id(), "E", "CATEGORIA", Valor(100), Valor(100), Valor(100), Valor(20)).EsExito);
        Resultado Aprobar() => informe.Aprobar(Id(), Id(), "DIRECTIVO", Id(), "CONTROL", Id(), "Regularizar", Valor(80));
        Assert.Equal(CodigosError.Cre014, Aprobar().Error.Codigo);
        Assert.Equal(EstadoInformeCalificacion.Borrador, informe.Estado);
        Assert.True(informe.RegistrarAjuste(Id()).EsExito);
        Assert.True(Aprobar().EsExito);
    }

    [Fact]
    public void CastigoRechazaUmbralNulo()
    {
        var res = ReglasCastigoCredito.ValidarElegibilidad("VIGENTE", Valor(100), "E", Valor(100), Valor(100), 0, 0, false, "DIRECTIVO");
        Assert.Equal(ReglasCastigoCredito.CodigoErrorNoElegible, res.Error.Codigo);
    }

    [Fact]
    public void CoberturaTerritorialNormalizaLosCodigos()
    {
        var territorio = TerritorioAlivio.Crear(Id(), "11", "1101", "110101").Valor;
        Assert.True(territorio.Cubre(" 11 ", " 1101 ", " 110101 "));
    }

    private static Guid Id() => Guid.CreateVersion7();
    private static Dinero Valor(long centavos) => Dinero.DeCentavos(centavos);

    private static CuentaAhorro Cuenta(long bloqueado = 0) => CuentaAhorro.Reconstruir(
        Id(), Id(), "001", "AHORRO", "VISTA", Inicio, Valor(20000), Valor(bloqueado),
        Dinero.Cero, Dinero.Cero, null, EstadoCuentaAhorro.Activa, null, null);

    private static Prestamo CrearCredito(
        EstadoCredito estado = EstadoCredito.Vigente,
        EstadoCarteraCredito cartera = EstadoCarteraCredito.PorVencer)
    {
        var id = Id();
        var pagado = estado == EstadoCredito.Cancelado;
        CuotaCredito Cuota(int numero) => CuotaCredito.Reconstruir(
            Id(), id, numero, Inicio.AddMonths(numero), 30, Valor(5000), Valor(100),
            Valor(pagado ? 5000 : 0), Valor(pagado ? 100 : 0), Valor(numero == 1 ? 5000 : 0),
            pagado ? EstadoCuotaCredito.Pagada : EstadoCuotaCredito.Pendiente);
        var titulo = TituloCredito.Reconstruir(Id(), id, TipoTituloCredito.Pagare, "PAG", Inicio, "BOVEDA", null, null);
        return Prestamo.Reconstruir(id, "CRE-1", Id(), Id(), Id(), Valor(10000), 2, "MENSUAL",
            TipoOrigenCredito.Nueva, null, "PROPIA", "NORMAL", "NA", "COMERCIO", "VENTAS", "110101",
            null, "GQ", Inicio, Inicio.AddMonths(2), Tasa.DePorcentaje(12), Tasa.DePorcentaje(13),
            estado == EstadoCredito.Concedido ? null : Inicio, null, Dinero.Cero, Dinero.Cero,
            Valor(pagado ? 0 : 10000), Dinero.Cero, 0, cartera, estado, titulo, [Cuota(1), Cuota(2)], []);
    }
}
