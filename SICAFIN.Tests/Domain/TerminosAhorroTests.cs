using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Términos de ahorro con las reglas de <c>SavingsProductDataValidator</c> y <c>SavingsProduct.update</c> de Fineract:
/// cada regla con su caso válido y su caso inválido, y la normalización de lo que no aplica.
/// </summary>
public sealed class TerminosAhorroTests
{
    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    [Fact]
    public void PorDefecto_EsMensualSaldoDiario365SinSobregiroNiBloqueo()
    {
        var t = TerminosAhorro.PorDefecto;

        Assert.Equal(PeriodoCapitalizacion.Mensual, t.Capitalizacion);
        Assert.Equal(PeriodoAbono.Mensual, t.Abono);
        Assert.Equal(MetodoSaldoInteres.SaldoDiario, t.MetodoSaldo);
        Assert.Equal(365, t.DiasDelAnio);
        Assert.Equal(0m, t.SaldoMinimoApertura);
        Assert.Null(t.BloqueoFrecuencia);
        Assert.Null(t.BloqueoUnidad);
        Assert.False(t.PermiteSobregiro);
        Assert.False(t.ExigeSaldoMinimo);
        Assert.False(t.PermiteGravamen);
        Assert.False(t.ComisionRetiroEnTransferencias);
    }

    [Fact]
    public void PorDefecto_DevuelveUnaInstanciaNuevaCadaVez()
    {
        Assert.NotSame(TerminosAhorro.PorDefecto, TerminosAhorro.PorDefecto);
        Assert.Equal(TerminosAhorro.PorDefecto, TerminosAhorro.PorDefecto);
    }

    [Theory]
    [InlineData(360)]
    [InlineData(364)]
    [InlineData(365)]
    public void DiasDelAnio_PermitidosSeAceptan(int dias) =>
        Assert.Equal(dias, TerminosAhorro.Crear(diasDelAnio: dias).DiasDelAnio);

    [Theory]
    [InlineData(0)]
    [InlineData(359)]
    [InlineData(366)]
    [InlineData(-365)]
    public void DiasDelAnio_NoPermitidos_Lanzan(int dias) =>
        Assert.Contains("360, 364 o 365", Mensaje(() => TerminosAhorro.Crear(diasDelAnio: dias)));

    [Fact]
    public void PeriodosYMetodoFueraDeRango_Lanzan()
    {
        Assert.Contains("capitalización", Mensaje(() => TerminosAhorro.Crear(capitalizacion: (PeriodoCapitalizacion)2)));
        Assert.Contains("abono", Mensaje(() => TerminosAhorro.Crear(abono: (PeriodoAbono)2)));
        Assert.Contains("método", Mensaje(() => TerminosAhorro.Crear(metodoSaldo: (MetodoSaldoInteres)0)));
    }

    [Fact]
    public void CualquierCapitalizacionConCualquierAbono_Vale()
    {
        // Fineract: el producto de ahorro no restringe la combinación; la cuenta solo exige un abono reconocido.
        foreach (var capitalizacion in Enum.GetValues<PeriodoCapitalizacion>())
            foreach (var abono in Enum.GetValues<PeriodoAbono>())
            {
                var t = TerminosAhorro.Crear(capitalizacion: capitalizacion, abono: abono);
                Assert.Equal(capitalizacion, t.Capitalizacion);
                Assert.Equal(abono, t.Abono);
            }
    }

