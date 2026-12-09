using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Territorio;

namespace SICAFIN.Pruebas.Dominio.Institucion;

using Institucion = SICAFIN.Dominio.Institucion.Institucion;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-34")]
public sealed class InstitucionPruebas
{
    [Theory]
    [InlineData("1102030887001")] // Persona natural provincia 11 (Loja), módulo 10
    [InlineData("1190001233001")] // Sociedad privada (tercer dígito 9), módulo 11
    [InlineData("1760001550001")] // Entidad pública (tercer dígito 6), módulo 11
    [Trait("Criterio", "SCRUM-34/CA-5")]
    public void EsRucEcuatorianoValido_RucsValidos_RetornaTrue(string ruc)
    {
        Assert.True(Institucion.EsRucEcuatorianoValido(ruc));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("110203088700")]     // Menos de 13 dígitos
    [InlineData("2502030887001")]    // Provincia inválida (25)
    [InlineData("1102030888001")]    // Dígito verificador incorrecto (natural)
    [InlineData("1190001234001")]    // Dígito verificador incorrecto (privada)
    [InlineData("1760001560001")]    // Dígito verificador incorrecto (pública)
    [InlineData("1170001233001")]    // Tercer dígito 7 inválido
    [InlineData("1190001233000")]    // Establecimiento 000 inválido
    [Trait("Criterio", "SCRUM-34/CA-5")]
    public void Crear_RucInvalido_RetornaErrorFuncional(string? ruc)
    {
        var resultado = Institucion.Crear(
            Guid.CreateVersion7(),
            ruc ?? string.Empty,
            "Caja Comunal Valle de Loja",
            TipoEntidadInstitucion.Comunal,
            "SEPS-IGJ-2026-0148",
            new DateOnly(2026, 1, 15),
            "CAT-001",
            "UAFE-001",
            new DateOnly(2026, 2, 1),
            EstadoJuridicoInstitucion.Activa,
            EstadoRegularizacionInstitucion.Regularizada,
            new DateOnly(2026, 12, 31),
            seguroDepositos: false,
            "072570123",
            "contacto@cajaloja.fin.ec",
            ReglaSocioGarante.RechazarBaja);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-REG-RUC-INVALIDO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-1")]
    public void Crear_SeguroDepositosActivo_RechazaPorNormativaCajas()
    {
        var resultado = Institucion.Crear(
            Guid.CreateVersion7(),
            "1190001233001",
            "Caja de Ahorro El Bosque",
            TipoEntidadInstitucion.Ahorro,
            "SEPS-2026-0091",
            new DateOnly(2026, 1, 15),
            null,
            null,
            null,
            EstadoJuridicoInstitucion.Activa,
            EstadoRegularizacionInstitucion.Adecuacion,
            new DateOnly(2026, 12, 31),
            seguroDepositos: true,
            "072570123",
            "admin@elbosque.fin.ec",
            ReglaSocioGarante.RetenerAhorro);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-REG-SEGURO-DEPOSITOS", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-4")]
    public void EsVinculoCompatible_ComunalYAhorro_ValidaSegunSeps()
    {
        var comunal = Institucion.Crear(
            Guid.CreateVersion7(),
            "1190001233001",
            "Caja Comunal Sur",
            TipoEntidadInstitucion.Comunal,
            "SEPS-2026-001",
            new DateOnly(2026, 1, 10),
            null,
            null,
            null,
            EstadoJuridicoInstitucion.Activa,
            EstadoRegularizacionInstitucion.Regularizada,
            new DateOnly(2026, 12, 31),
            false,
            "072570123",
            "info@cajasur.fin.ec",
            ReglaSocioGarante.RechazarBaja).Valor;

        var ahorro = Institucion.Crear(
            Guid.CreateVersion7(),
            "1190001233001",
            "Caja de Ahorro Docente",
            TipoEntidadInstitucion.Ahorro,
            "SEPS-2026-002",
            new DateOnly(2026, 1, 10),
            null,
            null,
            null,
            EstadoJuridicoInstitucion.Activa,
            EstadoRegularizacionInstitucion.Regularizada,
            new DateOnly(2026, 12, 31),
            false,
            "072570123",
            "info@cajadocente.fin.ec",
            ReglaSocioGarante.RetenerAhorro).Valor;

        Assert.True(comunal.EsVinculoCompatible(TipoVinculoComun.Geografico));
        Assert.False(comunal.EsVinculoCompatible(TipoVinculoComun.Gremio));
        Assert.False(ahorro.EsVinculoCompatible(TipoVinculoComun.Geografico));
        Assert.True(ahorro.EsVinculoCompatible(TipoVinculoComun.Gremio));
        Assert.True(ahorro.EsVinculoCompatible(TipoVinculoComun.Barrial));
    }
}
