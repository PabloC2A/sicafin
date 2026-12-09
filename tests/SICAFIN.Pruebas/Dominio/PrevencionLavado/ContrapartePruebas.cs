using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-44")]
public sealed class ContrapartePruebas
{
    [Theory]
    [InlineData(0, "BAJO")]
    [InlineData(333_333, "BAJO")]
    [InlineData(333_334, "MEDIO")]
    [InlineData(666_666, "MEDIO")]
    [InlineData(666_667, "ALTO")]
    [InlineData(1_000_000, "ALTO")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_ClasificaYActualizaNivel(long valor, string nivel)
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var fecha = new DateOnly(2026, 12, 1);
        var factor = Guid.CreateVersion7();
        var resultado = contraparte.Perfilar(fecha, 1, [(factor, valor, 1_000_000L, 1_000_000L)]);
        Assert.True(resultado.EsExito);
        Assert.Equal(valor, resultado.Valor.PuntajeTotal);
        Assert.Equal(nivel, resultado.Valor.Nivel);
        Assert.Equal(nivel, contraparte.NivelRiesgoActual);
        Assert.Equal(fecha, resultado.Valor.Fecha);
        Assert.Equal(1, resultado.Valor.MetodologiaVersion);
        Assert.Equal(factor, Assert.Single(resultado.Valor.Detalles).FactorId);
        Assert.Equal(valor, resultado.Valor.Detalles[0].ValorPonderado);
        Assert.NotEqual(Guid.Empty, resultado.Valor.PerfilRiesgoId);
        Assert.Equal(contraparte.ContraparteId, resultado.Valor.ContraparteId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RedondeaCadaDetalleAritmeticaEntera()
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), 1L, 500_000L, 1_000_000L)]);
        Assert.True(resultado.EsExito);
        Assert.Equal(1, resultado.Valor.PuntajeTotal);
    }

    [Theory]
    [InlineData(-1, 1, 1_000_000)]
    [InlineData(1_000_001, 1, 1_000_000)]
    [InlineData(1, -1, 1_000_000)]
    [InlineData(1, 1_000_001, 1_000_000)]
    [InlineData(1, 1, 1_000_001)]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RechazaValoresInvalidosSinCambiarNivel(long probabilidad, long impacto, long peso)
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        Assert.True(contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), 1_000_000L, 1_000_000L, 1_000_000L)]).EsExito);
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(Guid.CreateVersion7(), probabilidad, impacto, peso)]);
        Assert.True(resultado.EsFallo);
        Assert.Equal("ALTO", contraparte.NivelRiesgoActual);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void Perfilar_RechazaFactoresRepetidosSinCambiarNivel()
    {
        var contraparte = new Contraparte(Guid.CreateVersion7());
        var factor = Guid.CreateVersion7();
        var resultado = contraparte.Perfilar(new DateOnly(2026, 12, 1), 1, [(factor, 0L, 0L, 500_000L), (factor, 0L, 0L, 500_000L)]);
        Assert.True(resultado.EsFallo);
        Assert.Null(contraparte.NivelRiesgoActual);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    public void ContraparteCrear_ValidaRolYFrecuenciaDentroDeLimiteNormativo()
    {
        var fecha = new DateOnly(2026, 11, 26);
        var personaId = Guid.CreateVersion7();

        var valida = Contraparte.Crear(Guid.CreateVersion7(), personaId, "socio", 12, 12, fecha);
        Assert.True(valida.EsExito);
        Assert.Equal("SOCIO", valida.Valor.TipoRol);
        Assert.Equal(12, valida.Valor.FrecuenciaActualizacionMeses);

        Assert.Equal("E-PLA-CONTRAPARTE-ROL", Contraparte.Crear(Guid.CreateVersion7(), personaId, "CLIENTE", 12, 12, fecha).Error.Codigo);
        Assert.Equal("E-PLA-CONTRAPARTE-FRECUENCIA", Contraparte.Crear(Guid.CreateVersion7(), personaId, "SOCIO", 0, 12, fecha).Error.Codigo);
        Assert.Equal("E-PLA-CONTRAPARTE-FRECUENCIA", Contraparte.Crear(Guid.CreateVersion7(), personaId, "SOCIO", 13, 12, fecha).Error.Codigo);
        Assert.Equal("E-PLA-CONTRAPARTE-FRECUENCIA", Contraparte.Crear(Guid.CreateVersion7(), personaId, "SOCIO", 7, 6, fecha).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    public void DebidaDiligencia_CalcularFechaLimite_DescuentaFinesDeSemanaYFeriadosYPermiteProrrogaUafe()
    {
        var inicio = new DateOnly(2026, 11, 26); // Jueves
        var feriado = new DateOnly(2026, 11, 30); // Lunes feriado

        // 5 días término desde 2026-11-26 saltando 28/29 (fin de semana) y 30 (feriado):
        // 27 (1), 1 (2), 2 (3), 3 (4), 4 (5) -> 2026-12-04.
        var sinProrroga = DebidaDiligencia.CalcularFechaLimiteVerificacion(inicio, 0, [feriado]);
        Assert.True(sinProrroga.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 4), sinProrroga.Valor);

        // Con +3 días de prórroga UAFE (8 días término total):
        // 5/6 fin de semana; 7 (6), 8 (7), 9 (8) -> 2026-12-09.
        var conProrroga = DebidaDiligencia.CalcularFechaLimiteVerificacion(inicio, 3, [feriado]);
        Assert.True(conProrroga.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 9), conProrroga.Valor);

        Assert.Equal("E-PLA-PRORROGA-UAFE", DebidaDiligencia.CalcularFechaLimiteVerificacion(inicio, -1).Error.Codigo);
        Assert.Equal("E-PLA-PRORROGA-UAFE", DebidaDiligencia.CalcularFechaLimiteVerificacion(inicio, 4).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    [Trait("Criterio", "SCRUM-44/CA-2")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void IniciarDiligencia_AplicaReglasSimplificadaVsReforzadaYSuspensionPorListas()
    {
        var fecha = new DateOnly(2026, 11, 26);
        var analista = Guid.CreateVersion7();
        var contraparte = Contraparte.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), "SOCIO", 12, 12, fecha).Valor;

        Assert.Equal(
            "E-PLA-DILIGENCIA-TIPO",
            contraparte.IniciarDiligencia(Guid.CreateVersion7(), "ESTANDAR", "VINCULACION", "Medidas", fecha, 0, false, false, false, analista).Error.Codigo);

        Assert.Equal(
            "E-PLA-DILIGENCIA-REFORZADA-REQUERIDA",
            contraparte.IniciarDiligencia(Guid.CreateVersion7(), "SIMPLIFICADA", "VINCULACION", "Medidas", fecha, 0, false, esPep: true, false, analista).Error.Codigo);

        Assert.Equal(
            "E-PLA-DILIGENCIA-REFORZADA-REQUERIDA",
            contraparte.IniciarDiligencia(Guid.CreateVersion7(), "SIMPLIFICADA", "VINCULACION", "Medidas", fecha, 0, false, false, existeSospecha: true, analista).Error.Codigo);

        var suspendida = contraparte.IniciarDiligencia(Guid.CreateVersion7(), "SIMPLIFICADA", "VINCULACION", "Bloqueo", fecha, 0, coincidenciaEnListas: true, false, false, analista);
        Assert.True(suspendida.EsExito);
        Assert.True(suspendida.Valor.BloqueaOperaciones);
        Assert.Equal("NO_CONFORME", suspendida.Valor.Resultado);
        Assert.Equal("E-PLA-DILIGENCIA-BLOQUEADA", suspendida.Valor.Concluir(false).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void DeclaracionPepCrear_ValidaCategoriaVigenciaYCamposObligatorios()
    {
        var desde = new DateOnly(2026, 1, 1);
        var valida = DeclaracionPep.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "pep_nacional",
            "Asambleísta",
            "Asamblea Nacional",
            Guid.CreateVersion7(),
            "Remuneración pública documentada",
            desde,
            null,
            "Cónyuge");
        Assert.True(valida.EsExito);
        Assert.Equal("PEP_NACIONAL", valida.Valor.Categoria);

        Assert.Equal(
            "E-PLA-PEP-CATEGORIA",
            DeclaracionPep.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), "OTRA", "Cargo", "Inst", null, "Origen", desde, null, "Ninguno").Error.Codigo);

        Assert.Equal(
            "E-PLA-PEP-VIGENCIA",
            DeclaracionPep.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), "PEP_NACIONAL", "Cargo", "Inst", null, "Origen", desde, desde.AddDays(-1), "Ninguno").Error.Codigo);
    }
}
