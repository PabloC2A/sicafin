using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D13;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-36")]
public sealed class MantenerCatalogosExternosIntegracionPruebas : BaseDePrueba
{
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid ArticuloNormaValidoId = Guid.Parse("7cf797de-84a9-5dec-b153-f8f0e4032710");
    private static readonly Guid ArticuloNormaDerogadoId = Guid.Parse("e52b3295-a80e-5068-8d76-1899fb7bfa04");

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    [Trait("Criterio", "SCRUM-36/CA-4")]
    [Trait("Criterio", "SCRUM-36/CA-5")]
    public async Task CargarCatalogo_CiiuYDestinoCreditoYEnteNuevo_PersisteHomologaTraduceYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 0, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var comandoCiiuId = Guid.CreateVersion7();
            var comandoCiiu = new CargarCatalogoComando(
                comandoCiiuId,
                "SEPS",
                "Superintendencia de Economía Popular y Solidaria",
                "Tabla 19",
                "Actividad económica CIIU",
                "Manual Técnico de Tablas V36.0",
                new DateOnly(2026, 1, 1),
                [
                    new ValorCatalogoEntrada("A0111", "Cultivo de cereales excepto arroz", new DateOnly(2026, 1, 1)),
                    new ValorCatalogoEntrada("G4711", "Comercio al por menor en almacenes", new DateOnly(2026, 1, 1)),
                ],
                [
                    new HomologacionCodigoEntrada("ACTIVIDAD_ECONOMICA_CIIU", "AGRICULTURA_CEREALES", "A0111", new DateOnly(2026, 1, 1)),
                    new HomologacionCodigoEntrada("ACTIVIDAD_ECONOMICA_CIIU", "COMERCIO_MENOR", "G4711", new DateOnly(2026, 1, 1)),
                ],
                ListaVerificacion: "ACTIVIDAD_ECONOMICA_CIIU",
                ValorVerificacion: "AGRICULTURA_CEREALES",
                FechaVerificacion: new DateOnly(2026, 7, 17));

            var cargaCiiu = await servicio.CargarCatalogo(comandoCiiu, ct);
            Assert.True(cargaCiiu.EsExito, cargaCiiu.EsFallo ? cargaCiiu.Error.Mensaje : string.Empty);
            Assert.False(cargaCiiu.Valor.EnteRegistrado);
            Assert.Equal("A0111", cargaCiiu.Valor.CodigoVerificado);
            Assert.Equal(2, cargaCiiu.Valor.Catalogo.Valores.Count);
            Assert.Equal(2, cargaCiiu.Valor.Catalogo.Homologaciones.Count);

            var reenvio = await servicio.CargarCatalogo(comandoCiiu, ct);
            Assert.True(reenvio.EsExito);
            Assert.Equal(cargaCiiu.Valor.Catalogo.CatalogoId, reenvio.Valor.Catalogo.CatalogoId);
            Assert.Equal("A0111", reenvio.Valor.CodigoVerificado);

