using System.Globalization;
using System.Reflection;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-63")]
public sealed class ServicioVersionarParametroNormativoPruebas : BaseDePrueba
{
    private const string RolRepresentanteId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
    private const string RolSecretarioId = "9ebd01bb-dc09-51e1-a43c-21ce36f442ea";
    private const string GrupoG1Id = "c13302f7-f290-5fad-bfe4-aa2a27469f50";
    private const string SegmentoConsumoId = "bbfb78f8-c75f-59c3-9964-80402e2768a4";
    private const string NormaEstatutoId = "9222dfe4-fd16-557b-9749-a6e85ce65978";
    private const string NormaJprfId = "3b9f7660-aa13-59dc-97ff-6ca4d6d3820f";
    private const string NormaBceId = "7b6a1d4e-5230-5f98-9b14-123456782611";
    private const string ArticuloTopeActivosId = "534ecbeb-e014-51b1-9947-096c24433e2b";
    private const string ArticuloSuplenciaOcId = "8056011b-0e28-5028-b3b6-a50140e0d1f0";
    private const string ArticuloInactividadId = "5c55a4dd-346b-5e83-9ba7-fd66aec6486d";
    private const string ArticuloRequisitosId = "d0807bcb-ee82-53f0-ae80-beeca1562c93";
    private const string ParametroSuplenciaOcId = "84161a0c-e37e-5a71-81d5-a179667ef163";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private static readonly Guid SesionInstalacionId = Guid.Parse("01920000-0000-7000-8000-000000000001");

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    [Trait("Criterio", "SCRUM-63/CA-6")]
    public async Task VersionarParametro_ConservaVigenciaAnteriorYAplicaNuevoValorDesdeSuFecha()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();
        var parametrosVigentes = CrearParametrosVigentes();

