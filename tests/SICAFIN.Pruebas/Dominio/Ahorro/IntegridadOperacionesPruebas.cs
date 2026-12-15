using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Inversiones;
using SICAFIN.Dominio.Nomina;
using SICAFIN.Dominio.Tesoreria;
using Xunit;

namespace SICAFIN.Pruebas.Dominio.Ahorro;

public sealed class IntegridadOperacionesPruebas
{
    private static readonly DateOnly Fecha = new(2026, 11, 16);
    private static readonly Dinero Cien = Dinero.DeCentavos(100);

    private static CuentaAhorro Cuenta(int secuencia = 0)
    {
        var id = Guid.CreateVersion7();
        return CuentaAhorro.Reconstruir(id, Guid.CreateVersion7(), "AHO-01", "V", "DA", Fecha, Cien,
            Dinero.DeCentavos(40), default, default, null, EstadoCuentaAhorro.Activa, null, null,
            productoId: Guid.CreateVersion7(), versionProductoId: Guid.CreateVersion7(), ultimaSecuenciaMovimiento: secuencia);
    }

    [Fact]
    public void BloqueosNoExcedenElSaldoNiSeTruncan()
    {
        var cuenta = Cuenta();
        Assert.Equal("E-AHO-SALDO-BLOQUEADO", cuenta.Liberar(Cien).Error.Codigo);
        Assert.Equal("E-AHO-SALDO-BLOQUEADO", cuenta.AjustarSaldoBloqueado(default, Cien).Error.Codigo);
        Assert.Equal(40, cuenta.SaldoBloqueado.Centavos);
        var bloqueo = cuenta.Bloquear(Cien, Cien).Valor;
        Assert.True(bloqueo.LimitadoAlDisponible);
        Assert.Equal(60, bloqueo.MontoRetenido.Centavos);
        Assert.Equal(Dinero.Cero, cuenta.SaldoDisponible);
    }

    [Fact]
    public void RetiroYTrasladoNoConsumenOtrasRetenciones()
    {
        var cuenta = Cuenta();
        var comp = cuenta.Contrato!.VersionProductoId;
        Assert.True(cuenta.Retirar(Guid.CreateVersion7(), Guid.CreateVersion7(), comp, Cien, Fecha, Cien, default).EsFallo);
        Assert.True(cuenta.DebitarPorTrasladoJudicial(Guid.CreateVersion7(), Guid.CreateVersion7(), comp, Cien, Fecha).EsFallo);
        Assert.Empty(cuenta.Movimientos);
        Assert.Equal(Cien, cuenta.SaldoContable);
        Assert.Equal(comp, cuenta.Contrato!.VersionProductoId);
    }

