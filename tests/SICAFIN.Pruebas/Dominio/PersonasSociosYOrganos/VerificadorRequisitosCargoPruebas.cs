using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-107")]
public sealed class VerificadorRequisitosCargoPruebas
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public void NoCumpleSinObservacionEsRechazado(string? observacion)
    {
        var resultado = VerificadorRequisitosCargo.ValidarObservacion(false, observacion);
        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-GOB-OBSERVACION", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public void NoCumpleConObservacionEsAceptado()
    {
        var resultado = VerificadorRequisitosCargo.ValidarObservacion(false, "Falta respaldo");
        Assert.True(resultado.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public void Pendientes_EvaluaUltimaVerificacionPorRequisito()
    {
        var grupoId = Guid.CreateVersion7();
        var fecha = new DateOnly(2026, 11, 26);
        var req1 = new RequisitoCargo(Guid.CreateVersion7(), grupoId, "VOCAL", "SER_SOCIO", new DateOnly(2025, 11, 20), null);
        var req2 = new RequisitoCargo(Guid.CreateVersion7(), grupoId, "VOCAL", "AL_DIA", new DateOnly(2025, 11, 20), null);
        var grupo = GrupoCaja.Crear(grupoId, "G1", Dinero.Cero, new Dinero(10_000_000), 1, 1, Guid.CreateVersion7(), [req1, req2]).Valor;
        var organo = Organo.Crear(Guid.CreateVersion7(), TipoOrgano.Directivo, false, ModalidadAsamblea.Socios).Valor;
        var dignatario = Dignatario.Crear(Guid.CreateVersion7(), "PRESIDENTE", organo).Valor;
        var archivoId = Guid.CreateVersion7();
        var responsableId = Guid.CreateVersion7();

        var historial = new[]
        {
            new VerificacionRequisito(dignatario.DignatarioId, req1.RequisitoId, fecha.AddDays(-1), false, archivoId, responsableId, "Faltaba certificado"),
            new VerificacionRequisito(dignatario.DignatarioId, req1.RequisitoId, fecha, true, archivoId, responsableId, null),
            new VerificacionRequisito(dignatario.DignatarioId, req2.RequisitoId, fecha.AddDays(-1), true, archivoId, responsableId, null),
            new VerificacionRequisito(dignatario.DignatarioId, req2.RequisitoId, fecha, false, archivoId, responsableId, "Cuota pendiente"),
        };

        var pendientes = VerificadorRequisitosCargo.Pendientes(dignatario, grupo, fecha, historial);
        Assert.Equal([req2], pendientes);
    }

    [Theory]
    [InlineData(TipoOrgano.Directivo, "G1", 1, 1, 1, 1, true)]
    [InlineData(TipoOrgano.Directivo, "G1", 1, 1, 1, 0, false)]
    [InlineData(TipoOrgano.Control, "G2", 3, 3, 3, 3, true)]
    [InlineData(TipoOrgano.Control, "G2", 3, 3, 1, 1, false)]
    [InlineData(TipoOrgano.Gobierno, "G2", 3, 3, 0, 0, true)]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public void ComposicionCumple_ValidaVocalesSegunGrupo(
        TipoOrgano tipoOrgano,
        string codigoGrupo,
        int vocalesDirectivo,
        int vocalesControl,
        int principales,
        int suplentes,
        bool esperado)
    {
        var grupo = GrupoCaja.Crear(
            Guid.CreateVersion7(),
            codigoGrupo,
            Dinero.Cero,
            null,
            vocalesDirectivo,
            vocalesControl,
            Guid.CreateVersion7(),
            []).Valor;
        var organo = Organo.Crear(Guid.CreateVersion7(), tipoOrgano, false, ModalidadAsamblea.Socios).Valor;

        Assert.Equal(esperado, VerificadorRequisitosCargo.ComposicionCumple(organo, grupo, principales, suplentes));
    }

    [Fact]
    [Trait("Historia", "SCRUM-106")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public void CalcularFechaLimiteDiasTermino_DescuentaFinesDeSemanaYFeriados()
    {
        // Jueves 2026-11-26 + 5 días término, con viernes 2026-11-27 feriado:
        // Vie 27 (feriado), Sáb 28, Dom 29 -> Lun 30 (1), Mar 1 (2), Mié 2 (3), Jue 3 (4), Vie 4 (5).
        var inicio = new DateOnly(2026, 11, 26);
        var feriados = new[] { new DateOnly(2026, 11, 27) };
        var limite = VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(inicio, 5, feriados);

        Assert.True(limite.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 4), limite.Valor);
        Assert.Equal("E-REG-PARAMETRO-INVALIDO", VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(inicio, 0).Error.Codigo);
    }
}