        var fechaCambio = new DateOnly(2026, 12, 1);
        var inicial = await parametrosVigentes.ObtenerVigente("MESES_INACTIVIDAD_CUENTA", fechaCambio.AddDays(-1), ct);
        Assert.NotNull(inicial);

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var respuesta = await servicio.Versionar(
            Guid.CreateVersion7(),
            "MESES_INACTIVIDAD_CUENTA",
            18,
            fechaCambio,
            Guid.Parse(ArticuloInactividadId),
            "MESES",
            ct: ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var dto = Assert.IsType<ParametroNormativoDto>(respuesta.Datos);
        Assert.Equal(18, dto.Valor);
        Assert.Equal(fechaCambio, dto.VigenteDesde);
        Assert.Equal(inicial!.ParametroId, dto.ParametroAnteriorCerradoId);

        var antes = await parametrosVigentes.MesesInactividad(new DateOnly(2026, 11, 30), ct);
        var despues = await parametrosVigentes.MesesInactividad(new DateOnly(2026, 12, 1), ct);
        Assert.True(antes.EsExito);
        Assert.True(despues.EsExito);
        Assert.Equal((int)inicial.Valor, antes.Valor);
        Assert.Equal(18, despues.Valor);

        using var verificacion = AbrirConexion();
        Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    [Trait("Criterio", "SCRUM-63/CA-6")]
    public async Task VersionarOtrosTipos_TasaMaximaMedidaAlivioYRequisitoCargo_VersionaSinSobrescribir()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                """);
        }

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var tasa = await servicio.FijarTasaMaxima(new FijarTasaMaximaSegmentoComando(
            Guid.CreateVersion7(),
            Guid.Parse(SegmentoConsumoId),
            16_500_000L,
            new DateOnly(2026, 12, 1),
            Guid.Parse(NormaBceId)), ct);

        Assert.True(tasa.Exito, tasa.Error?.Mensaje);
        Assert.Equal(Guid.Parse("c0e3074c-6699-58b1-ab46-7dcb6de0bdcd"), tasa.Datos!.TasaAnteriorCerradaId);

        var medida = await servicio.RegistrarMedidaAlivio(new RegistrarMedidaAlivioComando(
            Guid.CreateVersion7(),
            Guid.Parse(NormaJprfId),
            "ALIVIO_SIERRA_2026",
            new DateOnly(2026, 11, 26),
            new DateOnly(2027, 2, 28),
            new DateOnly(2027, 3, 15),
            [new TerritorioAlivioEntrada("17", "1701")]), ct);

        Assert.True(medida.Exito, medida.Error?.Mensaje);
        Assert.Single(medida.Datos!.Territorios);

        var req = await servicio.VersionarRequisitoCargo(new VersionarRequisitoCargoComando(
            Guid.CreateVersion7(),
            Guid.Parse(GrupoG1Id),
            "REPRESENTANTE_LEGAL",
            "CAUCION",
            new DateOnly(2026, 12, 1),
            Guid.Parse(ArticuloRequisitosId)), ct);

        Assert.True(req.Exito, req.Error?.Mensaje);
        Assert.Equal("CAUCION", req.Datos!.Requisito);

        using var verificacion = AbrirConexion();
        Assert.Equal("2026-11-30", verificacion.ExecuteScalar<string>(
            "SELECT vigente_hasta FROM cre_tasa_maxima WHERE tasa_maxima_id = 'c0e3074c-6699-58b1-ab46-7dcb6de0bdcd';"));
        Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-2")]
    [Trait("Criterio", "SCRUM-63/CA-6")]
    public async Task VersionarParametro_ValorContradiceNormaSuperior_RegistraValidacionYNoLoDejaVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();
        var articuloEstatutoId = CrearArticuloEnNorma(NormaEstatutoId, "EST-ART-12");

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        // Norma superior: PCT_AHO_SOCIO = 500 (JPRF-F-2025-0154 nivel 6). Estatuto (nivel 7) propone 800 -> CONTRADICE.
        var pctAhoSocioId = Guid.Parse("cd75fc58-5f2b-5b10-8722-0509d7ef20e6");
        var rechazo = await servicio.VersionarParametro(new VersionarParametroNormativoComando(
            Guid.CreateVersion7(),
            "PCT_AHO_SOCIO",
            800,
            "PORCENTAJE_CENTESIMAS",
            new DateOnly(2026, 12, 1),
            articuloEstatutoId,
            pctAhoSocioId,
            "MAXIMO"), ct);

        Assert.True(rechazo.EsFallo);
        Assert.False(rechazo.Error.EsTecnico);
        Assert.Equal(ServicioVersionarParametroNormativo.CodigoErrorContradiceNormaSuperior, rechazo.Error.Codigo);

        // El valor superior sigue vigente (500) y el contradictorio NO quedó en reg_parametro_normativo.
        var vigente = await CrearParametrosVigentes().ObtenerVigente("PCT_AHO_SOCIO", new DateOnly(2026, 12, 1), ct);
        Assert.NotNull(vigente);
        Assert.Equal(500L, vigente!.Valor);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM reg_parametro_normativo WHERE codigo = 'PCT_AHO_SOCIO';"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_validacion_jerarquica' AND valor_nuevo LIKE '%CONTRADICE%';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-2")]
    [Trait("Criterio", "SCRUM-63/CA-6")]
    public async Task VersionarParametro_ValorMasEstrictoQueNormaSuperior_RegistraValidacionJerarquicaYDejaVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();
        var articuloEstatutoId = CrearArticuloEnNorma(NormaEstatutoId, "EST-ART-13");

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        // Estatuto (nivel 7) fija 15 días <= 30 días de SEPS (nivel 6) -> MAS_ESTRICTO.
        var exito = await servicio.VersionarParametro(new VersionarParametroNormativoComando(
            Guid.CreateVersion7(),
            "PLAZO_SUPLENCIA_OC",
            15,
            "DIAS_TERMINO",
            new DateOnly(2026, 12, 1),
            articuloEstatutoId,
            Guid.Parse(ParametroSuplenciaOcId),
            "MAXIMO"), ct);

        Assert.True(exito.Exito, exito.Error?.Mensaje);
        Assert.NotNull(exito.Datos!.ValidacionJerarquica);
        Assert.Equal("MAS_ESTRICTO", exito.Datos.ValidacionJerarquica!.Resultado);

        using var cn = AbrirConexion();
        Assert.Equal("MAS_ESTRICTO", cn.ExecuteScalar<string>(
            "SELECT resultado FROM reg_validacion_jerarquica WHERE validacion_id = @id;",
            new { id = exito.Datos.ValidacionJerarquica.ValidacionId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-3")]
    public async Task VersionarParametro_ConArticuloDerogado_RechazaConEReg003YNoPersiste()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();
        var articuloDerogadoId = CrearArticuloEnNorma(
            NormaEstatutoId,
            "EST-DEROGADO",
            estadoVigencia: "DEROGADO",
            fechaDerogacion: "2026-10-01");

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var respuesta = await servicio.VersionarParametro(new VersionarParametroNormativoComando(
            Guid.CreateVersion7(),
            "TOPE_ACTIVOS",
            55_000_000,
            "USD_CENTAVOS",
            new DateOnly(2026, 12, 1),
            articuloDerogadoId), ct);

        Assert.True(respuesta.EsFallo);
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(CodigosError.Reg003, respuesta.Error.Codigo);

        var vigente = await CrearParametrosVigentes().TopeActivos(new DateOnly(2026, 12, 1), ct);
        Assert.Equal(40_000_000L, vigente.Valor!.Value.Centavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-4")]
    public void DisparadoresDeBase_SeTraducenComoErrorFuncionalConCodigoYSinSqlCrudo()
    {
        var actor = PrepararActor();
        var traductor = new TraductorErrores();
        var articuloDerogadoId = CrearArticuloEnNorma(
            NormaEstatutoId,
            "EST-TRG-DER",
            estadoVigencia: "DEROGADO",
            fechaDerogacion: "2026-10-01");

        SesionDePrueba = actor.SesionId;
        using var cn = AbrirConexion();

        // 1. E-REG-003: trg_reg_parametro_normativo__articulo_vigente
        VerificarTrigger(cn, traductor, CodigosError.Reg003,
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @art, 'PARAM_TRG_3', 10, 'DIAS', '2026-11-26', @instante);
            """,
            new { id = Guid.CreateVersion7().ToString("D"), art = articuloDerogadoId.ToString("D"), instante = Instante });