    [Theory]
    [InlineData("saldo mínimo de apertura")]
    [InlineData("saldo mínimo requerido")]
    [InlineData("saldo mínimo para generar interés")]
    [InlineData("límite de sobregiro")]
    [InlineData("saldo mínimo de sobregiro para interés")]
    [InlineData("límite de gravamen")]
    public void Importes_NoPuedenSerNegativosNiTenerTresDecimales(string cual)
    {
        TerminosAhorro Con(decimal valor) => cual switch
        {
            "saldo mínimo de apertura" => TerminosAhorro.Crear(saldoMinimoApertura: valor),
            "saldo mínimo requerido" => TerminosAhorro.Crear(saldoMinimoRequerido: valor),
            "saldo mínimo para generar interés" => TerminosAhorro.Crear(saldoMinimoParaInteres: valor),
            "límite de sobregiro" => TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: valor),
            "saldo mínimo de sobregiro para interés" =>
                TerminosAhorro.Crear(permiteSobregiro: true, saldoMinimoInteresSobregiro: valor),
            _ => TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: valor)
        };

        Assert.Contains("no puede ser negativo", Mensaje(() => Con(-0.01m)));
        Assert.Contains("máximo 2 decimales", Mensaje(() => Con(1.005m)));
        Assert.NotNull(Con(0m));
        Assert.NotNull(Con(10.55m));
    }

    [Fact]
    public void ImporteNegativoSeRechazaAunqueElSobregiroEsteApagado()
    {
        // Fineract valida el límite de sobregiro sin mirar si el sobregiro está permitido.
        Assert.Contains("no puede ser negativo",
            Mensaje(() => TerminosAhorro.Crear(permiteSobregiro: false, limiteSobregiro: -1m)));
    }

    [Fact]
    public void Bloqueo_FrecuenciaYUnidadVanJuntas()
    {
        var t = TerminosAhorro.Crear(bloqueoFrecuencia: 6, bloqueoUnidad: UnidadBloqueo.Meses);
        Assert.Equal(6, t.BloqueoFrecuencia);
        Assert.Equal(UnidadBloqueo.Meses, t.BloqueoUnidad);

        Assert.Contains("exige su unidad", Mensaje(() => TerminosAhorro.Crear(bloqueoFrecuencia: 6)));
        Assert.Contains("exige su frecuencia", Mensaje(() => TerminosAhorro.Crear(bloqueoUnidad: UnidadBloqueo.Dias)));
        Assert.Contains("no puede ser negativa", Mensaje(() =>
            TerminosAhorro.Crear(bloqueoFrecuencia: -1, bloqueoUnidad: UnidadBloqueo.Dias)));
        Assert.Contains("unidad del bloqueo", Mensaje(() =>
            TerminosAhorro.Crear(bloqueoFrecuencia: 1, bloqueoUnidad: (UnidadBloqueo)9)));
    }

    [Fact]
    public void Bloqueo_FrecuenciaCero_QuitaElBloqueoComoEnFineract()
    {
        var t = TerminosAhorro.Crear(bloqueoFrecuencia: 0, bloqueoUnidad: UnidadBloqueo.Anios);

        Assert.Null(t.BloqueoFrecuencia);
        Assert.Null(t.BloqueoUnidad);
    }

    [Fact]
    public void Sobregiro_SinPermiso_DejaSusImportesEnCero()
    {
        var t = TerminosAhorro.Crear(permiteSobregiro: false, limiteSobregiro: 500m, tasaSobregiroAnual: 18m,
            saldoMinimoInteresSobregiro: 10m);

        Assert.Equal(0m, t.LimiteSobregiro);
        Assert.Equal(0m, t.TasaSobregiroAnual);
        Assert.Equal(0m, t.SaldoMinimoInteresSobregiro);
    }

    [Fact]
    public void Sobregiro_ConPermiso_ConservaSusImportes()
    {
        var t = TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 500m, tasaSobregiroAnual: 18.5m,
            saldoMinimoInteresSobregiro: 10m);

        Assert.True(t.PermiteSobregiro);
        Assert.Equal(500m, t.LimiteSobregiro);
        Assert.Equal(18.5m, t.TasaSobregiroAnual);
        Assert.Equal(10m, t.SaldoMinimoInteresSobregiro);
    }

    [Theory]
    [InlineData(100.5)]
    [InlineData(-0.5)]
    [InlineData(5.1234)]
    public void TasaDeSobregiro_FueraDeRangoOConMuchosDecimales_Lanza(double tasa) =>
        Assert.Contains("tasa de sobregiro", Mensaje(() =>
            TerminosAhorro.Crear(permiteSobregiro: true, tasaSobregiroAnual: (decimal)tasa)));

    [Fact]
    public void Gravamen_SinPermiso_DejaSuLimiteEnCero()
    {
        var t = TerminosAhorro.Crear(permiteGravamen: false, limiteGravamen: 300m);

        Assert.Equal(0m, t.LimiteGravamen);
    }

    [Theory]
    [InlineData(500, 499.99, false)]
    [InlineData(500, 500, true)]
    [InlineData(500, 800, true)]
    public void SobregiroNoPuedeSuperarElLimiteDeGravamen(double limiteSobregiro, double limiteGravamen, bool valido)
    {
        // Fineract: Overdraft.limit.can.not.be.greater.than.lien.limit
        TerminosAhorro Crear() => TerminosAhorro.Crear(
            permiteSobregiro: true, limiteSobregiro: (decimal)limiteSobregiro,
            permiteGravamen: true, limiteGravamen: (decimal)limiteGravamen);

        if (valido)
            Assert.NotNull(Crear());
        else
            Assert.Contains("límite de sobregiro no puede superar", Mensaje(() => Crear()));
    }

    [Fact]
    public void SobregiroYGravamen_SoloSeComparanSiLosDosEstanPermitidos()
    {
        Assert.NotNull(TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 900m, permiteGravamen: false,
            limiteGravamen: 100m));
        Assert.NotNull(TerminosAhorro.Crear(permiteSobregiro: false, limiteSobregiro: 900m, permiteGravamen: true,
            limiteGravamen: 100m));
    }

    [Fact]
    public void Igualdad_EsPorValor_YLaCopiaEsOtraInstancia()
    {
        var a = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, diasDelAnio: 360, saldoMinimoApertura: 20m);
        var b = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, diasDelAnio: 360, saldoMinimoApertura: 20m);
        var otro = TerminosAhorro.Crear(abono: PeriodoAbono.Anual, diasDelAnio: 365, saldoMinimoApertura: 20m);

        Assert.Equal(a, b);
        Assert.NotEqual(a, otro);
        Assert.Equal(a, a.Copia());
        Assert.NotSame(a, a.Copia());
    }

    // ---- Bloqueo de plazo ---------------------------------------------------------------------

    [Fact]
    public void FinDelBloqueo_SinBloqueo_EsNulo()
    {
        Assert.Null(TerminosAhorro.PorDefecto.FinDelBloqueoDesde(new DateOnly(2026, 3, 12)));
    }

    [Theory]
    [InlineData(1, UnidadBloqueo.Meses, "2026-01-31", "2026-02-28")]
    [InlineData(1, UnidadBloqueo.Meses, "2024-01-31", "2024-02-29")]
    [InlineData(12, UnidadBloqueo.Meses, "2026-05-31", "2027-05-31")]
    [InlineData(1, UnidadBloqueo.Anios, "2024-02-29", "2025-02-28")]
    [InlineData(1, UnidadBloqueo.Semanas, "2026-12-28", "2027-01-04")]
    [InlineData(90, UnidadBloqueo.Dias, "2026-01-01", "2026-04-01")]
    public void FinDelBloqueo_SumaElPlazoYAcortaAlUltimoDiaDelMes(
        int frecuencia, UnidadBloqueo unidad, string activacion, string esperado)
    {
        var terminos = TerminosAhorro.Crear(bloqueoFrecuencia: frecuencia, bloqueoUnidad: unidad);

        var cultura = System.Globalization.CultureInfo.InvariantCulture;

        Assert.Equal(DateOnly.Parse(esperado, cultura),
            terminos.FinDelBloqueoDesde(DateOnly.Parse(activacion, cultura)));
    }

    // ---- Lo que una cuenta puede pactar frente a su producto ---------------------------------

    [Fact]
    public void LaCuentaSinSobregiroNiGravamen_SiempreEstaDentroDelProducto()
    {
        var producto = TerminosAhorro.PorDefecto;

        TerminosAhorro.PorDefecto.ExigirDentroDeLoPermitidoPor(producto);
    }

    [Fact]
    public void ElSobregiroDeLaCuenta_NoPuedeSuperarElDelProducto()
    {
        var producto = TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m);

        TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100m).ExigirDentroDeLoPermitidoPor(producto);
        TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 40m).ExigirDentroDeLoPermitidoPor(producto);

        var ex = Mensaje(() => TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 100.01m)
            .ExigirDentroDeLoPermitidoPor(producto));
        Assert.Contains("límite de sobregiro de la cuenta no puede superar el del producto", ex);
    }

    [Fact]
    public void LaCuenta_NoPuedePactarSobregiroSiElProductoNoLoAdmite()
    {
        var producto = TerminosAhorro.PorDefecto;

        var ex = Mensaje(() => TerminosAhorro.Crear(permiteSobregiro: true, limiteSobregiro: 1m)
            .ExigirDentroDeLoPermitidoPor(producto));

        Assert.Contains("El producto no admite sobregiro", ex);
    }

    [Fact]
    public void ElGravamenDeLaCuenta_NoPuedeSuperarElDelProductoNiExistirSinEl()
    {
        var producto = TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: 500m);

        TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: 500m).ExigirDentroDeLoPermitidoPor(producto);
        Assert.Contains("límite de gravamen de la cuenta", Mensaje(() =>
            TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: 500.01m).ExigirDentroDeLoPermitidoPor(producto)));
        Assert.Contains("El producto no admite gravamen", Mensaje(() =>
            TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: 1m)
                .ExigirDentroDeLoPermitidoPor(TerminosAhorro.PorDefecto)));
    }

    [Fact]
    public void LaCuentaPuedePactarMenosQueElProducto_EnLoQueNoEsUnTecho()
    {
        // El saldo mínimo, la tasa y los períodos no tienen techo: la aprobación es el control.
        var producto = TerminosAhorro.Crear(saldoMinimoApertura: 100m, abono: PeriodoAbono.Mensual);

        TerminosAhorro.Crear(saldoMinimoApertura: 0m, abono: PeriodoAbono.Anual, capitalizacion: PeriodoCapitalizacion.Anual)
            .ExigirDentroDeLoPermitidoPor(producto);
    }

    // ---- Depósito (plazo fijo o programado) -------------------------------------------------

    // FixedDepositProduct.validateInterestPostingAndCompoundingPeriodTypes: para cada abono, las capitalizaciones que
    // admite. El abono diario no figura: un depósito no lo admite.
    private static readonly Dictionary<PeriodoAbono, PeriodoCapitalizacion[]> CombinacionesDeFineract = new()
    {
        [PeriodoAbono.Mensual] = [PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual],
        [PeriodoAbono.Trimestral] =
            [PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual, PeriodoCapitalizacion.Trimestral],
        [PeriodoAbono.Semestral] =
        [
            PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual, PeriodoCapitalizacion.Trimestral,
            PeriodoCapitalizacion.Semestral
        ],
        [PeriodoAbono.Anual] = [.. Enum.GetValues<PeriodoCapitalizacion>()],
        [PeriodoAbono.AniversarioMensual] = [PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual],
        [PeriodoAbono.AniversarioTrimestral] =
            [PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual, PeriodoCapitalizacion.Trimestral],
        [PeriodoAbono.AniversarioSemestral] =
        [
            PeriodoCapitalizacion.Diaria, PeriodoCapitalizacion.Mensual, PeriodoCapitalizacion.Trimestral,
            PeriodoCapitalizacion.Semestral
        ],
        [PeriodoAbono.AniversarioAnual] = [.. Enum.GetValues<PeriodoCapitalizacion>()]
    };

    [Fact]
    public void Deposito_ConLosTerminosPorDefecto_Vale()
    {
        TerminosAhorro.PorDefecto.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo);
        TerminosAhorro.PorDefecto.ExigirAptoParaDeposito(TipoProductoAhorro.Programado);
    }

    [Fact]
    public void Deposito_ConservaElDepositoMinimoDeApertura_ElBloqueoYLosDiasDelAnio()
    {
        // Es el monto mínimo del plazo fijo hasta la fase 7; el bloqueo y los días del año sí son de un depósito.
        var t = TerminosAhorro.Crear(
            saldoMinimoApertura: 100m, bloqueoFrecuencia: 6, bloqueoUnidad: UnidadBloqueo.Meses, diasDelAnio: 360);

        t.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo);
    }

    [Theory]
    [InlineData("sobregiro", "no admite sobregiro")]
    [InlineData("bandera del saldo mínimo", "no admite saldo mínimo requerido")]
    [InlineData("importe del saldo mínimo", "no admite saldo mínimo requerido")]
    [InlineData("gravamen", "no admite gravamen")]
    [InlineData("saldo mínimo para interés", "no admite saldo mínimo para generar interés")]
    [InlineData("comisión en transferencias", "no admite la comisión de retiro en transferencias")]
    public void Deposito_RechazaCadaTerminoPropioDeLaLibreta(string cual, string motivo)
    {
        var t = cual switch
        {
            "sobregiro" => TerminosAhorro.Crear(permiteSobregiro: true),
            "bandera del saldo mínimo" => TerminosAhorro.Crear(exigeSaldoMinimo: true),
            "importe del saldo mínimo" => TerminosAhorro.Crear(saldoMinimoRequerido: 5m),
            "gravamen" => TerminosAhorro.Crear(permiteGravamen: true),
            "saldo mínimo para interés" => TerminosAhorro.Crear(saldoMinimoParaInteres: 5m),
            _ => TerminosAhorro.Crear(comisionRetiroEnTransferencias: true)
        };

        var ex = Assert.Throws<DomainException>(() => t.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo));

        Assert.Equal($"Un producto PlazoFijo {motivo}.", ex.Message);
    }

    [Fact]
    public void Deposito_CombinacionesDeAbonoYCapitalizacion_SonLasDeFixedDepositProduct()
    {
        foreach (var abono in Enum.GetValues<PeriodoAbono>())
            foreach (var capitalizacion in Enum.GetValues<PeriodoCapitalizacion>())
            {
                var t = TerminosAhorro.Crear(capitalizacion: capitalizacion, abono: abono);
                var admitida = CombinacionesDeFineract.TryGetValue(abono, out var validas)
                    && validas.Contains(capitalizacion);

                if (admitida)
                    t.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo);
                else
                    Assert.Throws<DomainException>(() => t.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo));
            }
    }

    [Fact]
    public void Deposito_ElAbonoDiario_YElMasCortoQueLaCapitalizacion_TienenSuPropioMotivo()
    {
        var diario = TerminosAhorro.Crear(capitalizacion: PeriodoCapitalizacion.Diaria, abono: PeriodoAbono.Diario);
        var corto = TerminosAhorro.Crear(capitalizacion: PeriodoCapitalizacion.Anual, abono: PeriodoAbono.Mensual);

        Assert.Contains("a diario",
            Assert.Throws<DomainException>(() => diario.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo)).Message);
        Assert.Contains("más corto",
            Assert.Throws<DomainException>(() => corto.ExigirAptoParaDeposito(TipoProductoAhorro.PlazoFijo)).Message);
    }

    [Fact]
    public void Libreta_ConLosMismosTerminosDeDeposito_SiVale()
    {
        // La restricción es del depósito: una libreta conserva el sobregiro, el gravamen y cualquier combinación.
        var t = TerminosAhorro.Crear(
            capitalizacion: PeriodoCapitalizacion.Anual, abono: PeriodoAbono.Diario, permiteSobregiro: true,
            limiteSobregiro: 100m, permiteGravamen: true, limiteGravamen: 100m, exigeSaldoMinimo: true,
            saldoMinimoRequerido: 10m);

        Assert.True(t.PermiteSobregiro);
    }
}

