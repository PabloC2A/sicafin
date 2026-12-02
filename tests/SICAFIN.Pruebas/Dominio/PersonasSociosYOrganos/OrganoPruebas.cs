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
}