    [Fact]
    public void SecuenciaAgotadaNoMutaSaldos()
    {
        var cuenta = Cuenta(int.MaxValue);
        var comp = cuenta.Contrato!.VersionProductoId;
        var resultado = cuenta.Depositar(Guid.CreateVersion7(), Guid.CreateVersion7(), comp, Cien, Fecha);
        Assert.Equal("E-AHO-SECUENCIA-LIMITE", resultado.Error.Codigo);
        Assert.Equal(comp, cuenta.Contrato!.VersionProductoId);
        Assert.Equal(Cien, cuenta.SaldoContable);
        Assert.Empty(cuenta.Movimientos);
    }

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1)]
    public void CorteRechazaTasaNegativa(long tasa)
    {
        var corte = CorteCuentaAhorro.Crear(Guid.CreateVersion7(), Fecha, Guid.CreateVersion7(), Cien,
            default, default, 0, 0, default, tasa, Fecha, "VG", "ACTIVA");
        Assert.Equal(CodigosError.PersistenciaValidacion, corte.Error.Codigo);
    }

    [Fact]
    public void TurnoRequiereCajeroYFecha()
    {
        var caja = Caja.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), TipoCaja.Ventanilla, Cien).Valor;
        Assert.Equal(CodigosError.Seg001, caja.AbrirTurno(null!, default, Fecha).Error.Codigo);
        var turno = TurnoCaja.Reconstruir(Guid.CreateVersion7(), caja.CajaId, Guid.CreateVersion7(),
            Fecha, default, default, EstadoTurno.Abierto);
        Assert.True(ArqueoCaja.Crear(TipoArqueo.CierreDiario, turno, default, turno.CajeroId).EsFallo);
    }

    [Fact]
    public void ArqueoReconstruidoConservaExcepcionYActaOriginal()
    {
        var id = Guid.CreateVersion7();
        var arqueo = ArqueoCaja.Reconstruir(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            TipoArqueo.CierreDiario, DateTimeOffset.UtcNow, default, default, default, ResultadoArqueo.Cuadra,
            EstadoArqueo.Cerrado, Guid.CreateVersion7(), null, id, null, "Justificado", []);
        var acta = ArchivoDigital.Reconstruir(Guid.CreateVersion7(), "acta.pdf", TipoDocumental.Acta,
            ClasificacionArchivo.Interna, new string('a', 64), 32, DateTimeOffset.UtcNow, Guid.CreateVersion7(),
            Guid.CreateVersion7(), null);
        Assert.True(arqueo.AdjuntarActa(acta).EsFallo);
        Assert.Equal(id, arqueo.ArchivoId);
        Assert.True(arqueo.ExcepcionSinTestigo);
        Assert.Equal("Justificado", arqueo.JustificacionExcepcionSinTestigo);
    }

    [Fact]
    public void TransaccionRevertidaNoAdmiteAsiento()
    {
        var tipo = new TipoTransaccionDatos(Guid.CreateVersion7(), "TRANSF_AHO", "AHO", "E", false, true, false, default);
        var tx = Transaccion.Registrar(tipo, "001", Cien, Fecha, DateTimeOffset.UtcNow, Guid.CreateVersion7()).Valor;
        var huella = tx.HashRegistro;
        Assert.True(tx.Revertir(Guid.CreateVersion7(), Guid.CreateVersion7()).EsExito);
        var asiento = AsientoContable.CrearBorrador("001", Guid.CreateVersion7(), Fecha, TipoAsiento.Diario,
            OrigenAsiento.Manual, "Prueba", Guid.CreateVersion7()).Valor;
        Assert.True(asiento.Debitar(Guid.CreateVersion7(), Cien).EsExito);
        Assert.True(asiento.Acreditar(Guid.CreateVersion7(), Cien).EsExito);
        Assert.True(asiento.Aprobar(Guid.CreateVersion7()).EsExito);
        Assert.True(tx.Contabilizar(asiento).EsFallo);
        Assert.Null(tx.AsientoId);
        Assert.Equal(huella, tx.HashRegistro);
    }

    [Fact]
    public void HuellaDelAsientoDistingueCuentasConMismosTotales()
    {
        var periodo = Guid.CreateVersion7();
        var autor = Guid.CreateVersion7();
        var id = Guid.CreateVersion7();
        var original = AsientoContable.CrearBorrador("001", periodo, Fecha, TipoAsiento.Diario,
            OrigenAsiento.Manual, "Prueba", autor, id).Valor;
        Assert.True(original.Debitar(Guid.CreateVersion7(), Cien).EsExito);
        Assert.True(original.Acreditar(Guid.CreateVersion7(), Cien).EsExito);
        var huella = original.HashRegistro;
        var debe = original.Lineas[0];
        var haber = original.Lineas[1];

        AsientoContable Leer(LineaAsiento debito) => AsientoContable.Reconstruir(
            id, original.Numero, periodo, Fecha, original.Tipo, original.Origen, original.Glosa,
            original.Estado, autor, null, null, null, Cien, Cien, huella, [haber, debito]);

        Assert.Equal(huella, Leer(debe).CalcularHuellaV2());
        var alterado = Leer(debe with { CuentaContableId = Guid.CreateVersion7() });
        Assert.Equal(huella, alterado.HashRegistro);
        Assert.NotEqual(huella, alterado.CalcularHuellaV2());
    }

    [Fact]
    public void AnioInvalidoNoSeRehidrata()
    {
        Assert.True(Ejercicio.Rehidratar(Guid.CreateVersion7(), 0, "ABIERTO").EsFallo);
        Assert.True(PeriodoContable.Rehidratar(Guid.CreateVersion7(), Guid.CreateVersion7(), 0, 1,
            "ABIERTO", null, null, null).EsFallo);
    }

    [Fact]
    public void InversionConservaAsientoYLimitaFechas()
    {
        var tasa = Tasa.DePorcentaje(5);
        var asiento = Guid.CreateVersion7();
        var inversion = Inversion.Constituir(Guid.CreateVersion7(), Inversion.TipoPlazoFijo, Cien, tasa,
            Fecha, Fecha.AddDays(1), 360, asientoId: asiento).Valor;
        Assert.Equal(Inversion.CodigoErrorEstado, inversion.VincularAsiento(Guid.CreateVersion7()).Error.Codigo);
        Assert.Equal(asiento, inversion.AsientoId);
        Assert.True(Inversion.ConstituirConPlazo(Guid.CreateVersion7(), Inversion.TipoPlazoFijo, Cien,
            tasa, Fecha, int.MaxValue, 360).EsFallo);
    }

    [Fact]
    public void NominaParcialExigeImporteExplicitoYConservaAsiento()
    {
        var persona = Persona.Reconstruir(Guid.CreateVersion7(), "N", "C", "1710034065", "Ana", "Perez", null);
        var empleado = Empleado.Registrar(Guid.CreateVersion7(), persona, "Contadora", Cien, true, Fecha).Valor;
        var sueldo = new ConceptoNominaVigente(Guid.CreateVersion7(), "SUELDO", "Sueldo", "INGRESO", "FIJO", null);
        Resultado<RolPagos> Liquidar(params AjusteManualConcepto[] ajustes) => RolPagos.Liquidar(
            Guid.CreateVersion7(), new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, true),
            Guid.CreateVersion7(), [empleado], [sueldo], new(default, default, Cien, default, default, 12, default, default), ajustes);
        Assert.Equal("E-CON-ROL-MES-PARCIAL", Liquidar().Error.Codigo);
        var rol = Liquidar(new AjusteManualConcepto(empleado.EmpleadoId, sueldo.ConceptoNominaId, Dinero.DeCentavos(50))).Valor;
        Assert.Equal(50, rol.NetoAPagar().Centavos);
        Assert.True(rol.Aprobar(Guid.CreateVersion7()).EsExito);
        var asiento = Guid.CreateVersion7();
        Assert.True(rol.Contabilizar(asiento).EsExito);
        Assert.True(rol.Contabilizar(Guid.CreateVersion7()).EsFallo);
        Assert.Equal(asiento, rol.AsientoId);
    }

    [Fact]
    public void ConceptoNoPermitePorcentajeNegativo()
    {
        var concepto = new ConceptoNomina("DESCUENTO", "Cuota", "DESCUENTO", "PORCENTAJE", -1,
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, Fecha);
        Assert.Equal("E-CON-NOMINA", concepto.Validar().Error.Codigo);
    }

    [Fact]
    public void ConciliacionCruzaUnaVezElTotalDeLaTransaccion()
    {
        var cuenta = CuentaInstitucional.Crear(Guid.CreateVersion7(), "001", "AHORROS", "A", Guid.CreateVersion7()).Valor;
        var tx = Guid.CreateVersion7();
        var uno = cuenta.RegistrarMovimiento("DEPOSITO", Fecha, Dinero.DeCentavos(40), transaccionId: tx).Valor;
        var dos = cuenta.RegistrarMovimiento("DEPOSITO", Fecha, Dinero.DeCentavos(60), transaccionId: tx).Valor;
        var linea = new MovimientoContableCuenta(Guid.CreateVersion7(), tx, Fecha, Cien, default, null, "D");
        var usuario = Guid.CreateVersion7();
        var conciliacion = cuenta.Conciliar("2026-11", Cien, Cien, usuario, [uno, dos], [linea]).Valor;
        Assert.Empty(conciliacion.Partidas);
        Assert.True(cuenta.Conciliar("2026-10", Cien, Cien, usuario, [uno], []).EsFallo);
        Assert.True(cuenta.Conciliar("2026-11", Cien, Cien, usuario, [], [linea with { NaturalezaCuenta = "X" }]).EsFallo);
        var ajeno = MovimientoBancario.Crear(Guid.CreateVersion7(), "DEPOSITO", Fecha, Cien).Valor;
        Assert.True(cuenta.Conciliar("2026-11", Cien, Cien, usuario, [ajeno], []).EsFallo);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10_000)]
    public void ConciliacionRechazaDiferenciaAgrupadaFueraDeRangoSinDesbordar(int cantidad)
    {
        var cuenta = CuentaInstitucional.Crear(Guid.CreateVersion7(), "001", "AHORROS", "A", Guid.CreateVersion7()).Valor;
        var tx = Guid.CreateVersion7();
        var maximo = Dinero.DeCentavos(Dinero.MaximoCentavos);
        var deposito = cuenta.RegistrarMovimiento("DEPOSITO", Fecha, maximo, transaccionId: tx).Valor;
        var libros = Enumerable.Range(0, cantidad)
            .Select(_ => new MovimientoContableCuenta(Guid.CreateVersion7(), tx, Fecha, default, maximo, null, "D"))
            .ToArray();
        var resultado = cuenta.Conciliar("2026-11", maximo, default, Guid.CreateVersion7(), [deposito], libros);
        Assert.True(resultado.EsFallo);
        Assert.Equal(ConciliacionBancaria.CodigoErrorDatos, resultado.Error.Codigo);
    }

    [Fact]
    public void SaldoContable_ConLongMinValueODesborde_RetornaErrorFuncionalSinExcepcion()
    {
        var cuentaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();

        var conMinValue = SaldoContable.Crear(
            cuentaId, periodoId, Dinero.DeCentavos(long.MinValue), Dinero.Cero, Dinero.Cero, "D");
        Assert.True(conMinValue.EsFallo);
        Assert.Equal(CodigosError.PersistenciaValidacion, conMinValue.Error.Codigo);

        var conDesbordeFinal = SaldoContable.Crear(
            cuentaId, periodoId, Dinero.DeCentavos(Dinero.MaximoCentavos), Dinero.DeCentavos(1), Dinero.Cero, "D");
        Assert.True(conDesbordeFinal.EsFallo);
        Assert.Equal(CodigosError.PersistenciaValidacion, conDesbordeFinal.Error.Codigo);

        var rehidratarNegativo = SaldoContable.Rehidratar(
            cuentaId, periodoId, Dinero.Cero, Dinero.DeCentavos(-1), Dinero.Cero, Dinero.Cero);
        Assert.True(rehidratarNegativo.EsFallo);
    }

    [Fact]
    public void CorteCuentaAhorro_RechazaFechaFuturaYMontosSinConteoDeMovimientos()
    {
        var cuentaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();

        var fechaFutura = CorteCuentaAhorro.Crear(
            cuentaId, new DateOnly(2026, 11, 30), periodoId,
            Dinero.DeCentavos(10_000), Dinero.Cero, Dinero.Cero, 0, 0,
            Dinero.Cero, 45_000, new DateOnly(2026, 12, 1), "VG", "ACTIVA");
        Assert.True(fechaFutura.EsFallo);

        var ingresosSinConteo = CorteCuentaAhorro.Crear(
            cuentaId, new DateOnly(2026, 11, 30), periodoId,
            Dinero.DeCentavos(10_000), Dinero.DeCentavos(500), Dinero.Cero, 0, 0,
            Dinero.Cero, 45_000, new DateOnly(2026, 11, 20), "VG", "ACTIVA");
        Assert.True(ingresosSinConteo.EsFallo);

        var egresosSinConteo = CorteCuentaAhorro.Crear(
            cuentaId, new DateOnly(2026, 11, 30), periodoId,
            Dinero.DeCentavos(10_000), Dinero.Cero, Dinero.DeCentavos(500), 0, 0,
            Dinero.Cero, 45_000, new DateOnly(2026, 11, 20), "VG", "ACTIVA");
        Assert.True(egresosSinConteo.EsFallo);
    }

    [Fact]
    public void BloqueoAhorro_ValidaCreditoNoVacioYMontoPositivo_YPlazoUafeFallaRapido()
    {
        var creditoVacio = BloqueoAhorro.CrearBloqueoCredito(
            Guid.CreateVersion7(), Guid.CreateVersion7(), TipoBloqueoAhorro.EncajeCredito,
            Guid.Empty, Dinero.DeCentavos(500), new DateOnly(2026, 11, 26));
        Assert.True(creditoVacio.EsFallo);
        Assert.Equal("E-AHO-BLOQUEO-CREDITO", creditoVacio.Error.Codigo);

        var montoCero = BloqueoAhorro.CrearBloqueoCredito(
            Guid.CreateVersion7(), Guid.CreateVersion7(), TipoBloqueoAhorro.Garante,
            Guid.CreateVersion7(), Dinero.Cero, new DateOnly(2026, 11, 26));
        Assert.True(montoCero.EsFallo);
        Assert.Equal("E-AHO-MONTO-INVALIDO", montoCero.Error.Codigo);

        var uafe = BloqueoAhorro.CrearRetencionUafe(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Dinero.DeCentavos(1_000),
            new DateOnly(2026, 11, 26), "UAFE-2026-001", "UAFE",
            new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero)).Valor;
        Assert.Throws<ArgumentOutOfRangeException>(() => uafe.CalcularVencimientoEjecucionUafe(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => uafe.CalcularVencimientoVigenciaUafe(-1));
    }
}
