using SICAFIN.Dominio.Catalogos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Reportes;

namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
public sealed class IntegridadDominioPruebas
{
    private static readonly DateOnly Fecha = new(2026, 6, 1);

    [Theory]
    [InlineData("socio@caja..ec", false)]
    [InlineData("socio@caja.ec.", false)]
    [InlineData("socio@-caja.ec", false)]
    [InlineData("socio..uno@caja.ec", false)]
    [InlineData(" socio+uno@caja.com.ec ", true)]
    public void Correo_ValidaCadaEtiqueta(string correo, bool esperado) =>
        Assert.Equal(esperado, IdentificacionEcuatoriana.EsCorreoValido(correo));

    [Fact]
    public void Conversion_RechazaResultadoFueraDelRangoTecnico()
    {
        var resultado = Tasa.DeProporcion(10m).ANominalEfectivaAnual();
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-COM-TASA-RANGO", resultado.Error.Codigo);
    }

    [Fact]
    public void Conversion_FrecuenciaAltaNoPierdeConvergencia()
    {
        var resultado = Tasa.DeProporcion(999m).AEfectivaNominalAnual(365);
        Assert.True(resultado.EsExito);
        Assert.Equal(6_973_535L, resultado.Valor.Millonesimas);
    }

    [Fact]
    public void Catalogo_DosCodigosConLaMismaIdentidadDevuelvenError()
    {
        var id = Guid.CreateVersion7();
        var valor = Guid.CreateVersion7();
        var a = ValorCatalogo.Crear(valor, id, "A", "A", Fecha).Valor;
        var b = ValorCatalogo.Crear(valor, id, "B", "B", Fecha).Valor;
        var resultado = CatalogoExterno.Crear(id, Guid.CreateVersion7(), "1", "Tabla", "1", Fecha, [a, b]);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-CMP-VALOR-INVALIDO", resultado.Error.Codigo);
    }

    [Fact]
    public void PerfilRestringido_ExigeElDatoParaComprobarLaCoincidencia()
    {
        var perfil = PerfilSujetoCredito.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), 18, 70, "A", "F", Dinero.Cero).Valor;
        Assert.False(perfil.Admite(25, Dinero.Cero));
        Assert.False(perfil.Admite(25, Dinero.Cero, "  "));
        Assert.True(perfil.Admite(25, Dinero.Cero, " f "));
    }

    [Fact]
    public void Resu_UnaMismaTransaccionNoPuedeAlcanzarElUmbralPorDuplicado()
    {
        var operacion = new OperacionResuCandidata(Guid.CreateVersion7(), Guid.CreateVersion7(), Fecha, Dinero.DeDolares(60), true);
        var resultado = MotorPla.AcumularResu([operacion, operacion], Dinero.DeDolares(100));
        Assert.True(resultado.EsFallo);
        Assert.Equal(MotorPla.CodigoErrorContextoInvalido, resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(1, 2, -1)]
    [InlineData(long.MinValue, 0, 0)]
    [InlineData(long.MaxValue, -1, 1)]
    public void Cuadre_RechazaImportesOToleranciaInvalidos(long reportado, long contable, long tolerancia)
    {
        var resultado = LineaReporteEmitido.CrearCuadre(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), reportado, contable, tolerancia);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-REP-LINEA-RANGO", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData("x >= a < b")]
    [InlineData("x => y")]
    [InlineData("x === y")]
    public void Regla_NoAdmiteComparacionesAmbiguas(string expresion)
    {
        var resultado = ReglaCumplimiento.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), Guid.CreateVersion7(), "L", "Límite", TipoControlCumplimiento.Preventivo,
            MomentoControlCumplimiento.Transaccion, expresion, SeveridadReglaCumplimiento.Bloqueo);
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-REG-REGLA-EXPRESION", resultado.Error.Codigo);
    }
}
