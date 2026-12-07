using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class OrganoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-11")]
    public void Crear_TiposYModalidadesValidos_NormalizaYSerializaCanonicamente()
    {
        var gobierno = Organo.Crear(
            Guid.CreateVersion7(),
            TipoOrgano.Gobierno,
            esUnipersonal: false,
            ModalidadAsamblea.Socios);
        Assert.True(gobierno.EsExito);
        Assert.Equal("GOBIERNO", gobierno.Valor.TipoComoTexto());
        Assert.False(gobierno.Valor.EsUnipersonal);
        Assert.Equal("SOCIOS", gobierno.Valor.ModalidadAsambleaComoTexto());

        var controlUnipersonal = Organo.Crear(
            Guid.CreateVersion7(),
            TipoOrgano.Control,
            esUnipersonal: true,
            ModalidadAsamblea.Representantes);
        Assert.True(controlUnipersonal.EsExito);
        Assert.Equal("CONTROL", controlUnipersonal.Valor.TipoComoTexto());
        Assert.True(controlUnipersonal.Valor.EsUnipersonal);
        Assert.Equal("REPRESENTANTES", controlUnipersonal.Valor.ModalidadAsambleaComoTexto());

        var cumplimiento = Organo.Crear(
            Guid.CreateVersion7(),
            TipoOrgano.Cumplimiento,
            esUnipersonal: false,
            ModalidadAsamblea.Socios);
        Assert.True(cumplimiento.EsExito);
        Assert.Equal("CUMPLIMIENTO", cumplimiento.Valor.TipoComoTexto());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-11")]
    public void Crear_RechazaIdentificadorVacioEnumsInvalidosYGobiernoUnipersonal()
    {
        Assert.Equal("E-GOB-ORGANO-ID", Organo.Crear(
            Guid.Empty,
            TipoOrgano.Directivo,
            esUnipersonal: false,
            ModalidadAsamblea.Socios).Error.Codigo);

        Assert.Equal("E-GOB-TIPO-ORGANO", Organo.Crear(
            Guid.CreateVersion7(),
            (TipoOrgano)99,
            esUnipersonal: false,
            ModalidadAsamblea.Socios).Error.Codigo);

        Assert.Equal("E-GOB-MODALIDAD-ASAMBLEA", Organo.Crear(
            Guid.CreateVersion7(),
            TipoOrgano.Directivo,
            esUnipersonal: false,
            (ModalidadAsamblea)99).Error.Codigo);

        Assert.Equal("E-GOB-ORGANO-UNIPERSONAL-NO-APLICA", Organo.Crear(
            Guid.CreateVersion7(),
            TipoOrgano.Gobierno,
            esUnipersonal: true,
            ModalidadAsamblea.Socios).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-11")]
    public void Parsear_ReconoceTodosLosValoresPermitidosYRechazaDesconocidos()
    {
        Assert.Equal(TipoOrgano.Gobierno, Organo.ParsearTipo(" gobierno ").Valor);
        Assert.Equal(TipoOrgano.Directivo, Organo.ParsearTipo("DIRECTIVO").Valor);
        Assert.Equal(TipoOrgano.Control, Organo.ParsearTipo("CONTROL").Valor);
        Assert.Equal(TipoOrgano.ComiteCredito, Organo.ParsearTipo("COMITE_CREDITO").Valor);
        Assert.Equal(TipoOrgano.Electoral, Organo.ParsearTipo("ELECTORAL").Valor);
        Assert.Equal(TipoOrgano.Cumplimiento, Organo.ParsearTipo("CUMPLIMIENTO").Valor);
        Assert.Equal("E-GOB-TIPO-ORGANO", Organo.ParsearTipo("OTRO").Error.Codigo);

        Assert.Equal(ModalidadAsamblea.Socios, Organo.ParsearModalidadAsamblea("socios").Valor);
        Assert.Equal(ModalidadAsamblea.Representantes, Organo.ParsearModalidadAsamblea("REPRESENTANTES").Valor);
        Assert.Equal("E-GOB-MODALIDAD-ASAMBLEA", Organo.ParsearModalidadAsamblea("MIXTA").Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-106")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    [Trait("Criterio", "SCRUM-106/CA-2")]
    public void PosesionarYCesar_ValidaInvariantesDeOrganoFechaYMotivo()
    {
        var organo = Organo.Crear(Guid.CreateVersion7(), TipoOrgano.Directivo, false, ModalidadAsamblea.Socios).Valor;
        var otroOrgano = Organo.Crear(Guid.CreateVersion7(), TipoOrgano.Control, false, ModalidadAsamblea.Socios).Valor;
        var fechaPosesion = new DateOnly(2026, 11, 26);

        var posesion = organo.Posesionar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "PRESIDENTE",
            "PRINCIPAL",
            fechaPosesion,
            Dinero.DeCentavos(250_000));
        Assert.True(posesion.EsExito);
        Assert.True(posesion.Valor.EnFunciones);
        Assert.Equal(250_000L, posesion.Valor.Caucion?.Centavos);

        var otroOrganoCese = otroOrgano.Cesar(posesion.Valor, fechaPosesion.AddDays(5), "RENUNCIA");
        Assert.True(otroOrganoCese.EsFallo);
        Assert.Equal("E-GOB-ORGANO-INCOMPATIBLE", otroOrganoCese.Error.Codigo);

        var fechaAnterior = organo.Cesar(posesion.Valor, fechaPosesion.AddDays(-1), "RENUNCIA");
        Assert.True(fechaAnterior.EsFallo);
        Assert.Equal("E-GOB-CESE-INVALIDO", fechaAnterior.Error.Codigo);

        var motivoInvalido = organo.Cesar(posesion.Valor, fechaPosesion.AddDays(1), "OTRO");
        Assert.True(motivoInvalido.EsFallo);
        Assert.Equal("E-GOB-MOTIVO-CESE", motivoInvalido.Error.Codigo);

        var ceseOk = organo.Cesar(posesion.Valor, fechaPosesion.AddDays(30), "FIN_PERIODO");
        Assert.True(ceseOk.EsExito);
        Assert.False(posesion.Valor.EnFunciones);
        Assert.Equal("FIN_PERIODO", posesion.Valor.MotivoCese);

        var dobleCese = organo.Cesar(posesion.Valor, fechaPosesion.AddDays(31), "RENUNCIA");
        Assert.True(dobleCese.EsFallo);
        Assert.Equal("E-GOB-DIGNATARIO-CESADO", dobleCese.Error.Codigo);
    }
}
