using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Cargo asignado a una cuenta de ahorros: foto del catálogo, vencimientos de los recurrentes, cobro, exoneración e
/// inactivación. Los montos de la comisión de retiro son casos de redondeo conocidos (2,5 % de 615 → 15,375, etc.),
/// llevados a USD.
/// </summary>
public sealed class CargoCuentaAhorroTests
{
    private static readonly Guid Cuenta = Guid.CreateVersion7();
    private static readonly DateOnly Apertura = new(2026, 10, 9);

    private static Cargo Catalogo(
        MomentoCargo momento, decimal monto = 3m, int? mes = null, int? dia = null, int? intervalo = null,
        TipoCalculoCargo calculo = TipoCalculoCargo.Fijo, string nombre = "Cargo") =>
        Cargo.Crear(nombre, monto, AplicaCargoA.Ahorro, momento,
            tipoCalculo: calculo, mesCobro: mes, diaCobro: dia, intervalo: intervalo);

    private static CargoCuentaAhorro Asignar(
        Cargo cargo, DateOnly? hoy = null, DateOnly? vence = null, decimal? valor = null) =>
        CargoCuentaAhorro.Asignar(Cuenta, cargo, Apertura, hoy ?? Apertura, vence, valor);

    private static CargoCuentaAhorro Mensual(DateOnly? hoy = null, int dia = 15, int intervalo = 1, decimal monto = 3m) =>
        Asignar(Catalogo(MomentoCargo.Mensual, monto, mes: 1, dia: dia, intervalo: intervalo), hoy);

    // ---- Asignación: vencimiento y pendiente --------------------------------------------------

    [Fact]
    public void FechaEspecifica_ExigeSuFechaYNoPuedeSerAnteriorALaApertura()
    {
        var cargo = Catalogo(MomentoCargo.FechaEspecifica, 10m);

        Assert.Contains("exige la fecha", Assert.Throws<DomainException>(() => Asignar(cargo)).Message);
        Assert.Contains("anterior a la apertura",
            Assert.Throws<DomainException>(() => Asignar(cargo, vence: Apertura.AddDays(-1))).Message);

        var asignado = Asignar(cargo, vence: new DateOnly(2026, 11, 1));

        Assert.Equal(new DateOnly(2026, 11, 1), asignado.FechaVencimiento);
        Assert.Equal(10m, asignado.MontoPendiente);
        Assert.Equal(EstadoCargoCuenta.Activo, asignado.Estado);
        Assert.Equal(cargo.Id, asignado.CargoId);
        Assert.Equal("Cargo", asignado.Nombre);
    }

    [Fact]
    public void Activacion_NaceConElMontoPendienteYSinVencimiento()
    {
        var asignado = Asignar(Catalogo(MomentoCargo.ActivacionCuenta, 2.5m));

        Assert.Equal(2.5m, asignado.MontoPendiente);
        Assert.Null(asignado.FechaVencimiento);
    }

    [Theory]
    [InlineData(TipoCalculoCargo.Fijo)]
    [InlineData(TipoCalculoCargo.PorcentajeDelMonto)]
    public void ComisionDeRetiro_NaceSinPendiente(TipoCalculoCargo calculo)
    {
        // Un cargo de retiro o de inactividad nace con el pendiente en cero; se calcula al ocurrir el evento.
        var asignado = Asignar(Catalogo(MomentoCargo.Retiro, 2.5m, calculo: calculo));

        Assert.Equal(0m, asignado.MontoPendiente);
        Assert.Equal(calculo, asignado.TipoCalculo);
        Assert.Equal(2.5m, asignado.Valor);
    }

    [Fact]
    public void ElValorPuedeSobrescribirseAlAsignar_SinSalirDeLasReglasDelCatalogo()
    {
        var cargo = Catalogo(MomentoCargo.FechaEspecifica, 10m);

        var asignado = Asignar(cargo, vence: new DateOnly(2026, 11, 1), valor: 7.25m);

        Assert.Equal(7.25m, asignado.Valor);
        Assert.Equal(7.25m, asignado.MontoPendiente);
        Assert.Contains("máximo 2 decimales", Assert.Throws<DomainException>(() =>
            Asignar(cargo, vence: new DateOnly(2026, 11, 1), valor: 7.255m)).Message);
        Assert.Contains("mayor a cero", Assert.Throws<DomainException>(() =>
            Asignar(cargo, vence: new DateOnly(2026, 11, 1), valor: 0m)).Message);
    }

