using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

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

        var resultado = new GeneradorAsientos().Contabilizar(tx, solicitud);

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

        var cerrado = new GeneradorAsientos().Contabilizar(
            tx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000002",
                "Periodo cerrado",
                new PeriodoContableContexto(Guid.CreateVersion7(), 2026, 11, EstaAbierto: false),
                [new PartidaAContabilizar(Dinero.DeCentavos(1_000))],
                [regla]));

        Assert.True(cerrado.EsFallo);
        Assert.Equal(CodigosError.Con008, cerrado.Error.Codigo);

        var otroMes = new GeneradorAsientos().Contabilizar(
            tx,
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

        var sinRegla = new GeneradorAsientos().Contabilizar(
            tx,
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
            tx,
            new SolicitudAsientoAutomatico(
                "ASI-202611-000005",
                "Partidas incompletas",
                periodo,
                [new PartidaAContabilizar(Dinero.DeCentavos(2_000))],
                [regla]));

        Assert.True(descuadre.EsFallo);
        Assert.Equal(CodigosError.Con005, descuadre.Error.Codigo);
    }
}
