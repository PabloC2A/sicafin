using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-83")]
public sealed class GeneradorAsientosPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    private static (TipoTransaccionDatos Tipo, Transaccion Transaccion) CrearTransaccion(long centavos)
    {
        var tipo = new TipoTransaccionDatos(
            Guid.CreateVersion7(),
            "DEP_AHO",
            "AHO",
            "I",
            AfectaEfectivo: true,
            PermitidaNorma: true,
            RequiereDobleFirma: false,
            Dinero.Cero);

        var tx = Transaccion.Registrar(
            tipo,
            "CMP-20261126-000001",
            Dinero.DeCentavos(centavos),
            FechaOperativa,
            new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero),
            Guid.CreateVersion7(),
            turnoId: Guid.CreateVersion7()).Valor;

        return (tipo, tx);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public void Contabilizar_SeleccionaReglaMasEspecificaYVigenteYCuadraPartidaDoble()
    {
        var (tipo, tx) = CrearTransaccion(5_000);
        var periodo = new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, EstaAbierto: true);
        var productoId = Guid.CreateVersion7();
        var debeGeneral = Guid.CreateVersion7();
        var haberGeneral = Guid.CreateVersion7();
        var debeEspecifico = Guid.CreateVersion7();
        var haberEspecifico = Guid.CreateVersion7();

        var reglas = new[]
        {
            new MatrizContable(tipo.TipoId, null, null, null, null, debeGeneral, haberGeneral, new(2026, 1, 1)),
            new MatrizContable(tipo.TipoId, "CAPITAL", productoId, null, null, debeEspecifico, haberEspecifico, new(2026, 10, 1)),
        };

        var solicitud = new SolicitudAsientoAutomatico(
            "ASI-202611-000001",
            "Depósito de ahorro",
            periodo,
            [new PartidaAContabilizar(Dinero.DeCentavos(5_000), Componente: "CAPITAL", ProductoId: productoId)],
            reglas);

        var resultado = new GeneradorAsientos().Contabilizar(
            new DatosTransaccionContable(tx.TipoId, tx.FechaContable, tx.Valor),
            solicitud);

        Assert.True(resultado.EsExito);
        var asiento = resultado.Valor;
        Assert.Equal(EstadoAsiento.Borrador, asiento.Estado);
        Assert.Equal(OrigenAsiento.Automatico, asiento.Origen);
        Assert.Equal(AsientoContable.UsuarioSistemaId, asiento.ElaboradoPor);
        Assert.True(asiento.Cuadra);
        Assert.Equal(Dinero.DeCentavos(5_000), asiento.TotalDebe);
        Assert.Contains(asiento.Lineas, l => l.CuentaContableId == debeEspecifico && l.Debe.Centavos == 5_000);
        Assert.Contains(asiento.Lineas, l => l.CuentaContableId == haberEspecifico && l.Haber.Centavos == 5_000);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Contabilizar_PeriodoCerradoOFechaFueraDePeriodo_RechazaSinAsiento()
    {
        var (tipo, tx) = CrearTransaccion(1_000);
        var regla = new MatrizContable(
            tipo.TipoId, null, null, null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), new(2026, 1, 1));

        var datosTx = new DatosTransaccionContable(tx.TipoId, tx.FechaContable, tx.Valor);
        var cerrado = new GeneradorAsientos().Contabilizar(
            datosTx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000002",
                "Periodo cerrado",
                new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, EstaAbierto: false),
                [new PartidaAContabilizar(Dinero.DeCentavos(1_000))],
                [regla]));

        Assert.True(cerrado.EsFallo);
        Assert.Equal(CodigosError.Con008, cerrado.Error.Codigo);

        var otroMes = new GeneradorAsientos().Contabilizar(
            datosTx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000003",
                "Otro mes",
                new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 10, EstaAbierto: true),
                [new PartidaAContabilizar(Dinero.DeCentavos(1_000))],
                [regla]));

        Assert.True(otroMes.EsFallo);
        Assert.Equal(CodigosError.Con017, otroMes.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Contabilizar_SinReglaVigenteOSumaDescuadrada_Rechaza()
    {
        var (tipo, tx) = CrearTransaccion(2_500);
        var periodo = new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, EstaAbierto: true);

        var datosTx = new DatosTransaccionContable(tx.TipoId, tx.FechaContable, tx.Valor);
        var sinRegla = new GeneradorAsientos().Contabilizar(
            datosTx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000004",
                "Sin matriz",
                periodo,
                [new PartidaAContabilizar(Dinero.DeCentavos(2_500))],
                []));

        Assert.True(sinRegla.EsFallo);
        Assert.Equal(CodigosError.Con021, sinRegla.Error.Codigo);

        var regla = new MatrizContable(
            tipo.TipoId, null, null, null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), new(2026, 1, 1));
        var descuadre = new GeneradorAsientos().Contabilizar(
            datosTx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000005",
                "Partidas incompletas",
                periodo,
                [new PartidaAContabilizar(Dinero.DeCentavos(2_000))],
                [regla]));

        Assert.True(descuadre.EsFallo);
        Assert.Equal(CodigosError.Con005, descuadre.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-55")]
    [Trait("Criterio", "SCRUM-55/CA-2")]
    public void VerificarIntegridad_ConTransaccionesSinAsiento_MarcaNoIntegraYDetieneCuadre()
    {
        var generador = new GeneradorAsientos();
        var txB = new TransaccionSinAsiento(
            Guid.CreateVersion7(),
            "CMP-002",
            FechaOperativa,
            Dinero.DeCentavos(2_500),
            Guid.CreateVersion7(),
            "BORRADOR",
            Dinero.DeCentavos(2_500));
        var txA = new TransaccionSinAsiento(
            Guid.CreateVersion7(),
            "CMP-001",
            FechaOperativa.AddDays(-1),
            Dinero.DeCentavos(1_000),
            null,
            null,
            null);

        var integridad = generador.VerificarIntegridad([txB, txA]);

        Assert.False(integridad.Integra);
        Assert.Equal(2, integridad.TransaccionesSinAsiento.Count);
        Assert.Equal("CMP-001", integridad.TransaccionesSinAsiento[0].Comprobante);
        Assert.Equal("CMP-002", integridad.TransaccionesSinAsiento[1].Comprobante);

        var cuadre = EvaluadorCuadreAuxiliares.Evaluar(
            FechaOperativa,
            Guid.CreateVersion7(),
            integridad,
            [],
            [new PartidaAuxiliarContable("CAJA", "1101", "Caja", Dinero.DeCentavos(100), Dinero.DeCentavos(100), "v_con_saldo_cuenta_corte")]);

        Assert.False(cuadre.IntegridadAprobada);
        Assert.False(cuadre.AuxiliaresCuadrados);
        Assert.Equal(2, cuadre.TransaccionesSinAsiento.Count);
        Assert.Empty(cuadre.Partidas);
        Assert.Empty(cuadre.Diferencias);
    }

    [Fact]
    [Trait("Historia", "SCRUM-55")]
    [Trait("Criterio", "SCRUM-55/CA-1")]
    public void EvaluadorCuadreAuxiliares_DetectaCuadreExactoYDescuadreEnCentavos()
    {
        var integridad = new GeneradorAsientos().VerificarIntegridad([]);
        Assert.True(integridad.Integra);

        var periodoId = Guid.CreateVersion7();
        var cuadrado = EvaluadorCuadreAuxiliares.Evaluar(
            FechaOperativa,
            periodoId,
            integridad,
            [],
            [
                new PartidaAuxiliarContable("AHORROS", "2101", "Ahorros", Dinero.DeCentavos(50_000), Dinero.DeCentavos(50_000), "con_saldo_contable"),
                new PartidaAuxiliarContable("CARTERA", "14", "Cartera", Dinero.DeCentavos(30_000), Dinero.DeCentavos(30_000), "con_saldo_contable"),
            ]);

        Assert.True(cuadrado.IntegridadAprobada);
        Assert.True(cuadrado.AuxiliaresCuadrados);
        Assert.Empty(cuadrado.Diferencias);
        Assert.All(cuadrado.Partidas, static p => Assert.True(p.Cuadra));

        var descuadrado = EvaluadorCuadreAuxiliares.Evaluar(
            FechaOperativa,
            periodoId,
            integridad,
            [],
            [
                new PartidaAuxiliarContable("AHORROS", "2101", "Ahorros", Dinero.DeCentavos(50_000), Dinero.DeCentavos(49_500), "v_con_saldo_cuenta_corte"),
                new PartidaAuxiliarContable("CAJA", "1101", "Caja", Dinero.DeCentavos(10_000), Dinero.DeCentavos(10_000), "v_con_saldo_cuenta_corte"),
            ]);

        Assert.True(descuadrado.IntegridadAprobada);
        Assert.False(descuadrado.AuxiliaresCuadrados);
        var dif = Assert.Single(descuadrado.Diferencias);
        Assert.Equal("AHORROS", dif.Auxiliar);
        Assert.Equal(500L, dif.Diferencia.Centavos);
        Assert.False(dif.Cuadra);
    }
}