    [Fact]
    public void ExigeUnCargoActivoYDeAhorros()
    {
        var inactivo = Catalogo(MomentoCargo.FechaEspecifica);
        inactivo.Desactivar();
        var deCliente = Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion);

        Assert.Contains("no está activo", Assert.Throws<DomainException>(() =>
            Asignar(inactivo, vence: new DateOnly(2026, 11, 1))).Message);
        Assert.Contains("no es un cargo de ahorros",
            Assert.Throws<DomainException>(() => Asignar(deCliente)).Message);
    }

    [Theory]
    [InlineData(Cargo.MaximoIntervaloSemanal + 1)]
    [InlineData(999_999)]
    [InlineData(int.MaxValue)]
    public void Semanal_ConIntervaloSobrescritoFueraDelTope_SeRechazaComoReglaDeNegocio(int intervalo)
    {
        // El intervalo se puede sobrescribir al asignar: sin tope, 7 × intervalo desbordaba y AddDays lanzaba
        // ArgumentOutOfRangeException al abrir cualquier cuenta del producto.
        var cargo = Catalogo(MomentoCargo.Semanal, 1m, intervalo: 2);

        var ex = Assert.Throws<DomainException>(() =>
            CargoCuentaAhorro.Asignar(Cuenta, cargo, Apertura, Apertura, intervalo: intervalo));

        Assert.Contains($"1 a {Cargo.MaximoIntervaloSemanal}", ex.Message);
    }

    [Theory]
    [InlineData(MomentoCargo.Mensual, 0, 15, 1)]
    [InlineData(MomentoCargo.Mensual, 13, 15, 1)]
    [InlineData(MomentoCargo.Mensual, 2, 30, 1)]
    [InlineData(MomentoCargo.Mensual, 1, 0, 1)]
    [InlineData(MomentoCargo.Mensual, 1, 15, 0)]
    [InlineData(MomentoCargo.Mensual, 1, 15, 13)]
    [InlineData(MomentoCargo.Mensual, 1, 15, int.MaxValue)]
    [InlineData(MomentoCargo.Anual, 0, 15, null)]
    [InlineData(MomentoCargo.Anual, 2, 30, null)]
    public void MensualYAnual_ConCalendarioSobrescritoInvalido_LanzaDomainException(
        MomentoCargo momento, int mes, int dia, int? intervalo)
    {
        var cargo = Catalogo(momento, 3m, mes: 1, dia: 15, intervalo: momento == MomentoCargo.Mensual ? 1 : null);

        Assert.Throws<DomainException>(() =>
            CargoCuentaAhorro.Asignar(Cuenta, cargo, Apertura, Apertura, mesCobro: mes, diaCobro: dia, intervalo: intervalo));
    }

    // ---- Vencimientos de los recurrentes ---------------------------------------------------------

    [Theory]
    [InlineData(2026, 10, 9, 2026, 12, 31)]   // este año, todavía no llegó
    [InlineData(2026, 12, 31, 2026, 12, 31)]  // el mismo día: vence hoy
    [InlineData(2027, 1, 1, 2027, 12, 31)]    // ya pasó: el del año siguiente
    public void Anual_ElPrimerVencimientoEsElMesYDiaMasCercanoSinPasarse(
        int a, int m, int d, int ea, int em, int ed)
    {
        var asignado = Asignar(Catalogo(MomentoCargo.Anual, 12m, mes: 12, dia: 31), new DateOnly(a, m, d));

        Assert.Equal(new DateOnly(ea, em, ed), asignado.FechaVencimiento);
    }

    [Theory]
    [InlineData(2026, 10, 9, 1, 2026, 10, 15)]    // cada mes, el 15
    [InlineData(2026, 10, 15, 1, 2026, 10, 15)]   // vence hoy
    [InlineData(2026, 10, 16, 1, 2026, 11, 15)]   // ya pasó el 15: el mes que viene
    [InlineData(2026, 10, 16, 3, 2027, 1, 15)]    // cada 3 meses desde enero: ene, abr, jul, oct, ene
    [InlineData(2026, 10, 9, 3, 2026, 10, 15)]
    public void Mensual_AvanzaDeAIntervaloDesdeElMesDePartida(
        int a, int m, int d, int intervalo, int ea, int em, int ed)
    {
        var asignado = Mensual(new DateOnly(a, m, d), dia: 15, intervalo: intervalo);

        Assert.Equal(new DateOnly(ea, em, ed), asignado.FechaVencimiento);
    }

    [Fact]
    public void Mensual_ConDia31_UsaElUltimoDiaDeLosMesesCortosYVuelveAl31()
    {
        var febrero = Mensual(new DateOnly(2026, 2, 1), dia: 31);
        Assert.Equal(new DateOnly(2026, 2, 28), febrero.FechaVencimiento);

        // Bisiesto: el último día de febrero es el 29.
        Assert.Equal(new DateOnly(2028, 2, 29), Mensual(new DateOnly(2028, 2, 1), dia: 31).FechaVencimiento);

        // Cobrado el de febrero, el siguiente es el 31 de marzo y no un 28 arrastrado.
        febrero.Pagar(3m, new DateOnly(2026, 2, 28), "T");
        Assert.Equal(new DateOnly(2026, 3, 31), febrero.FechaVencimiento);
        febrero.Pagar(3m, new DateOnly(2026, 3, 31), "T");
        Assert.Equal(new DateOnly(2026, 4, 30), febrero.FechaVencimiento);
    }

    [Fact]
    public void Semanal_SinAncla_EmpiezaDespuesDeUnIntervalo()
    {
        var asignado = Asignar(Catalogo(MomentoCargo.Semanal, 1m, intervalo: 2));

        Assert.Equal(Apertura.AddDays(14), asignado.FechaVencimiento);
    }

    [Fact]
    public void Semanal_ConAncla_AvanzaDeASemanasHastaAlcanzarLaFecha()
    {
        // Ancla del martes 1 de septiembre, cada semana: 8, 15, 22, 29, 6 oct, 13 oct (primero >= 9 oct).
        var asignado = Asignar(Catalogo(MomentoCargo.Semanal, 1m, intervalo: 1), vence: new DateOnly(2026, 9, 1));

        Assert.Equal(new DateOnly(2026, 10, 13), asignado.FechaVencimiento);
        Assert.Equal(DayOfWeek.Tuesday, asignado.FechaVencimiento!.Value.DayOfWeek);
    }

    // ---- Cobro ------------------------------------------------------------------------------------

    [Fact]
    public void Pagar_ParcialYLuegoCompleto_DejaElCargoPagado()
    {
        var cargo = Asignar(Catalogo(MomentoCargo.FechaEspecifica, 10m), vence: new DateOnly(2026, 11, 1));

        cargo.Pagar(4m, new DateOnly(2026, 11, 1), "CAJERO");
        Assert.Equal(6m, cargo.MontoPendiente);
        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);

        cargo.Pagar(6m, new DateOnly(2026, 11, 2), "CAJERO");

        Assert.Equal(0m, cargo.MontoPendiente);
        Assert.Equal(10m, cargo.MontoPagado);
        Assert.Equal(EstadoCargoCuenta.Pagado, cargo.Estado);
        Assert.Equal(2, cargo.Abonos.Count);
        Assert.All(cargo.Abonos, a => Assert.Equal(TipoAbonoCargo.Pago, a.Tipo));
    }

    [Theory]
    [InlineData("0", "mayor a cero")]
    [InlineData("-1", "mayor a cero")]
    [InlineData("10.01", "saldo pendiente")]   // más de lo pendiente
    public void Pagar_ConMontoInvalido_Lanza(string monto, string motivo)
    {
        var cargo = Asignar(Catalogo(MomentoCargo.FechaEspecifica, 10m), vence: new DateOnly(2026, 11, 1));

        var ex = Assert.Throws<DomainException>(() => cargo.Pagar(
            decimal.Parse(monto, System.Globalization.CultureInfo.InvariantCulture), new DateOnly(2026, 11, 1), "T"));

        Assert.Contains(motivo, ex.Message);
        Assert.Equal(10m, cargo.MontoPendiente);
        Assert.Empty(cargo.Abonos);
    }

    [Fact]
    public void Pagar_UnCargoYaPagadoOExoneradoOInactivo_Lanza()
    {
        var pagado = Asignar(Catalogo(MomentoCargo.Manual, 5m));
        pagado.Pagar(5m, Apertura, "T");
        var exonerado = Asignar(Catalogo(MomentoCargo.Manual, 5m));
        exonerado.Exonerar("Socio histórico", Apertura, "T");
        var inactivo = Mensual();
        inactivo.Inactivar(Apertura);

        Assert.Contains("está Pagado", Assert.Throws<DomainException>(() => pagado.Pagar(1m, Apertura, "T")).Message);
        Assert.Contains("está Exonerado",
            Assert.Throws<DomainException>(() => exonerado.Pagar(1m, Apertura, "T")).Message);
        Assert.Contains("está Inactivo",
            Assert.Throws<DomainException>(() => inactivo.Pagar(1m, Apertura, "T")).Message);
    }

    [Fact]
    public void Mensual_AlCobrarse_PasaAlSiguienteVencimientoConElMontoCompleto()
    {
        var cargo = Mensual(new DateOnly(2026, 10, 9));

        cargo.Pagar(3m, new DateOnly(2026, 10, 15), "T");

        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);
        Assert.Equal(3m, cargo.MontoPendiente);
        Assert.Equal(new DateOnly(2026, 11, 15), cargo.FechaVencimiento);
        Assert.Equal(3m, cargo.MontoPagado);
    }

    [Fact]
    public void Anual_AlCobrarse_VenceElAnioSiguiente()
    {
        var cargo = Asignar(Catalogo(MomentoCargo.Anual, 12m, mes: 12, dia: 31));

        cargo.Pagar(12m, new DateOnly(2026, 12, 31), "T");

        Assert.Equal(new DateOnly(2027, 12, 31), cargo.FechaVencimiento);
        Assert.Equal(12m, cargo.MontoPendiente);
    }

    [Fact]
    public void LosRecurrentes_NoSeCobranAntesDeSuVencimiento()
    {
        var cargo = Mensual(new DateOnly(2026, 10, 9));

        var ex = Assert.Throws<DomainException>(() => cargo.Pagar(3m, new DateOnly(2026, 10, 14), "T"));

        Assert.Contains("no se cobra antes de su vencimiento", ex.Message);
        Assert.Equal(new DateOnly(2026, 10, 15), cargo.FechaVencimiento);
        Assert.Equal(0m, cargo.MontoPagado);
    }

    // ---- Exoneración -------------------------------------------------------------------------------

    [Fact]
    public void Exonerar_UnCargoDeUnaVez_LoDejaExonerado()
    {
        var cargo = Asignar(Catalogo(MomentoCargo.Manual, 5m));
        cargo.Pagar(2m, Apertura, "T");

        cargo.Exonerar("Condonado por gerencia", Apertura, "SUP");

        Assert.Equal(EstadoCargoCuenta.Exonerado, cargo.Estado);
        Assert.Equal(0m, cargo.MontoPendiente);
        Assert.Equal(3m, cargo.MontoExonerado);
        Assert.Equal(2m, cargo.MontoPagado);
        Assert.Equal(TipoAbonoCargo.Exoneracion, cargo.Abonos[^1].Tipo);
        Assert.Equal("Condonado por gerencia", cargo.Abonos[^1].Motivo);
    }

    [Fact]
    public void Exonerar_UnRecurrente_PerdonaSoloElPeriodo()
    {
        // Exonerar suma lo pendiente a lo exonerado y, en los recurrentes, reinicia el cargo y avanza el vencimiento.
        var cargo = Mensual(new DateOnly(2026, 10, 9));

        cargo.Exonerar("Mes de gracia", new DateOnly(2026, 10, 15), "SUP");

        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);
        Assert.Equal(3m, cargo.MontoExonerado);
        Assert.Equal(3m, cargo.MontoPendiente);
        Assert.Equal(new DateOnly(2026, 11, 15), cargo.FechaVencimiento);
    }

    [Fact]
    public void Exonerar_ExigeMotivoYAlgoPendiente()
    {
        var cargo = Asignar(Catalogo(MomentoCargo.Manual, 5m));

        Assert.Contains("exige motivo",
            Assert.Throws<DomainException>(() => cargo.Exonerar(" ", Apertura, "SUP")).Message);
        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);

        cargo.Exonerar("Motivo", Apertura, "SUP");
        Assert.Contains("está Exonerado",
            Assert.Throws<DomainException>(() => cargo.Exonerar("Otra vez", Apertura, "SUP")).Message);
    }

    [Fact]
    public void Exonerar_LaComisionDeRetiro_NoSePermite()
    {
        // La comisión de retiro no se exonera.
        var comision = Asignar(Catalogo(MomentoCargo.Retiro, 1m));

        var ex = Assert.Throws<DomainException>(() => comision.Exonerar("Motivo", Apertura, "SUP"));

        Assert.Contains("no admite exoneración", ex.Message);
    }

    // ---- Inactivación --------------------------------------------------------------------------------

    [Fact]
    public void Inactivar_UnRecurrenteAlDia_LoDaDeBaja()
    {
        var cargo = Mensual(new DateOnly(2026, 10, 9));

        cargo.Inactivar(new DateOnly(2026, 10, 10));

        Assert.Equal(EstadoCargoCuenta.Inactivo, cargo.Estado);
        Assert.Equal(new DateOnly(2026, 10, 10), cargo.FechaInactivacion);
        Assert.Equal(0m, cargo.MontoPendiente);
    }

    [Fact]
    public void Inactivar_SoloRecurrentes()
    {
        var unico = Asignar(Catalogo(MomentoCargo.Manual, 5m));

        var ex = Assert.Throws<DomainException>(() => unico.Inactivar(Apertura));

        Assert.Contains("recurrentes", ex.Message);
        Assert.Equal(EstadoCargoCuenta.Activo, unico.Estado);
    }

    [Fact]
    public void Inactivar_UnRecurrenteVencido_SeRechaza()
    {
        // No se inactiva un cargo que ya está vencido.
        var cargo = Mensual(new DateOnly(2026, 10, 9));

        var ex = Assert.Throws<DomainException>(() => cargo.Inactivar(new DateOnly(2026, 10, 16)));

        Assert.Contains("cóbrelo o exonérelo", ex.Message);
        Assert.Equal(EstadoCargoCuenta.Activo, cargo.Estado);
    }

    // ---- Vencidos --------------------------------------------------------------------------------------

    [Fact]
    public void EstaVencido_SoloSiEstaActivoConPendienteYLlegoSuFecha()
    {
        var cargo = Asignar(Catalogo(MomentoCargo.FechaEspecifica, 10m), vence: new DateOnly(2026, 11, 1));

        Assert.False(cargo.EstaVencido(new DateOnly(2026, 10, 31)));
        Assert.True(cargo.EstaVencido(new DateOnly(2026, 11, 1)));
        Assert.True(cargo.EstaVencido(new DateOnly(2026, 12, 1)));

        cargo.Pagar(10m, new DateOnly(2026, 11, 1), "T");
        Assert.False(cargo.EstaVencido(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void EstaVencido_UnCargoPorEventoNuncaLoEsta()
    {
        Assert.False(Asignar(Catalogo(MomentoCargo.Retiro, 1m)).EstaVencido(new DateOnly(2030, 1, 1)));
        Assert.False(Asignar(Catalogo(MomentoCargo.ActivacionCuenta, 1m)).EstaVencido(new DateOnly(2030, 1, 1)));
    }

    // ---- Comisión por evento (oráculo SavingsAccountChargeRoundingTest) ----------------------------------

    [Theory]
    [InlineData(615, "15.38")]   // 615 × 2,5 % = 15,375 → 15,38
    [InlineData(614.6, "15.36")] // 15,365: el empate va al centavo par (HALF_EVEN); HALF_UP daría 15,37
    [InlineData(14.6, "0.36")]   // 0,365: empate hacia el 6, par
    [InlineData(24, "0.60")]     // 24 × 2,5 % = 0,60
    [InlineData(20, "0.50")]     // 20 × 2,5 % = 0,50
    [InlineData(0.01, "0.00")]   // 0,01 × 2,5 % = 0,00025 → no llega al centavo
    [InlineData(0, "0.00")]
    public void ComisionPorcentual_SeRedondeaAlCentavo(double retiro, string esperado)
    {
        var comision = Asignar(Catalogo(MomentoCargo.Retiro, 2.5m, calculo: TipoCalculoCargo.PorcentajeDelMonto));

        Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture),
            comision.CalcularComisionPorEvento((decimal)retiro));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(5000)]
    public void ComisionFija_NoDependeDelMontoDelRetiro(double retiro)
    {
        var comision = Asignar(Catalogo(MomentoCargo.Retiro, 1.5m));

        Assert.Equal(1.5m, comision.CalcularComisionPorEvento((decimal)retiro));
    }

    [Fact]
    public void ComisionPorEvento_UnCargoQueNoEsPorEvento_Lanza()
    {
        var mensual = Mensual();

        Assert.Contains("no se cobra por evento",
            Assert.Throws<DomainException>(() => mensual.CalcularComisionPorEvento(100m)).Message);
        Assert.Contains("no se cobra por evento",
            Assert.Throws<DomainException>(() => mensual.RegistrarCobroPorEvento(1m, Apertura, "T")).Message);
    }

    // ---- Cierre de la cuenta ----------------------------------------------------------------------

    [Fact]
    public void ExigeResolverseAlCerrar_SoloLoVencidoConPendienteOElCargoDeCierre()
    {
        var vencido = Asignar(Catalogo(MomentoCargo.FechaEspecifica, 10m), vence: new DateOnly(2026, 11, 1));
        var futuro = Asignar(Catalogo(MomentoCargo.FechaEspecifica, 10m), vence: new DateOnly(2026, 12, 1));
        var porEvento = Asignar(Catalogo(MomentoCargo.Retiro, 1m));
        var cierre = Asignar(Catalogo(MomentoCargo.CierreCuenta, 2m));
        var pagado = Asignar(Catalogo(MomentoCargo.Manual, 5m));
        pagado.Pagar(5m, Apertura, "T");
        var hoy = new DateOnly(2026, 11, 20);

        Assert.True(vencido.ExigeResolverseAlCerrar(hoy));
        Assert.False(futuro.ExigeResolverseAlCerrar(hoy));
        Assert.False(porEvento.ExigeResolverseAlCerrar(hoy));
        Assert.True(cierre.ExigeResolverseAlCerrar(hoy));   // sin fecha: el cobro de cierre se resuelve antes
        Assert.False(pagado.ExigeResolverseAlCerrar(hoy));
    }

    [Fact]
    public void DarDeBajaPorCierre_DejaElCargoInactivoSinPendienteYConservaLoCobrado()
    {
        var cargo = Mensual(new DateOnly(2026, 10, 9));
        cargo.Pagar(3m, new DateOnly(2026, 10, 15), "T");

        cargo.DarDeBajaPorCierre(new DateOnly(2026, 11, 1));

        Assert.Equal(EstadoCargoCuenta.Inactivo, cargo.Estado);
        Assert.Equal(new DateOnly(2026, 11, 1), cargo.FechaInactivacion);
        Assert.Equal(0m, cargo.MontoPendiente);
        Assert.Equal(3m, cargo.MontoPagado);
    }

    [Fact]
    public void DarDeBajaPorCierre_NoTocaUnCargoQueYaTerminoPorOtraVia()
    {
        var pagado = Asignar(Catalogo(MomentoCargo.Manual, 5m));
        pagado.Pagar(5m, Apertura, "T");

        pagado.DarDeBajaPorCierre(Apertura.AddDays(1));

        Assert.Equal(EstadoCargoCuenta.Pagado, pagado.Estado);
        Assert.Null(pagado.FechaInactivacion);
    }

    [Fact]
    public void CobroPorEvento_LlevaLaCuentaDelTotalCobradoYSigueActivo()
    {
        var comision = Asignar(Catalogo(MomentoCargo.Retiro, 1.5m));

        comision.RegistrarCobroPorEvento(1.5m, Apertura, "T");
        comision.RegistrarCobroPorEvento(1.5m, Apertura.AddDays(1), "T");

        Assert.Equal(3m, comision.MontoPagado);
        Assert.Equal(0m, comision.MontoPendiente);
        Assert.Equal(EstadoCargoCuenta.Activo, comision.Estado);
        Assert.Equal(2, comision.Abonos.Count);
    }

    [Fact]
    public void Recurrente_EnFechaDeVencimientoExacta_ExigeCobroYNoSePuedeInactivar()
    {
        var cargo = Mensual(new DateOnly(2026, 10, 9), dia: 15);
        var vence = new DateOnly(2026, 10, 15);

        Assert.Throws<DomainException>(() => cargo.ExigirCobrable(3m, vence.AddDays(-1)));
        cargo.ExigirCobrable(3m, vence);

        var ex = Assert.Throws<DomainException>(() => cargo.Inactivar(vence));
        Assert.Contains("cóbrelo o exonérelo", ex.Message);

        cargo.Inactivar(vence.AddDays(-1));
        Assert.Equal(EstadoCargoCuenta.Inactivo, cargo.Estado);
    }

    [Fact]
    public void CalcularComisionPorEvento_BaseCeroONegativaConFijo_DevuelveCero()
    {
        var comision = Asignar(Catalogo(MomentoCargo.Retiro, 2.5m, calculo: TipoCalculoCargo.Fijo));

        Assert.Equal(0m, comision.CalcularComisionPorEvento(0m));
        Assert.Equal(0m, comision.CalcularComisionPorEvento(-10m));
        Assert.Equal(2.5m, comision.CalcularComisionPorEvento(1m));
    }
}