public sealed class InactividadAhorroTests
{
    private static string Mensaje(Action accion) => Assert.Throws<DomainException>(accion).Message;

    [Fact]
    public void Ninguna_NoTieneSeguimientoNiDias()
    {
        var i = InactividadAhorro.Ninguna;

        Assert.False(i.SeguimientoActivo);
        Assert.Null(i.DiasAInactiva);
        Assert.Null(i.DiasADormida);
        Assert.Null(i.DiasAAbandono);
    }

    [Fact]
    public void ConSeguimiento_ExigeTresPlazosCrecientes()
    {
        var i = InactividadAhorro.Crear(true, 90, 180, 365);

        Assert.True(i.SeguimientoActivo);
        Assert.Equal((90, 180, 365), (i.DiasAInactiva, i.DiasADormida, i.DiasAAbandono));
    }

    [Theory]
    [InlineData(null, 180, 365, "inactiva")]
    [InlineData(90, null, 365, "dormida")]
    [InlineData(90, 180, null, "abandonada")]
    [InlineData(0, 180, 365, "inactiva")]
    [InlineData(90, -1, 365, "dormida")]
    public void ConSeguimiento_ConUnPlazoAusenteOCero_Lanza(int? inactiva, int? dormida, int? abandono, string cual) =>
        Assert.Contains(cual, Mensaje(() => InactividadAhorro.Crear(true, inactiva, dormida, abandono)));

    [Theory]
    [InlineData(90, 90, 365)]
    [InlineData(90, 80, 365)]
    [InlineData(90, 180, 180)]
    [InlineData(90, 180, 100)]
    public void ConSeguimiento_ConPlazosQueNoCrecen_Lanza(int inactiva, int dormida, int abandono) =>
        Assert.Contains("deben superar", Mensaje(() => InactividadAhorro.Crear(true, inactiva, dormida, abandono)));

    [Fact]
    public void SinSeguimiento_DescartaLosPlazos()
    {
        var i = InactividadAhorro.Crear(false, 90, 180, 365);

        Assert.False(i.SeguimientoActivo);
        Assert.Null(i.DiasAInactiva);
        Assert.Null(i.DiasADormida);
        Assert.Null(i.DiasAAbandono);
    }
}