        // 2. E-REG-007: trg_reg_parametro_normativo__tope_suplencia_oc_ins
        VerificarTrigger(cn, traductor, CodigosError.Reg007,
            """
            UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-30' WHERE parametro_id = @supId;
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @art, 'PLAZO_SUPLENCIA_OC', 31, 'DIAS_TERMINO', '2026-12-01', @instante);
            """,
            new { supId = ParametroSuplenciaOcId, id = Guid.CreateVersion7().ToString("D"), art = ArticuloSuplenciaOcId, instante = Instante });

        // 3. E-REG-009: trg_reg_feriado__sin_duplicado_vigente
        VerificarTrigger(cn, traductor, CodigosError.Reg009,
            """
            INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde, norma_id)
            VALUES (@id, '2026-12-25', 'Navidad duplicada', 'NACIONAL', '2026-06-01', NULL);
            """,
            new { id = Guid.CreateVersion7().ToString("D") });

        // 4. E-REG-010: trg_reg_parametro_normativo__vigencia_norma_ins
        VerificarTrigger(cn, traductor, CodigosError.Reg010,
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @art, 'PARAM_TRG_10', 10, 'DIAS', '2020-01-01', @instante);
            """,
            new { id = Guid.CreateVersion7().ToString("D"), art = ArticuloTopeActivosId, instante = Instante });

        // 5. E-DAT-001: sin borrado
        VerificarTrigger(cn, traductor, CodigosError.Dat001,
            "DELETE FROM reg_parametro_normativo WHERE parametro_id = @supId;",
            new { supId = ParametroSuplenciaOcId });

        // 6. E-DAT-003: version inmutable (y E-REG-008 si intenta superar 30 en PLAZO_SUPLENCIA_OC)
        VerificarTrigger(cn, traductor, CodigosError.Dat003,
            "UPDATE reg_parametro_normativo SET valor = 999 WHERE parametro_id = '7a9312d5-1838-5cd9-b6ab-edc509d5293c';",
            new { });

        VerificarTrigger(cn, traductor, CodigosError.Reg008,
            "UPDATE reg_parametro_normativo SET valor = 999 WHERE parametro_id = @supId;",
            new { supId = ParametroSuplenciaOcId });

        // 7. E-DAT-004: cierre de vigencia ya cerrado
        var feriadoCerradoId = Guid.CreateVersion7().ToString("D");
        cn.Execute(
            "INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde, vigente_hasta) VALUES (@id, '2026-07-24', 'Feriado local cerrado', 'LOCAL', '2026-01-01', '2026-07-24');",
            new { id = feriadoCerradoId });
        VerificarTrigger(cn, traductor, CodigosError.Dat004,
            "UPDATE reg_feriado SET vigente_hasta = '2026-08-01' WHERE feriado_id = @id;",
            new { id = feriadoCerradoId });

        // 8. E-DAT-006: vigencias sin solape
        VerificarTrigger(cn, traductor, CodigosError.Dat006,
            """
            INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
            VALUES (@id, @art, 'TOPE_ACTIVOS', 50000000, 'USD_CENTAVOS', '2026-12-01', @instante);
            """,
            new { id = Guid.CreateVersion7().ToString("D"), art = ArticuloTopeActivosId, instante = Instante });
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-5")]
    public async Task VersionarParametro_ComandoRepetido_EsIdempotenteYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();
        var comandoId = Guid.CreateVersion7();

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var comando = new VersionarParametroNormativoComando(
            comandoId,
            "TOPE_ACTIVOS",
            45_000_000L,
            "USD_CENTAVOS",
            new DateOnly(2026, 12, 1),
            Guid.Parse(ArticuloTopeActivosId));

        var primero = await servicio.VersionarParametro(comando, ct);
        var segundo = await servicio.VersionarParametro(comando, ct);

        Assert.True(primero.Exito, primero.Error?.Mensaje);
        Assert.True(segundo.Exito, segundo.Error?.Mensaje);
        Assert.Equal(primero.Datos!.ParametroId, segundo.Datos!.ParametroId);
        Assert.Equal(45_000_000L, segundo.Datos.Valor);

        var conflicto = await servicio.VersionarParametro(comando with { Valor = 48_000_000L }, ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_parametro_normativo WHERE codigo = 'TOPE_ACTIVOS';"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-7")]
    [Trait("Criterio", "SCRUM-63/CA-8")]
    [Trait("Criterio", "SCRUM-63/CA-6")]
    public async Task Feriados_RegistrarCorregirYDarDeBaja_EncadenaBitacoraYNoAlteraSuplenciasRegistradas()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();
        var servicio = CrearServicio();

        // Sembrar una suplencia ya registrada para verificar (inmutabilidad frente a cambios posteriores del calendario).
        var suplenciaId = Guid.CreateVersion7().ToString("D");
        SesionDePrueba = actor.SesionId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO aud_suplencia_rol (
                    suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                    desde, hasta, motivo, estado, registrado_por
                ) VALUES (
                    @suplenciaId, @usuarioId, @rolRep, '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd',
                    '2026-12-01', '2026-12-10', 'Vacaciones del titular', 'VIGENTE', @usuarioId
                );
                """,
                new
                {
                    usuarioId = actor.UsuarioId.ToString("D"),
                    rolRep = RolRepresentanteId,
                    suplenciaId,
                });
        }

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var registro = await servicio.RegistrarFeriado(new RegistrarFeriadoComando(
            Guid.CreateVersion7(),
            new DateOnly(2026, 12, 6),
            "Fundación de Quito",
            "LOCAL",
            new DateOnly(2026, 11, 26)), ct);

        Assert.True(registro.Exito, registro.Error?.Mensaje);
        var feriadoId = registro.Datos!.FeriadoId;

        var correccion = await servicio.CorregirFeriado(new CorregirFeriadoComando(
            Guid.CreateVersion7(),
            feriadoId,
            new DateOnly(2026, 12, 4),
            "Fundación de Quito (trasladado)",
            "LOCAL",
            new DateOnly(2026, 11, 27)), ct);

        Assert.True(correccion.Exito, correccion.Error?.Mensaje);
        Assert.Equal(feriadoId, correccion.Datos!.FeriadoAnteriorCerradoId);

        var baja = await servicio.DarDeBajaFeriado(new DarDeBajaFeriadoComando(
            Guid.CreateVersion7(),
            correccion.Datos.FeriadoId,
            new DateOnly(2026, 11, 30)), ct);

        Assert.True(baja.Exito, baja.Error?.Mensaje);
        Assert.Equal(new DateOnly(2026, 11, 30), baja.Datos!.VigenteHasta);

        using var verificacion = AbrirConexion();
        Assert.Equal("2026-11-26", verificacion.ExecuteScalar<string>(
            "SELECT vigente_hasta FROM reg_feriado WHERE feriado_id = @id;", new { id = feriadoId.ToString("D") }));
        Assert.Equal("2026-11-30", verificacion.ExecuteScalar<string>(
            "SELECT vigente_hasta FROM reg_feriado WHERE feriado_id = @id;", new { id = correccion.Datos.FeriadoId.ToString("D") }));

        // La suplencia ya registrada conserva intactas sus fechas '2026-12-01'..'2026-12-10'.
        var suplencia = verificacion.QuerySingle<(string Desde, string Hasta)>(
            "SELECT desde AS Desde, hasta AS Hasta FROM aud_suplencia_rol WHERE suplencia_rol_id = @id;",
            new { id = suplenciaId });
        Assert.Equal("2026-12-01", suplencia.Desde);
        Assert.Equal("2026-12-10", suplencia.Hasta);

        // El cambio sí rige para consultas futuras del calendario (el feriado dado de baja no figura en diciembre).
        var uow = new UnidadDeTrabajo(CrearFabrica(), new TraductorErrores(), TimeProvider.System);
        await using var tx = await uow.Iniciar(ct);
        var vigentesDiciembre = await new SuplenciaRolRepositorio().ListarFeriadosVigentes(
            tx, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), ct);
        await tx.Deshacer(ct);
        Assert.DoesNotContain(new DateOnly(2026, 12, 4), vigentesDiciembre);
        Assert.Contains(new DateOnly(2026, 12, 25), vigentesDiciembre);

        Assert.True(verificacion.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_feriado';") >= 3);
        Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-9")]
    public async Task ConsultarCalendarioFeriados_DesdePrimeroDeDiciembreSinFeriadosDelAnioSiguiente_EmiteAvisoNoBloqueante()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();

        // La semilla trae 2026 y 2027, sin feriados para 2028.
        var relojDiciembre2027 = new FakeTimeProvider(new DateTimeOffset(2027, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicio(relojDiciembre2027);

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);

        var noviembre = await servicio.ConsultarCalendarioFeriados(
            anio: 2027,
            soloVigentes: true,
            fechaReferencia: new DateOnly(2027, 11, 30),
            ct: ct);
        Assert.True(noviembre.Exito);
        Assert.False(noviembre.Datos!.RequiereAvisoAnioSiguiente);
        Assert.Null(noviembre.Datos.MensajeAvisoAnioSiguiente);

        var diciembre = await servicio.ConsultarCalendarioFeriados(
            anio: 2027,
            soloVigentes: true,
            fechaReferencia: new DateOnly(2027, 12, 1),
            ct: ct);
        Assert.True(diciembre.Exito);
        Assert.True(diciembre.Datos!.RequiereAvisoAnioSiguiente);
        Assert.Contains("2028", diciembre.Datos.MensajeAvisoAnioSiguiente, StringComparison.Ordinal);

        // El aviso NO bloquea operaciones posteriores:
        var alta = await servicio.RegistrarFeriado(new RegistrarFeriadoComando(
            Guid.CreateVersion7(),
            new DateOnly(2028, 1, 1),
            "Año Nuevo 2028",
            "NACIONAL",
            new DateOnly(2028, 1, 1)), ct);
        Assert.True(alta.Exito, alta.Error?.Mensaje);

        var trasRegistro = await servicio.ConsultarCalendarioFeriados(
            anio: 2028,
            soloVigentes: true,
            fechaReferencia: new DateOnly(2027, 12, 1),
            ct: ct);
        Assert.True(trasRegistro.Exito);
        Assert.False(trasRegistro.Datos!.RequiereAvisoAnioSiguiente);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    [Trait("Criterio", "SCRUM-63/CA-9")]
    public async Task ModuloNormasYParametros_ExponeGrpcVersionarYCalendarioSinRomperFrontera()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor();

        var servicios = new ServiceCollection();
        var configuracion = new ConfigurationBuilder().Build();
        servicios.AddSingleton<TimeProvider>(TimeProvider.System);
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddSingleton(CrearFabrica());
        servicios.AddScoped<ConsultaSql>();
        servicios.AddScoped<IUnidadDeTrabajo>(sp => new UnidadDeTrabajo(
            sp.GetRequiredService<FabricaConexiones>(),
            sp.GetRequiredService<ITraductorErrores>(),
            sp.GetRequiredService<TimeProvider>()));
        servicios.AddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.AddScoped<SICAFIN.Aplicacion.Puertos.ControlAcceso.ISesionUsuarioRepositorio, SesionUsuarioRepositorio>();
        new ModuloNormasYParametros().RegistrarServicios(servicios, configuracion);
        servicios.AddScoped<NormasYParametrosGrpc>();

        using var proveedor = servicios.BuildServiceProvider();
        using var scope = proveedor.CreateScope();
        var grpc = scope.ServiceProvider.GetRequiredService<NormasYParametrosGrpc>();

        using var sesion = Establecer(actor, ServicioVersionarParametroNormativo.RolPermitido);
        var solicitud = CrearContrato(
            "Regulacion.VersionarParametroNormativoSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("codigo", "TOPE_ACTIVOS"),
            ("valor", 42_000_000L),
            ("unidad", "USD_CENTAVOS"),
            ("vigente_desde", "2026-12-01"),
            ("articulo_id", ArticuloTopeActivosId));

        var metodoVersionar = typeof(NormasYParametrosGrpc).GetMethod("VersionarParametroNormativo")!;
        var respuesta = await (dynamic)metodoVersionar.Invoke(grpc, [solicitud, new ContextoGrpc(ct)])!;
        var mensajeRespuesta = (IMessage)respuesta;

        Assert.True(LeerCampo<bool>(mensajeRespuesta, "exito"));
        var parametroDatos = LeerCampo<IMessage>(mensajeRespuesta, "parametro");
        Assert.Equal(42_000_000L, LeerCampo<long>(parametroDatos, "valor"));

        var consultaSol = CrearContrato(
            "Regulacion.ConsultarCalendarioFeriadosSolicitud",
            ("solo_vigentes", true),
            ("fecha_referencia", "2027-12-01"));
        var metodoCalendario = typeof(NormasYParametrosGrpc).GetMethod("ConsultarCalendarioFeriados")!;
        var respuestaCal = await (dynamic)metodoCalendario.Invoke(grpc, [consultaSol, new ContextoGrpc(ct)])!;
        Assert.True(LeerCampo<bool>((IMessage)respuestaCal, "requiere_aviso_anio_siguiente"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public async Task VersionarParametro_SinRolOPermiso_RechazaConESegPermisoDenegado()
    {
        var ct = TestContext.Current.CancellationToken;
        var actorSinPermiso = PrepararActor(conPermiso: false);
        var servicio = CrearServicio();

        using var sesion = Establecer(actorSinPermiso, ServicioVersionarParametroNormativo.RolPermitido);
        var respuesta = await servicio.VersionarParametro(new VersionarParametroNormativoComando(
            Guid.CreateVersion7(),
            "TOPE_ACTIVOS",
            45_000_000L,
            "USD_CENTAVOS",
            new DateOnly(2026, 12, 1),
            Guid.Parse(ArticuloTopeActivosId)), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", respuesta.Error.Codigo);

        var actorOtroRolSinPermiso = PrepararActor(conPermiso: false, rolId: RolSecretarioId);
        using var sesionOtro = Establecer(actorOtroRolSinPermiso, "SECRETARIO");
        var rechazoRol = await servicio.VersionarParametro(new VersionarParametroNormativoComando(
            Guid.CreateVersion7(),
            "TOPE_ACTIVOS",
            45_000_000L,
            "USD_CENTAVOS",
            new DateOnly(2026, 12, 1),
            Guid.Parse(ArticuloTopeActivosId)), ct);

        Assert.True(rechazoRol.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoRol.Error.Codigo);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        var arranque = fabrica.VerificarArranque();
        Assert.NotEqual(EstadoArranque.Fallido, arranque.Estado);
        return fabrica;
    }

    private ParametrosVigentes CrearParametrosVigentes()
    {
        var fabrica = CrearFabrica();
        return new ParametrosVigentes(new ConsultaSql(fabrica));
    }

    private ServicioVersionarParametroNormativo CrearServicio(TimeProvider? reloj = null)
    {
        var fabrica = CrearFabrica();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var tiempo = reloj ?? TimeProvider.System;
        var uow = new UnidadDeTrabajo(fabrica, traductor, tiempo);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioVersionarParametroNormativo(
            ejecutor,
            uow,
            new ParametroNormativoRepositorio(consultas),
            new SegmentoCreditoRepositorio(consultas),
            new MedidaAlivioRepositorio(consultas),
            new RequisitoCargoRepositorio(consultas),
            new FeriadoRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            traductor,
            new SesionActual(),
            tiempo);
    }

    private Guid CrearArticuloEnNorma(
        string normaId,
        string numero,
        string estadoVigencia = "VIGENTE",
        string? fechaDerogacion = null)
    {
        var articuloId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO reg_articulo_norma (
                articulo_id, norma_id, numero, texto_resumen, estado_vigencia, fecha_derogacion, norma_derogatoria_id, ambito
            ) VALUES (
                @articuloId, @normaId, @numero, 'Artículo de prueba normativa', @estado, @fechaDerogacion, NULL, 'EXPRESO_CAJAS'
            );
            """,
            new
            {
                articuloId = articuloId.ToString("D"),
                normaId,
                numero,
                estado = estadoVigencia,
                fechaDerogacion,
            });
        return articuloId;
    }

    private ActorPrueba PrepararActor(bool conPermiso = true, string rolId = RolRepresentanteId)
    {
        SesionDePrueba ??= SesionInstalacionId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var cedula = Random.Shared.NextInt64(1700000000, 1799999999).ToString(CultureInfo.InvariantCulture);
        var nombreUsuario = $"rep.normas.{personaId:N}";

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Representante', 'Normativo',
                '1988-05-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA D12.5', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                instante = Instante,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (conPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new
                {
                    rolId,
                    permiso = ServicioVersionarParametroNormativo.PermisoVersionarParametroNormativo,
                },
                tx);
        }
        else
        {
            cn.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'd12.versionar_parametro.revocado_prueba' WHERE rol_id = @rolId AND permiso = @permiso;",
                new
                {
                    rolId,
                    permiso = ServicioVersionarParametroNormativo.PermisoVersionarParametroNormativo,
                },
                tx);
        }

        tx.Commit();
        return new ActorPrueba(usuarioId, sesionId, nombreUsuario);
    }

    private static void VerificarTrigger(
        SqliteConnection cn,
        TraductorErrores traductor,
        string codigoEsperado,
        string sql,
        object parametros)
    {
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(sql, parametros));
        var error = traductor.Traducir(ex);

        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal(codigoEsperado, error.Codigo);
        Assert.DoesNotContain("SQLite", error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RAISE", error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("trg_", error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private static IDisposable Establecer(ActorPrueba actor, string rol) =>
        SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, [rol]);

    private static IMessage CrearContrato(string tipoRelativo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in valores)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private sealed class ContextoGrpc(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.regulacion.v1.ServicioNormasYParametros/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId, string NombreUsuario);
}
