using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Gobierno;

using SICAFIN.Dominio.Institucion;


namespace SICAFIN.Pruebas.Dominio.Gobierno;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-107")]
public sealed class DignatarioPruebas
{
    private static readonly DateOnly Fecha = new(2026, 1, 1);

    [Theory]
    [InlineData("REPRESENTANTE_LEGAL", TipoOrgano.Gobierno, "REPRESENTANTE_LEGAL", true)]
    [InlineData("PRESIDENTE", TipoOrgano.Directivo, "VOCAL", true)]
    [InlineData("VICEPRESIDENTE", TipoOrgano.Control, "VOCAL", true)]
    [InlineData("SECRETARIO", TipoOrgano.Directivo, "VOCAL", true)]
    [InlineData("VOCAL", TipoOrgano.Control, "VOCAL", true)]
    [InlineData("PRESIDENTE", TipoOrgano.Gobierno, "VOCAL", false)]
    [InlineData("REPRESENTANTE_ASAMBLEA", TipoOrgano.Control, "VOCAL", false)]
    [InlineData("VOCAL", TipoOrgano.Directivo, "REPRESENTANTE_LEGAL", false)]
    public void VerificaCorrespondenciaDeCargoYOrgano(string cargo, TipoOrgano tipo, string cargoRequisito, bool esperado)
    {
        var resultado = CrearDignatario(cargo, tipo).VerificarRequisito(Requisito(cargoRequisito), true, Archivo(), Fecha, Guid.CreateVersion7(), null);
        Assert.Equal(esperado, resultado.EsExito);
        if (!esperado)
        {
            Assert.Equal("E-GOB-001", resultado.Error.Codigo);
            Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        }
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void VigenciaIncluyeAmbosExtremos(int dias, bool esperado)
    {
        var resultado = CrearDignatario("VOCAL", TipoOrgano.Control).VerificarRequisito(Requisito("VOCAL"), true, Archivo(), Fecha.AddDays(dias), Guid.CreateVersion7(), null);
        Assert.Equal(esperado, resultado.EsExito);
        if (!esperado)
        {
            Assert.Equal("E-GOB-001", resultado.Error.Codigo);
        }
    }

    [Fact]
    public void NoCumpleSinObservacionSeRechaza()
    {
        var resultado = CrearDignatario("VOCAL", TipoOrgano.Control).VerificarRequisito(Requisito("VOCAL"), false, Archivo(), Fecha, Guid.CreateVersion7(), " ");
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-GOB-OBSERVACION", resultado.Error.Codigo);
    }

    [Fact]
    public void ObservacionNoExcedeLimiteFisico()
    {
        var dignatario = CrearDignatario("VOCAL", TipoOrgano.Control);
        Assert.True(dignatario.VerificarRequisito(Requisito("VOCAL"), false, Archivo(), Fecha, Guid.CreateVersion7(), new string('a', 2000)).EsExito);
        Assert.True(dignatario.VerificarRequisito(Requisito("VOCAL"), false, Archivo(), Fecha, Guid.CreateVersion7(), new string('a', 2001)).EsFallo);
    }

    [Fact]
    public void ConservaLosDatosDeLaVerificacion()
    {
        var dignatario = CrearDignatario("VOCAL", TipoOrgano.Control);
        var requisito = Requisito("VOCAL");
        var respaldo = Archivo();
        var responsable = Guid.CreateVersion7();
        var resultado = dignatario.VerificarRequisito(requisito, false, respaldo, Fecha, responsable, "Pendiente");
        Assert.True(resultado.EsExito);
        Assert.Equal(dignatario.DignatarioId, resultado.Valor.DignatarioId);
        Assert.Equal(requisito.RequisitoId, resultado.Valor.RequisitoId);
        Assert.Equal(respaldo.ArchivoId, resultado.Valor.ArchivoId);
        Assert.Equal(responsable, resultado.Valor.ResponsableId);
        Assert.Equal(Fecha, resultado.Valor.Fecha);
        Assert.False(resultado.Valor.Cumple);
        Assert.Equal("Pendiente", resultado.Valor.Observacion);
    }

    [Fact]
    public void VigenciaSinFinYResponsableObligatorio()
    {
        var dignatario = CrearDignatario("VOCAL", TipoOrgano.Control);
        var requisito = new RequisitoCargo(Guid.CreateVersion7(), Guid.CreateVersion7(), "VOCAL", "SER_SOCIO", Fecha, null);
        Assert.True(dignatario.VerificarRequisito(requisito, true, Archivo(), Fecha.AddYears(10), Guid.CreateVersion7(), null).EsExito);
        Assert.Equal("E-GOB-VERIFICACION", dignatario.VerificarRequisito(requisito, true, Archivo(), Fecha, Guid.Empty, null).Error.Codigo);
    }

    [Fact]
    public void ObservacionCuentaCaracteresUnicode()
    {
        var dignatario = CrearDignatario("VOCAL", TipoOrgano.Control);
        var observacion = string.Concat(Enumerable.Repeat("😀", 2000));
        Assert.True(dignatario.VerificarRequisito(Requisito("VOCAL"), false, Archivo(), Fecha, Guid.CreateVersion7(), observacion).EsExito);
        Assert.True(dignatario.VerificarRequisito(Requisito("VOCAL"), false, Archivo(), Fecha, Guid.CreateVersion7(), observacion + "a").EsFallo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-106")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public void RegistrarCaucion_AceptaValorValidoYRechazaNegativoOCesado()
    {
        var organo = Organo.Crear(Guid.CreateVersion7(), TipoOrgano.Directivo, false, ModalidadAsamblea.Socios).Valor;
        var dignatario = organo.Posesionar(Guid.CreateVersion7(), Guid.CreateVersion7(), "REPRESENTANTE_LEGAL", "PRINCIPAL", Fecha).Valor;

        var ok = dignatario.RegistrarCaucion(Dinero.DeCentavos(500_000));
        Assert.True(ok.EsExito);
        Assert.Equal(500_000L, dignatario.Caucion?.Centavos);

        var negativo = dignatario.RegistrarCaucion(Dinero.DeCentavos(-1));
        Assert.True(negativo.EsFallo);
        Assert.Equal("E-GOB-CAUCION-INVALIDA", negativo.Error.Codigo);

        var cesado = organo.Cesar(dignatario, Fecha.AddDays(10), "RENUNCIA");
        Assert.True(cesado.EsExito);
        var trasCese = dignatario.RegistrarCaucion(Dinero.DeCentavos(100_000));
        Assert.True(trasCese.EsFallo);
        Assert.Equal("E-GOB-DIGNATARIO-CESADO", trasCese.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-106")]
    [Trait("Criterio", "SCRUM-106/CA-1")]
    public void CrearPosesion_RechazaCargoOrganoInvalidoYCalidadInvalida()
    {
        var organoDirectivo = Organo.Crear(Guid.CreateVersion7(), TipoOrgano.Directivo, false, ModalidadAsamblea.Socios).Valor;
        var repAsambleaFueraDeGobierno = Dignatario.Crear(
            Guid.CreateVersion7(),
            organoDirectivo,
            Guid.CreateVersion7(),
            "REPRESENTANTE_ASAMBLEA",
            "PRINCIPAL",
            Fecha);
        Assert.True(repAsambleaFueraDeGobierno.EsFallo);
        Assert.Equal("E-GOB-CARGO-ORGANO", repAsambleaFueraDeGobierno.Error.Codigo);

        var calidadInvalida = Dignatario.Crear(
            Guid.CreateVersion7(),
            organoDirectivo,
            Guid.CreateVersion7(),
            "VOCAL",
            "HONORARIO",
            Fecha);
        Assert.True(calidadInvalida.EsFallo);
        Assert.Equal("E-GOB-CALIDAD-INVALIDA", calidadInvalida.Error.Codigo);
    }
    private static Dignatario CrearDignatario(string cargo, TipoOrgano tipo) =>
        Dignatario.Crear(Guid.CreateVersion7(), cargo, Organo.Crear(Guid.CreateVersion7(), tipo, false, ModalidadAsamblea.Socios).Valor).Valor;

    private static RequisitoCargo Requisito(string cargo) => new(Guid.CreateVersion7(), Guid.CreateVersion7(), cargo, "SER_SOCIO", Fecha, Fecha);

    private static ArchivoDigital Archivo() => ArchivoDigital.Crear(Guid.CreateVersion7(), "respaldo", TipoDocumental.Evidencia, ClasificacionArchivo.Interna, new string('a', 64), 1, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7(), Guid.CreateVersion7()).Valor;
}