            var conflicto = await servicio.CargarCatalogo(
                comandoCiiu with { VersionFuente = "Manual Técnico V99.0" },
                ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

            var cargaDestino = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla 18",
                    "Destino financiero",
                    "Manual Técnico de Tablas V36.0",
                    new DateOnly(2026, 1, 1),
                    [
                        new ValorCatalogoEntrada("MICRO_PRODUCTIVO", "Crédito microempresarial productivo", new DateOnly(2026, 1, 1)),
                        new ValorCatalogoEntrada("CONSUMO_ORDINARIO", "Crédito de consumo ordinario", new DateOnly(2026, 1, 1)),
                    ],
                    [
                        new HomologacionCodigoEntrada("DESTINO_CREDITO", "PRODUCTIVO", "MICRO_PRODUCTIVO", new DateOnly(2026, 1, 1)),
                    ],
                    ListaVerificacion: "DESTINO_CREDITO",
                    ValorVerificacion: "PRODUCTIVO",
                    FechaVerificacion: new DateOnly(2026, 11, 29)),
                ct);
            Assert.True(cargaDestino.EsExito, cargaDestino.EsFallo ? cargaDestino.Error.Mensaje : string.Empty);
            Assert.Equal("MICRO_PRODUCTIVO", cargaDestino.Valor.CodigoVerificado);

            var cargaEnteNuevo = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "CONAFIPS",
                    "Corporación Nacional de Finanzas Populares y Solidarias",
                    "Tabla 1",
                    "Líneas de fondeo territorial",
                    "Manual CONAFIPS V1.0",
                    new DateOnly(2026, 3, 1),
                    [
                        new ValorCatalogoEntrada("FND-01", "Fondeo productivo rural", new DateOnly(2026, 3, 1)),
                    ],
                    [
                        new HomologacionCodigoEntrada("FONDEO_EXTERNO", "RURAL", "FND-01", new DateOnly(2026, 3, 1)),
                    ]),
                ct);
            Assert.True(cargaEnteNuevo.EsExito, cargaEnteNuevo.EsFallo ? cargaEnteNuevo.Error.Mensaje : string.Empty);
            Assert.True(cargaEnteNuevo.Valor.EnteRegistrado);

            var traduccion = await servicio.Traducir(
                new TraducirCodigoConsulta("DESTINO_CREDITO", "PRODUCTIVO", new DateOnly(2026, 11, 29), "Tabla 18"),
                ct);
            Assert.True(traduccion.EsExito);
            Assert.True(traduccion.Valor.Encontrado);
            Assert.Equal("MICRO_PRODUCTIVO", traduccion.Valor.CodigoExterno);
            Assert.Equal("Tabla 18", traduccion.Valor.CatalogoNumero);
        }

        Assert.Equal(1L, ContarFilas("reg_ente_regulador WHERE codigo = 'CONAFIPS'"));
        Assert.Equal(1L, ContarFilas("cmp_catalogo_externo WHERE numero = 'Tabla 19' AND version_fuente = 'Manual Técnico de Tablas V36.0'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public async Task Traducir_VigenciasHistoricasYSinSolape_ResuelveSegunFechaDelHecho()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 10, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var res = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "BCE",
                    "Banco Central del Ecuador",
                    "Tabla BCE-01",
                    "Segmentos BCE",
                    "BCE-2026",
                    new DateOnly(2025, 1, 1),
                    [
                        new ValorCatalogoEntrada("SEG-HIST", "Segmento histórico 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
                        new ValorCatalogoEntrada("SEG-HIST", "Segmento histórico 2026", new DateOnly(2026, 1, 1)),
                    ],
                    [
                        new HomologacionCodigoEntrada("SEGMENTO_BCE", "MICRO", "SEG-HIST", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
                        new HomologacionCodigoEntrada("SEGMENTO_BCE", "MICRO", "SEG-HIST", new DateOnly(2026, 1, 1)),
                    ]),
                ct);
            Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);

            var hecho2025 = await servicio.Traducir(new TraducirCodigoConsulta("SEGMENTO_BCE", "MICRO", new DateOnly(2025, 8, 20)), ct);
            var hecho2026 = await servicio.Traducir(new TraducirCodigoConsulta("SEGMENTO_BCE", "MICRO", new DateOnly(2026, 8, 20)), ct);
            var fueraDeRango = await servicio.Traducir(new TraducirCodigoConsulta("SEGMENTO_BCE", "MICRO", new DateOnly(2024, 12, 1)), ct);

            Assert.True(hecho2025.EsExito && hecho2025.Valor.Encontrado);
            Assert.Equal("Segmento histórico 2025", hecho2025.Valor.Descripcion);

            Assert.True(hecho2026.EsExito && hecho2026.Valor.Encontrado);
            Assert.Equal("Segmento histórico 2026", hecho2026.Valor.Descripcion);

            Assert.True(fueraDeRango.EsExito);
            Assert.False(fueraDeRango.Valor.Encontrado);

            // Carga adicional sobre catálogo sembrado con valores previos (Tabla 2 V35.0) + reenvío idempotente y conflicto de contenido
            var cmdTablaSembrada = new CargarCatalogoComando(
                Guid.CreateVersion7(),
                "SEPS",
                "Superintendencia de Economía Popular y Solidaria",
                "Tabla 2",
                "Tipo de identificación",
                "Manual Técnico de Tablas V35.0",
                new DateOnly(2026, 7, 17),
                [new ValorCatalogoEntrada("E", "Cédula de extranjería", new DateOnly(2026, 8, 1))],
                [new HomologacionCodigoEntrada("TIPO_IDENTIFICACION", "EXTRANJERO", "E", new DateOnly(2026, 8, 1))],
                ListaVerificacion: "TIPO_IDENTIFICACION",
                ValorVerificacion: "EXTRANJERO",
                FechaVerificacion: new DateOnly(2026, 9, 1));

            var t2Carga = await servicio.CargarCatalogo(cmdTablaSembrada, ct);
            Assert.True(t2Carga.EsExito, t2Carga.EsFallo ? t2Carga.Error.Mensaje : string.Empty);
            Assert.Equal("E", t2Carga.Valor.CodigoVerificado);

            var t2Reenvio = await servicio.CargarCatalogo(cmdTablaSembrada, ct);
            Assert.True(t2Reenvio.EsExito);
            Assert.Equal(t2Carga.Valor.Catalogo.CatalogoId, t2Reenvio.Valor.Catalogo.CatalogoId);

            var t2Conflicto = await servicio.CargarCatalogo(
                cmdTablaSembrada with
                {
                    Valores = [new ValorCatalogoEntrada("E", "Descripción alterada", new DateOnly(2026, 8, 1))],
                },
                ct);
            Assert.True(t2Conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", t2Conflicto.Error.Codigo);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    public async Task TraducirYVerificarCarga_CatalogoAntesDeVigencia_NoDevuelveCodigoFuturaYResuelveHistorico()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 15, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var cmdFuturoAntesDeVigencia = new CargarCatalogoComando(
                Guid.CreateVersion7(),
                "SEPS",
                "Superintendencia de Economía Popular y Solidaria",
                "Tabla VIG-99",
                "Catálogo con vigencia futura",
                "V2027",
                new DateOnly(2027, 1, 1),
                [new ValorCatalogoEntrada("FUT_01", "Valor futuro 2027", new DateOnly(2026, 12, 1))],
                [new HomologacionCodigoEntrada("LISTA_VIGENCIA_99", "CLAVE_TEST", "FUT_01", new DateOnly(2026, 12, 1))],
                ListaVerificacion: "LISTA_VIGENCIA_99",
                ValorVerificacion: "CLAVE_TEST",
                FechaVerificacion: new DateOnly(2026, 12, 31));

            var cargaRechazada = await servicio.CargarCatalogo(cmdFuturoAntesDeVigencia, ct);
            Assert.True(cargaRechazada.EsFallo);
            Assert.Equal("E-CMP-HOMOLOGACION-NO-ENCONTRADA", cargaRechazada.Error.Codigo);
            Assert.Equal(0L, ContarFilas("cmp_catalogo_externo WHERE numero = 'Tabla VIG-99' AND version_fuente = 'V2027'"));

            var cargaValida = await servicio.CargarCatalogo(
                cmdFuturoAntesDeVigencia with
                {
                    ComandoId = Guid.CreateVersion7(),
                    FechaVerificacion = new DateOnly(2027, 1, 1),
                },
                ct);
            Assert.True(cargaValida.EsExito, cargaValida.EsFallo ? cargaValida.Error.Mensaje : string.Empty);
            Assert.Equal("FUT_01", cargaValida.Valor.CodigoVerificado);

            var diaAnterior = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_VIGENCIA_99", "CLAVE_TEST", new DateOnly(2026, 12, 31)),
                ct);
            Assert.True(diaAnterior.EsExito);
            Assert.False(diaAnterior.Valor.Encontrado);

            var primerDia = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_VIGENCIA_99", "CLAVE_TEST", new DateOnly(2027, 1, 1)),
                ct);
            Assert.True(primerDia.EsExito);
            Assert.True(primerDia.Valor.Encontrado);
            Assert.Equal("FUT_01", primerDia.Valor.CodigoExterno);

            var cargaHistorica = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla VIG-99",
                    "Catálogo con vigencia histórica",
                    "V2025",
                    new DateOnly(2025, 1, 1),
                    [
                        new ValorCatalogoEntrada("HIST_01", "Valor histórico 2025", new DateOnly(2025, 1, 1), new DateOnly(2026, 11, 30)),
                        new ValorCatalogoEntrada("HIST_02", "Valor histórico fin 2026", new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_VIGENCIA_99", "CLAVE_TEST", "HIST_01", new DateOnly(2025, 1, 1), new DateOnly(2026, 11, 30)),
                        new HomologacionCodigoEntrada("LISTA_VIGENCIA_99", "CLAVE_HIST", "HIST_02", new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31)),
                    ]),
                ct);
            Assert.True(cargaHistorica.EsExito, cargaHistorica.EsFallo ? cargaHistorica.Error.Mensaje : string.Empty);

            var consultaHistoricaNoviembre = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_VIGENCIA_99", "CLAVE_TEST", new DateOnly(2026, 11, 30)),
                ct);
            Assert.True(consultaHistoricaNoviembre.EsExito);
            Assert.True(consultaHistoricaNoviembre.Valor.Encontrado);
            Assert.Equal("HIST_01", consultaHistoricaNoviembre.Valor.CodigoExterno);

            var consultaHistoricaDiciembre = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_VIGENCIA_99", "CLAVE_HIST", new DateOnly(2026, 12, 31)),
                ct);
            Assert.True(consultaHistoricaDiciembre.EsExito);
            Assert.True(consultaHistoricaDiciembre.Valor.Encontrado);
            Assert.Equal("HIST_02", consultaHistoricaDiciembre.Valor.CodigoExterno);

            var diaAnteriorSigueSinFuturo = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_VIGENCIA_99", "CLAVE_TEST", new DateOnly(2026, 12, 31)),
                ct);
            Assert.True(diaAnteriorSigueSinFuturo.EsExito);
            Assert.False(diaAnteriorSigueSinFuturo.Valor.Encontrado);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    public async Task Traducir_DosEntesConMismoNumeroDeCatalogo_FiltraPorEnteYCatalogoIdSinAmbiguedad()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 18, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var cargaSeps = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla COMP-10",
                    "Catálogo compartido SEPS",
                    "V2025",
                    new DateOnly(2025, 1, 1),
                    [
                        new ValorCatalogoEntrada("SEPS-01", "Valor exclusivo SEPS 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_SHARED", "CLAVE_COMPARTIDA", "SEPS-01", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
                    ]),
                ct);
            Assert.True(cargaSeps.EsExito, cargaSeps.EsFallo ? cargaSeps.Error.Mensaje : string.Empty);

            var cargaBce = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "BCE",
                    "Banco Central del Ecuador",
                    "Tabla COMP-10",
                    "Catálogo compartido BCE",
                    "V2026",
                    new DateOnly(2026, 1, 1),
                    [
                        new ValorCatalogoEntrada("BCE-02", "Valor exclusivo BCE 2026", new DateOnly(2026, 1, 1)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_SHARED", "CLAVE_COMPARTIDA", "BCE-02", new DateOnly(2026, 1, 1)),
                    ]),
                ct);
            Assert.True(cargaBce.EsExito, cargaBce.EsFallo ? cargaBce.Error.Mensaje : string.Empty);

            // Al consultar con selector de ente SEPS en fecha 2026 no debe devolver el código de BCE aunque comparta número.
            var consultaSepsEn2026 = await servicio.Traducir(
                new TraducirCodigoConsulta(
                    "LISTA_SHARED",
                    "CLAVE_COMPARTIDA",
                    new DateOnly(2026, 6, 15),
                    "Tabla COMP-10",
                    EnteCodigo: "SEPS"),
                ct);
            Assert.True(consultaSepsEn2026.EsExito);
            Assert.False(consultaSepsEn2026.Valor.Encontrado);

            // Al consultar SEPS en 2025 devuelve exclusivamente el catálogo de SEPS.
            var consultaSepsEn2025 = await servicio.Traducir(
                new TraducirCodigoConsulta(
                    "LISTA_SHARED",
                    "CLAVE_COMPARTIDA",
                    new DateOnly(2025, 6, 15),
                    "Tabla COMP-10",
                    EnteCodigo: "SEPS"),
                ct);
            Assert.True(consultaSepsEn2025.EsExito);
            Assert.True(consultaSepsEn2025.Valor.Encontrado);
            Assert.Equal("SEPS-01", consultaSepsEn2025.Valor.CodigoExterno);
            Assert.Equal(cargaSeps.Valor.Catalogo.CatalogoId, consultaSepsEn2025.Valor.CatalogoId);

            // Filtrar explícitamente por CatalogoId de BCE también excluye SEPS.
            var consultaPorCatalogoId = await servicio.Traducir(
                new TraducirCodigoConsulta(
                    "LISTA_SHARED",
                    "CLAVE_COMPARTIDA",
                    new DateOnly(2026, 6, 15),
                    CatalogoId: cargaBce.Valor.Catalogo.CatalogoId),
                ct);
            Assert.True(consultaPorCatalogoId.EsExito);
            Assert.True(consultaPorCatalogoId.Valor.Encontrado);
            Assert.Equal("BCE-02", consultaPorCatalogoId.Valor.CodigoExterno);
            Assert.Equal(cargaBce.Valor.Catalogo.CatalogoId, consultaPorCatalogoId.Valor.CatalogoId);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    [Trait("Criterio", "SCRUM-36/CA-3")]
    public async Task CargarCatalogo_HomologacionAbiertaSobreValorConFechaFin_AlineaVigenciaYPermiteSucesor()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 19, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            // Se carga valor vigente hasta 2026-11-30 con homologación abierta (VigenteHasta: null):
            // el servicio debe alinear la homologación a 2026-11-30 para no bloquear al sucesor.
            var cargaInicial = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla SUC-01",
                    "Catálogo con traspaso sucesor",
                    "V1",
                    new DateOnly(2026, 1, 1),
                    [
                        new ValorCatalogoEntrada("ANTIGUO", "Código hasta noviembre", new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_SUCESOR", "ITEM_SUC", "ANTIGUO", new DateOnly(2026, 1, 1), VigenteHasta: null),
                    ]),
                ct);
            Assert.True(cargaInicial.EsExito, cargaInicial.EsFallo ? cargaInicial.Error.Mensaje : string.Empty);
            Assert.Equal(new DateOnly(2026, 11, 30), Assert.Single(cargaInicial.Valor.Catalogo.Homologaciones).VigenteHasta);

            // Se rechaza explícitamente si la homologación intenta superar la fecha fin del valor.
            var cargaExcedida = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla SUC-01",
                    "Catálogo con traspaso sucesor",
                    "V1",
                    new DateOnly(2026, 1, 1),
                    [
                        new ValorCatalogoEntrada("EXCEDIDO", "Valor con fin nov", new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_SUCESOR", "ITEM_EXC", "EXCEDIDO", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 15)),
                    ]),
                ct);
            Assert.True(cargaExcedida.EsFallo);
            Assert.Equal("E-REG-FECHA-INVALIDA", cargaExcedida.Error.Codigo);

            // Se registra el código sucesor desde 2026-12-01 sin colisionar (E-DAT-006) con la homologación previa.
            var cargaSucesor = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "Superintendencia de Economía Popular y Solidaria",
                    "Tabla SUC-01",
                    "Catálogo con traspaso sucesor",
                    "V1",
                    new DateOnly(2026, 1, 1),
                    [
                        new ValorCatalogoEntrada("SUCESOR", "Código sucesor desde diciembre", new DateOnly(2026, 12, 1)),
                    ],
                    [
                        new HomologacionCodigoEntrada("LISTA_SUCESOR", "ITEM_SUC", "SUCESOR", new DateOnly(2026, 12, 1)),
                    ]),
                ct);
            Assert.True(cargaSucesor.EsExito, cargaSucesor.EsFallo ? cargaSucesor.Error.Mensaje : string.Empty);

            var enNoviembre = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_SUCESOR", "ITEM_SUC", new DateOnly(2026, 11, 30), "Tabla SUC-01", "SEPS"),
                ct);
            Assert.True(enNoviembre.EsExito);
            Assert.True(enNoviembre.Valor.Encontrado);
            Assert.Equal("ANTIGUO", enNoviembre.Valor.CodigoExterno);

            var enDiciembre = await servicio.Traducir(
                new TraducirCodigoConsulta("LISTA_SUCESOR", "ITEM_SUC", new DateOnly(2026, 12, 1), "Tabla SUC-01", "SEPS"),
                ct);
            Assert.True(enDiciembre.EsExito);
            Assert.True(enDiciembre.Valor.Encontrado);
            Assert.Equal("SUCESOR", enDiciembre.Valor.CodigoExterno);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-2")]
    [Trait("Criterio", "SCRUM-36/CA-4")]
    [Trait("Criterio", "SCRUM-36/CA-5")]
    public async Task RegistrarTabla_JerarquiaNormativaYPoliticaRetencion_PersisteYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 20, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Admin#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionAdmin = await IniciarSesionAsync(servicioLogin, "admin.catalogos", "Clave!Admin#2026", ct);
        using (SesionActual.Establecer(sesionAdmin.UsuarioId, sesionAdmin.NombreUsuario, sesionAdmin.SesionUsuarioId, sesionAdmin.Roles))
        {
            var cmdJerarquia = new RegistrarTablaComando(
                Guid.CreateVersion7(),
                "JERARQUIA_NORMATIVA",
                Jerarquia: new DatosJerarquiaNormativaSolicitud(8, "Instructivos internos", "Instructivo operativo de caja"));

            var j1 = await servicio.RegistrarTabla(cmdJerarquia, ct);
            Assert.True(j1.EsExito, j1.EsFallo ? j1.Error.Mensaje : string.Empty);
            Assert.Equal(8, j1.Valor.Jerarquia!.Nivel);

            var j2 = await servicio.RegistrarTabla(cmdJerarquia, ct);
            Assert.True(j2.EsExito);
            Assert.Equal("Instructivos internos", j2.Valor.Jerarquia!.Nombre);

            var jConflicto = await servicio.RegistrarTabla(
                cmdJerarquia with
                {
                    Jerarquia = new DatosJerarquiaNormativaSolicitud(8, "Instructivos internos", "Otro ejemplo distinto"),
                },
                ct);
            Assert.True(jConflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", jConflicto.Error.Codigo);

            var cmdPolitica = new RegistrarTablaComando(
                Guid.CreateVersion7(),
                "POLITICA_RETENCION",
                PoliticaRetencion: new DatosPoliticaRetencionSolicitud(
                    "EXPEDIENTE_CREDITO_PRUEBA",
                    "DIGITAL",
                    "cancelacion total",
                    15,
                    ArticuloNormaValidoId));

            var p1 = await servicio.RegistrarTabla(cmdPolitica, ct);
            Assert.True(p1.EsExito, p1.EsFallo ? p1.Error.Mensaje : string.Empty);
            Assert.Equal("EXPEDIENTE_CREDITO_PRUEBA", p1.Valor.PoliticaRetencion!.TipoRegistro);
            Assert.Equal("DIGITAL", p1.Valor.PoliticaRetencion.Soporte);

            var pConflicto = await servicio.RegistrarTabla(
                cmdPolitica with
                {
                    PoliticaRetencion = cmdPolitica.PoliticaRetencion! with { Soporte = "FISICO" },
                },
                ct);
            Assert.True(pConflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", pConflicto.Error.Codigo);

            var pDerogado = await servicio.RegistrarTabla(
                new RegistrarTablaComando(
                    Guid.CreateVersion7(),
                    "POLITICA_RETENCION",
                    PoliticaRetencion: new DatosPoliticaRetencionSolicitud(
                        "OTRO_REGISTRO",
                        "FISICO",
                        "cierre",
                        10,
                        ArticuloNormaDerogadoId)),
                ct);
            Assert.True(pDerogado.EsFallo);
            Assert.Equal("E-AUD-POLITICA-ARTICULO", pDerogado.Error.Codigo);

            var listado = await servicio.ListarCatalogos("SEPS", incluirValores: false, ct);
            Assert.True(listado.EsExito);
            Assert.Contains(listado.Valor.Jerarquias, j => j.Nivel == 8);
            Assert.Contains(listado.Valor.PoliticasRetencion, p => p.PoliticaRetencionId == p1.Valor.PoliticaRetencion.PoliticaRetencionId);
        }

        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public async Task OperacionesCatalogos_UsuarioNoAdministradorOAutorizadoConCajero_RetornanPermisoDenegado()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 29, 15, 25, 0, TimeSpan.Zero));
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Cajero#2026");

        PrepararUsuariosPrueba(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioCatalogos(reloj);

        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.catalogos", "Clave!Cajero#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var consulta = await servicio.ListarCatalogos(ct: ct);
            Assert.True(consulta.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", consulta.Error.Codigo);

            var carga = await servicio.CargarCatalogo(
                new CargarCatalogoComando(
                    Guid.CreateVersion7(),
                    "SEPS",
                    "SEPS",
                    "Tabla 19",
                    "Actividad económica CIIU",
                    "V99",
                    new DateOnly(2026, 1, 1),
                    [],
                    []),
                ct);
            Assert.True(carga.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", carga.Error.Codigo);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-36/CA-1")]
    public void DisparadoresBase_ProtegenNoDeleteVersionadoCierreYSinSolape()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var traductor = new TraductorErrores();

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM cmp_catalogo_externo WHERE numero = 'Tabla 2';", transaction: tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelete).Codigo);

        var catalogoId = Guid.CreateVersion7().ToString("D");
        var enteSeps = "b684ba7c-8407-5963-b086-61f48f2c5189";
        var valor1Id = Guid.CreateVersion7().ToString("D");
        cn.Execute(
            """
            INSERT INTO cmp_catalogo_externo (catalogo_id, ente_id, numero, nombre, version_fuente, vigente_desde)
            VALUES (@catalogoId, @enteId, 'Tabla TEST', 'Catálogo prueba', 'V1', '2026-01-01');
            INSERT INTO cmp_valor_catalogo (valor_id, catalogo_id, codigo, descripcion, vigente_desde, vigente_hasta)
            VALUES (@valorId, @catalogoId, 'X1', 'Valor inicial', '2026-01-01', NULL);
            """,
            new { catalogoId, enteId = enteSeps, valorId = valor1Id },
            tx);

        var exSolape = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO cmp_valor_catalogo (valor_id, catalogo_id, codigo, descripcion, vigente_desde, vigente_hasta)
                VALUES (@valorId2, @catalogoId, 'X1', 'Valor solapado', '2026-06-01', NULL);
                """,
                new { valorId2 = Guid.CreateVersion7().ToString("D"), catalogoId },
                tx));
        Assert.Equal(CodigosError.Dat006, traductor.Traducir(exSolape).Codigo);

        var exInmutable = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cmp_valor_catalogo SET descripcion = 'Mutada' WHERE valor_id = @valorId;",
                new { valorId = valor1Id },
                tx));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exInmutable).Codigo);

        cn.Execute(
            "UPDATE cmp_valor_catalogo SET vigente_hasta = '2026-06-30' WHERE valor_id = @valorId;",
            new { valorId = valor1Id },
            tx);

        var exReCierre = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cmp_valor_catalogo SET vigente_hasta = '2026-07-31' WHERE valor_id = @valorId;",
                new { valorId = valor1Id },
                tx));
        Assert.Equal(CodigosError.Dat004, traductor.Traducir(exReCierre).Codigo);

        var exDeleteValor = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM cmp_valor_catalogo WHERE valor_id = @valorId;", new { valorId = valor1Id }, tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDeleteValor).Codigo);

        var hom1Id = Guid.CreateVersion7().ToString("D");
        cn.Execute(
            """
            INSERT INTO cmp_homologacion_codigo (homologacion_id, lista_interna, valor_interno, valor_id, vigente_desde, vigente_hasta)
            VALUES (@homId, 'LISTA_T', 'ITEM_1', @valorId, '2026-01-01', NULL);
            """,
            new { homId = hom1Id, valorId = valor1Id },
            tx);

        var exHomSolape = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO cmp_homologacion_codigo (homologacion_id, lista_interna, valor_interno, valor_id, vigente_desde, vigente_hasta)
                VALUES (@homId2, 'LISTA_T', 'ITEM_1', @valorId, '2026-05-01', NULL);
                """,
                new { homId2 = Guid.CreateVersion7().ToString("D"), valorId = valor1Id },
                tx));
        Assert.Equal(CodigosError.Dat006, traductor.Traducir(exHomSolape).Codigo);

        var exHomInmutable = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cmp_homologacion_codigo SET valor_interno = 'MUTADO' WHERE homologacion_id = @homId;",
                new { homId = hom1Id },
                tx));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exHomInmutable).Codigo);

        cn.Execute(
            "UPDATE cmp_homologacion_codigo SET vigente_hasta = '2026-06-30' WHERE homologacion_id = @homId;",
            new { homId = hom1Id },
            tx);

        var exHomReCierre = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cmp_homologacion_codigo SET vigente_hasta = '2026-07-31' WHERE homologacion_id = @homId;",
                new { homId = hom1Id },
                tx));
        Assert.Equal(CodigosError.Dat004, traductor.Traducir(exHomReCierre).Codigo);

        var exHomDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM cmp_homologacion_codigo WHERE homologacion_id = @homId;", new { homId = hom1Id }, tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exHomDelete).Codigo);

        var exEnteDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM reg_ente_regulador WHERE codigo = 'SEPS';", transaction: tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exEnteDelete).Codigo);

        var exJerarquiaDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM reg_jerarquia_normativa WHERE nivel = 1;", transaction: tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exJerarquiaDelete).Codigo);

        var exPoliticaDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute("DELETE FROM aud_politica_retencion WHERE tipo_registro = 'BITACORA';", transaction: tx));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exPoliticaDelete).Codigo);

        tx.Rollback();
    }

    private void PrepararUsuariosPrueba(string hashClave)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        InsertarUsuarioConRol("admin.catalogos", "0102030405", Rol.AdministradorSistemaId, hashClave);
        var cajeroId = InsertarUsuarioConRol("cajero.catalogos", "0102030406", RolCajeroId, hashClave);

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new { rolId = RolCajeroId.ToString("D"), permiso = ServicioMantenerCatalogosExternos.PermisoMantenerCatalogosExternos },
            tx);
        tx.Commit();
        _ = cajeroId;
    }

    private Guid InsertarUsuarioConRol(string nombreUsuario, string cedula, Guid rolId, string hashClave)
    {
        using var cn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Usuario', 'Catalogos', NULL,
                '1989-03-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);
        tx.Commit();
        return usuarioId;
    }

    private long ContarFilas(string expresionTabla)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {expresionTabla};");
    }

    private void VerificarCadenaBitacoraIntegra()
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static async Task<SesionIniciada> IniciarSesionAsync(
        ServicioIniciarSesion servicioLogin,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Consola-Admin"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        return login.Valor;
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioMantenerCatalogosExternos CrearServicioCatalogos(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        return new ServicioMantenerCatalogosExternos(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new EnteReguladorRepositorio(),
            new CatalogoExternoRepositorio(),
            new JerarquiaNormativaRepositorio(),
            new PoliticaRetencionRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor);
    }
}
