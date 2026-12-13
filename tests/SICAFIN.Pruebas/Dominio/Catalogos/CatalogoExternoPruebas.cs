using SICAFIN.Dominio.Catalogos;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.Catalogos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-36")]
public sealed class CatalogoExternoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    public void Traducir_MismaListaEnDistintasFechas_ResuelveCodigoVigenteAlaFechaDelHecho()
    {
        var catalogoId = Guid.CreateVersion7();
        var enteId = Guid.CreateVersion7();
        var valorHistoricoId = Guid.CreateVersion7();
        var valorVigenteId = Guid.CreateVersion7();

        var v1 = ValorCatalogo.Crear(
            valorHistoricoId,
            catalogoId,
            "A0111_OLD",
            "Cultivo de cereales CIIU v3",
            new DateOnly(2025, 1, 1),
            new DateOnly(2025, 12, 31)).Valor;

        var v2 = ValorCatalogo.Crear(
            valorVigenteId,
            catalogoId,
            "A0111",
            "Cultivo de cereales CIIU v4",
            new DateOnly(2026, 1, 1)).Valor;

        var h1 = HomologacionCodigo.Crear(
            Guid.CreateVersion7(),
            "ACTIVIDAD_ECONOMICA",
            "AGRICULTURA_CEREALES",
            valorHistoricoId,
            new DateOnly(2025, 1, 1),
            new DateOnly(2025, 12, 31)).Valor;

        var h2 = HomologacionCodigo.Crear(
            Guid.CreateVersion7(),
            "ACTIVIDAD_ECONOMICA",
            "AGRICULTURA_CEREALES",
            valorVigenteId,
            new DateOnly(2026, 1, 1)).Valor;

        var catalogo = CatalogoExterno.Crear(
            catalogoId,
            enteId,
            "Tabla 19",
            "Actividad económica CIIU",
            "Manual Técnico V35.0",
            new DateOnly(2025, 1, 1),
            [v1, v2],
            [h1, h2]);

        Assert.True(catalogo.EsExito, catalogo.EsFallo ? catalogo.Error.Mensaje : string.Empty);

        var en2025 = catalogo.Valor.Traducir("ACTIVIDAD_ECONOMICA", "AGRICULTURA_CEREALES", new DateOnly(2025, 6, 15));
        var en2026 = catalogo.Valor.Traducir("ACTIVIDAD_ECONOMICA", "AGRICULTURA_CEREALES", new DateOnly(2026, 7, 17));
        var antesDeVigencia = catalogo.Valor.Traducir("ACTIVIDAD_ECONOMICA", "AGRICULTURA_CEREALES", new DateOnly(2024, 12, 31));

        Assert.True(en2025.EsExito);
        Assert.Equal("A0111_OLD", en2025.Valor.Codigo);

        Assert.True(en2026.EsExito);
        Assert.Equal("A0111", en2026.Valor.Codigo);

        Assert.True(antesDeVigencia.EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_ValoresYSinSolape_RechazaVigenciasSolapadasConEDat006()
    {
        var catalogoId = Guid.CreateVersion7();
        var enteId = Guid.CreateVersion7();

        var v1 = ValorCatalogo.Crear(
            Guid.CreateVersion7(),
            catalogoId,
            "01",
            "Comercial",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 6, 30)).Valor;

        var vSolapado = ValorCatalogo.Crear(
            Guid.CreateVersion7(),
            catalogoId,
            "01",
            "Comercial revisado",
            new DateOnly(2026, 6, 15)).Valor;

        var resultado = CatalogoExterno.Crear(
            catalogoId,
            enteId,
            "Tabla 18",
            "Destino financiero",
            "Manual Técnico V35.0",
            new DateOnly(2026, 1, 1),
            [v1, vSolapado]);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Dat006, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void CerrarVigencia_ValorOHomologacionYaCerrada_RetornaEDat004()
    {
        var valor = ValorCatalogo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "02",
            "Vivienda",
            new DateOnly(2026, 1, 1)).Valor;

        var catalogo = CatalogoExterno.Crear(valor.CatalogoId, Guid.CreateVersion7(), "1", "Valores",
            "2026", valor.VigenteDesde, [valor]).Valor;
        Assert.True(catalogo.CerrarVigenciaValor(valor.ValorId, new DateOnly(2026, 5, 31)).EsExito);
        Assert.Equal(new DateOnly(2026, 5, 31), Assert.Single(catalogo.Valores).VigenteHasta);
        Assert.Null(valor.VigenteHasta);

        var segundoCierre = catalogo.CerrarVigenciaValor(valor.ValorId, new DateOnly(2026, 6, 30));

        Assert.True(segundoCierre.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundoCierre.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_VigenciaHastaAnteriorADesde_RetornaErrorFuncional()
    {
        var resultado = ValorCatalogo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "03",
            "Consumo",
            new DateOnly(2026, 5, 10),
            new DateOnly(2026, 5, 1));

        Assert.True(resultado.EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_HomologacionHuerfanaConValoresVacios_RetornaErrorFuncional()
    {
        var homologacion = HomologacionCodigo.Crear(
            Guid.CreateVersion7(),
            "LISTA_PRUEBA",
            "valor_interno",
            Guid.CreateVersion7(),
            new DateOnly(2026, 1, 1)).Valor;

        var resultado = CatalogoExterno.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Tabla H",
            "Catálogo sin valores",
            "V1",
            new DateOnly(2026, 1, 1),
            [],
            [homologacion]);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-CMP-VALOR-NO-ENCONTRADO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Traducir_ValoresConIdDuplicadoYValorInternoMinusculas_ResuelveSinExcepcion()
    {
        var catalogoId = Guid.CreateVersion7();
        var valorId = Guid.CreateVersion7();
        var v = ValorCatalogo.Crear(valorId, catalogoId, "C1", "Desc C1", new DateOnly(2026, 1, 1)).Valor;
        var h = HomologacionCodigo.Crear(Guid.CreateVersion7(), "lista_dup", "clave_min", valorId, new DateOnly(2026, 1, 1)).Valor;

        Assert.Equal("CLAVE_MIN", h.ValorInterno);

        var res = CatalogoExterno.Traducir("LISTA_DUP", "clave_min", new DateOnly(2026, 6, 1), [v, v], [h]);

        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.Equal("C1", res.Valor.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    public void Traducir_FechaOperativaAnteriorAVigenciaDelCatalogo_RetornaNoEncontrado()
    {
        var catalogoId = Guid.CreateVersion7();
        var valorId = Guid.CreateVersion7();
        var valor = ValorCatalogo.Crear(valorId, catalogoId, "COD_2027", "Código futuro", new DateOnly(2026, 12, 1)).Valor;
        var homologacion = HomologacionCodigo.Crear(Guid.CreateVersion7(), "LISTA_VIG", "CLAVE_VIG", valorId, new DateOnly(2026, 12, 1)).Valor;
        var catalogo = CatalogoExterno.Crear(
            catalogoId,
            Guid.CreateVersion7(),
            "Tabla Vigencia",
            "Catálogo con vigencia futura",
            "V2027",
            new DateOnly(2027, 1, 1),
            [valor],
            [homologacion]).Valor;

        var antesDeVigencia = catalogo.Traducir("LISTA_VIG", "CLAVE_VIG", new DateOnly(2026, 12, 31));
        Assert.True(antesDeVigencia.EsFallo);
        Assert.Equal("E-CMP-HOMOLOGACION-NO-ENCONTRADA", antesDeVigencia.Error.Codigo);

        var enVigencia = catalogo.Traducir("LISTA_VIG", "CLAVE_VIG", new DateOnly(2027, 1, 1));
        Assert.True(enVigencia.EsExito, enVigencia.EsFallo ? enVigencia.Error.Mensaje : string.Empty);
        Assert.Equal("COD_2027", enVigencia.Valor.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void Crear_HomologacionAbiertaOExcedidaConValorCaducado_RetornaErrorFuncional()
    {
        var catalogoId = Guid.CreateVersion7();
        var valorId = Guid.CreateVersion7();
        var valor = ValorCatalogo.Crear(
            valorId,
            catalogoId,
            "COD_OLD",
            "Valor caducado el 30 de noviembre",
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 11, 30)).Valor;
        var homologacionAbierta = HomologacionCodigo.Crear(
            Guid.CreateVersion7(),
            "LISTA_CAD",
            "ITEM_1",
            valorId,
            new DateOnly(2026, 1, 1),
            vigenteHasta: null).Valor;
        var homologacionExcedida = HomologacionCodigo.Crear(
            Guid.CreateVersion7(),
            "LISTA_CAD",
            "ITEM_2",
            valorId,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 1)).Valor;

        var resAbierta = CatalogoExterno.Crear(
            catalogoId,
            Guid.CreateVersion7(),
            "Tabla 99",
            "Catálogo de vigencia acotada",
            "V1",
            new DateOnly(2026, 1, 1),
            [valor],
            [homologacionAbierta]);
        var resExcedida = CatalogoExterno.Crear(
            catalogoId,
            Guid.CreateVersion7(),
            "Tabla 99",
            "Catálogo de vigencia acotada",
            "V1",
            new DateOnly(2026, 1, 1),
            [valor],
            [homologacionExcedida]);

        Assert.True(resAbierta.EsFallo);
        Assert.Equal("E-REG-FECHA-INVALIDA", resAbierta.Error.Codigo);
        Assert.True(resExcedida.EsFallo);
        Assert.Equal("E-REG-FECHA-INVALIDA", resExcedida.Error.Codigo);
    }
}
