using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.D4;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D4;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-43")]
public sealed class ServicioRegistrarSesionYResolucionesPruebas : BaseDePrueba
{
    private static readonly Guid IdRolActas = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdPoliticaContableDigital = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly Guid IdPoliticaBitacoraDigital = Guid.Parse("01920000-0000-7000-8000-0000000000b1");
    private static readonly Guid IdUsuarioTecnico = Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1");

    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaBase = new(2026, 11, 26);

    public ServicioRegistrarSesionYResolucionesPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task RegistrarSesionYAdoptarResolucion_ConQuorum_ArchivaActaYRegistraResolucion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var asistentesDirectivo = escenario.DignatariosDirectivoIds.Take(6).ToArray();
        var sesion = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(-1),
                AhoraBaseUtc,
                SociosHabilitados: 9,
                Presentes: 6,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: asistentesDirectivo),
            ct);

        Assert.True(sesion.EsExito, sesion.EsFallo ? sesion.Error.Mensaje : string.Empty);
        Assert.True(sesion.Valor.Quorum);
        Assert.Equal("PADRON_DIGNATARIOS_ORGANO", sesion.Valor.FuentePadron);
        Assert.Equal(
            asistentesDirectivo.OrderBy(static id => id.ToString("D"), StringComparer.Ordinal).ToArray(),
            sesion.Valor.AsistentesHabilitadosIds);

        var bytesActa = "PDF_ACTA_FIRMADA_DIRECTIVA_001"u8.ToArray();
        var huellaEsperada = Convert.ToHexStringLower(SHA256.HashData(bytesActa));

        var resolucion = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-DIR-2026-001",
                "REGLAMENTO",
                "Se aprueba el reglamento operativo de sesiones del directorio.",
                VotosFavor: 5,
                VotosContra: 1,
                Abstenciones: 0,
                VotoSecreto: false,
                new ActaResolucionEntrada(
                    "acta-dir-001.pdf",
                    "INTERNA",
                    bytesActa,
                    IdPoliticaContableDigital,
                    huellaEsperada,
                    bytesActa.LongLength),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);

        Assert.True(resolucion.EsExito, resolucion.EsFallo ? resolucion.Error.Mensaje : string.Empty);
        Assert.Equal("RES-DIR-2026-001", resolucion.Valor.Numero);
        Assert.Equal(huellaEsperada, resolucion.Valor.HuellaActaSha256);

        var almacen = new AlmacenArchivoDigitalLocal(almacenDir);
        var leido = await almacen.Leer(resolucion.Valor.ArchivoId, ct);
        Assert.NotNull(leido);
        Assert.Equal(bytesActa, leido);

        Assert.Equal(1L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion WHERE sesion_id = @id;", new { id = sesion.Valor.SesionId.ToString("D") }));
        Assert.Equal(1L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_resolucion_organo WHERE resolucion_id = @id;", new { id = resolucion.Valor.ResolucionId.ToString("D") }));
        Assert.Equal(1L, setup.ExecuteScalar<long>("SELECT count(*) FROM cmp_archivo_digital WHERE archivo_id = @id AND tipo_documental = 'ACTA';", new { id = resolucion.Valor.ArchivoId.ToString("D") }));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public async Task RegistrarSesionSinQuorum_PersisteSesionYBloquearAdopcionDeResolucionesSinDejarHuerfanos()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "EXTRAORDINARIA",
                "VIRTUAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 4,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(4).ToArray()),
            ct);

        Assert.True(sesion.EsExito);
        Assert.False(sesion.Valor.Quorum);

        var rechazo = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-SIN-QUORUM",
                "OTRA",
                "Intento de resolución sin quórum.",
                4,
                0,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-sin-quorum.pdf",
                    "INTERNA",
                    "Acta de constatación sin quórum"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);

        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-GOB-SIN-QUORUM", rechazo.Error.Codigo);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_resolucion_organo;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM cmp_archivo_digital;"));
        Assert.True(!Directory.Exists(almacenDir) || Directory.GetFiles(almacenDir).Length == 0);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    public async Task AdoptarResolucion_CrearConceptoCargo_CreaConceptoYRechazaRetroactivoOSolapado()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 10,
                Presentes: 8,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(8).ToArray()),
            ct);

        Assert.True(sesion.EsExito, sesion.EsFallo ? sesion.Error.Mensaje : string.Empty);
        Assert.Equal("PADRON_SOCIOS_ACTIVOS", sesion.Valor.FuentePadron);

        var resolucion = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-ASAM-001",
                "REGLAMENTO",
                "Aprueba cuota extraordinaria de mantenimiento anual.",
                7,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-asamblea-001.pdf",
                    "CONFIDENCIAL",
                    "Acta certificada de asamblea"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                new DatosConceptoCargoEntrada(
                    "cuota_mant_2026",
                    "FIJO",
                    Valor: 2500,
                    VigenteDesde: FechaOperativaBase,
                    VigenteHasta: FechaOperativaBase.AddYears(1))),
            ct);

        Assert.True(resolucion.EsExito, resolucion.EsFallo ? resolucion.Error.Mensaje : string.Empty);
        Assert.NotNull(resolucion.Valor.ConceptoCargoId);

        var conceptoCodigo = setup.ExecuteScalar<string>(
            "SELECT codigo FROM per_concepto_cargo WHERE concepto_id = @id;",
            new { id = resolucion.Valor.ConceptoCargoId!.Value.ToString("D") });
        Assert.Equal("CUOTA_MANT_2026", conceptoCodigo);

        var archivosAntesFallo = Directory.GetFiles(almacenDir).Length;

        var retroactivo = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-ASAM-002",
                "REGLAMENTO",
                "Intento con fecha retroactiva.",
                7,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-retroactiva.pdf",
                    "INTERNA",
                    "Acta retroactiva"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                new DatosConceptoCargoEntrada(
                    "CUOTA_RETRO",
                    "FIJO",
                    500,
                    VigenteDesde: FechaOperativaBase.AddDays(-1))),
            ct);

        Assert.True(retroactivo.EsFallo);
        Assert.Equal("E-GOB-VIGENCIA-RETROACTIVA", retroactivo.Error.Codigo);

        var solapado = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-ASAM-003",
                "REGLAMENTO",
                "Intento con código solapado.",
                7,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-solapada.pdf",
                    "INTERNA",
                    "Acta solapada"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                new DatosConceptoCargoEntrada(
                    "CUOTA_MANT_2026",
                    "PORCENTAJE",
                    50_000,
                    VigenteDesde: FechaOperativaBase.AddDays(10))),
            ct);

        Assert.True(solapado.EsFallo);
        Assert.Equal("E-GOB-CONCEPTO-SOLAPADO", solapado.Error.Codigo);
        Assert.Equal(archivosAntesFallo, Directory.GetFiles(almacenDir).Length);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task AdoptarResolucion_CondonarCargoSocio_AplicaES20YRechazaCargoPagadoOCondonado()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (cargoPendienteId, cargoPagadoId) = SembrarCargosDePrueba(setup, escenario.UsuarioActasId, escenario.SesionActasId);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "EXTRAORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 6,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct);
        Assert.True(sesion.EsExito, sesion.EsFallo ? sesion.Error.Mensaje : string.Empty);

        var bytesActa = "Acta de condonación aprobada"u8.ToArray();
        var comandoCondonacion = new AdoptarResolucionComando(
            Guid.CreateVersion7(),
            sesion.Valor.SesionId,
            "RES-DIR-COND-01",
            "OTRA",
            "Condona multa por calamidad doméstica acreditada.",
            5,
            1,
            0,
            false,
            new ActaResolucionEntrada(
                "acta-condonacion-01.pdf",
                "CONFIDENCIAL",
                bytesActa,
                IdPoliticaContableDigital),
            "MAYORIA_SIMPLE",
            "ORDINARIA",
            TipoEfectoMonetarioResolucion.CondonarCargoSocio,
            CargoSocioId: cargoPendienteId);

        var condonacion = await servicio.AdoptarResolucion(comandoCondonacion, ct);
        Assert.True(condonacion.EsExito, condonacion.EsFallo ? condonacion.Error.Mensaje : string.Empty);
        Assert.Equal(cargoPendienteId, condonacion.Valor.CargoSocioCondonadoId);
        Assert.Equal("CONDONADO", setup.ExecuteScalar<string>(
            "SELECT estado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = cargoPendienteId.ToString("D") }));

        var reintentoIdempotente = await servicio.AdoptarResolucion(comandoCondonacion, ct);
        Assert.True(reintentoIdempotente.EsExito);
        Assert.Equal(condonacion.Valor.ResolucionId, reintentoIdempotente.Valor.ResolucionId);
        Assert.Equal(condonacion.Valor.ArchivoId, reintentoIdempotente.Valor.ArchivoId);

        var conflictoActa = await servicio.AdoptarResolucion(
            comandoCondonacion with
            {
                Acta = comandoCondonacion.Acta with { Contenido = "Otro documento diferente"u8.ToArray() },
            },
            ct);
        Assert.True(conflictoActa.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoActa.Error.Codigo);

        var yaCondonado = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-DIR-COND-02",
                "OTRA",
                "Segundo intento sobre el mismo cargo.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-condonacion-02.pdf",
                    "CONFIDENCIAL",
                    "Acta 2"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CondonarCargoSocio,
                CargoSocioId: cargoPendienteId),
            ct);
        Assert.True(yaCondonado.EsFallo);
        Assert.Equal("E-GOB-CARGO-YA-CONDONADO", yaCondonado.Error.Codigo);

        var cargoPagado = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.Valor.SesionId,
                "RES-DIR-COND-03",
                "OTRA",
                "Intento sobre cargo ya pagado.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-condonacion-03.pdf",
                    "CONFIDENCIAL",
                    "Acta 3"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CondonarCargoSocio,
                CargoSocioId: cargoPagadoId),
            ct);
        Assert.True(cargoPagado.EsFallo);
        Assert.Equal("E-GOB-CARGO-YA-PAGADO", cargoPagado.Error.Codigo);

        Assert.Single(Directory.GetFiles(almacenDir));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task AutorizacionFailClosed_RechazaSinSesionUsuarioInactivoAuditorYRolSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        var cmdBase = new RegistrarSesionComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            "ORDINARIA",
            "PRESENCIAL",
            AhoraBaseUtc,
            null,
            9,
            6,
            1,
            escenario.DignatariosDirectivoIds.Take(6).ToArray());

        Assert.Equal("E-SEG-SESION", (await servicio.RegistrarSesion(cmdBase, ct)).Error.Codigo);

        using (SesionActual.Establecer(escenario.UsuarioAuditorId, "auditor.gobierno", escenario.SesionAuditorId, ["AUDITOR"]))
        {
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", (await servicio.RegistrarSesion(cmdBase, ct)).Error.Codigo);
        }

        using (SesionActual.Establecer(escenario.UsuarioCajeroId, "cajero.gobierno", escenario.SesionCajeroId, ["CAJERO"]))
        {
            Assert.Equal("E-SEG-PERMISO", (await servicio.RegistrarSesion(cmdBase, ct)).Error.Codigo);
        }

        using (SesionActual.Establecer(escenario.UsuarioBloqueadoId, "bloqueado.gobierno", escenario.SesionBloqueadoId, ["SECRETARIO"]))
        {
            Assert.Equal("E-SEG-SESION", (await servicio.RegistrarSesion(cmdBase, ct)).Error.Codigo);
        }

        setup.Execute(
            "UPDATE aud_usuario_rol SET hasta = '2026-11-25' WHERE usuario_id = @usuario AND rol_id = @rol;",
            new { usuario = escenario.UsuarioActasId.ToString("D"), rol = IdRolActas.ToString("D") });

        using (SesionActual.Establecer(escenario.UsuarioActasId, "usuario.actas", escenario.SesionActasId, ["SECRETARIO"]))
        {
            Assert.Equal("E-SEG-PERMISO", (await servicio.RegistrarSesion(cmdBase, ct)).Error.Codigo);
        }

        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public async Task RegistrarSesion_IdempotenciaConflictoRepresentantesYBloqueoInformativa()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var organoRepresentantesId = Guid.CreateVersion7();
        setup.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@id, 'GOBIERNO', 0, 'REPRESENTANTES');
            """,
            new { id = organoRepresentantesId.ToString("D") });
        SembrarDignatarios(setup, organoRepresentantesId, escenario.SociosActivosIds, cargo: "REPRESENTANTE_ASAMBLEA");

        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var asistentesSeis = escenario.DignatariosDirectivoIds.Take(6).ToArray();
        var comandoSesion = new RegistrarSesionComando(
            Guid.CreateVersion7(),
            escenario.OrganoDirectivoId,
            "ORDINARIA",
            "PRESENCIAL",
            AhoraBaseUtc,
            AhoraBaseUtc.AddHours(1),
            SociosHabilitados: 9,
            Presentes: 6,
            ConvocatoriaNumero: 1,
            AsistentesHabilitadosIds: asistentesSeis);

        var primera = await servicio.RegistrarSesion(comandoSesion, ct);
        Assert.True(primera.EsExito, primera.EsFallo ? primera.Error.Mensaje : string.Empty);

        var reintento = await servicio.RegistrarSesion(
            comandoSesion with { AsistentesHabilitadosIds = asistentesSeis.Reverse().ToArray() },
            ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(primera.Valor.SesionId, reintento.Valor.SesionId);
        Assert.Equal(1L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion;"));

        var conflictoAsistentes = await servicio.RegistrarSesion(
            comandoSesion with { AsistentesHabilitadosIds = escenario.DignatariosDirectivoIds.Skip(1).Take(6).ToArray() },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoAsistentes.Error.Codigo);

        var conflictoPresentes = await servicio.RegistrarSesion(
            comandoSesion with
            {
                Presentes = 7,
                AsistentesHabilitadosIds = escenario.DignatariosDirectivoIds.Take(7).ToArray(),
            },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoPresentes.Error.Codigo);

        var conflictoClase = await servicio.RegistrarSesion(
            comandoSesion with { Clase = "EXTRAORDINARIA" },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoClase.Error.Codigo);

        var segundaSinQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepresentantesId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(2),
                null,
                SociosHabilitados: 10,
                Presentes: 5,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(5).ToArray()),
            ct);
        Assert.True(segundaSinQuorum.EsExito, segundaSinQuorum.EsFallo ? segundaSinQuorum.Error.Mensaje : string.Empty);
        Assert.False(segundaSinQuorum.Valor.Quorum);
        Assert.Equal("PADRON_REPRESENTANTES_ASAMBLEA", segundaSinQuorum.Valor.FuentePadron);

        var segundaConQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepresentantesId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(3),
                null,
                SociosHabilitados: 10,
                Presentes: 6,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(6).ToArray()),
            ct);
        Assert.True(segundaConQuorum.EsExito);
        Assert.True(segundaConQuorum.Valor.Quorum);

        var sesionInformativa = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepresentantesId,
                "INFORMATIVA",
                "VIRTUAL",
                AhoraBaseUtc.AddHours(4),
                null,
                SociosHabilitados: 10,
                Presentes: 8,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(8).ToArray()),
            ct);
        Assert.True(sesionInformativa.EsExito);
        Assert.True(sesionInformativa.Valor.Quorum);

        var rechazoInformativa = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionInformativa.Valor.SesionId,
                "RES-INF-GRPC-01",
                "OTRA",
                "Intento de resolución en sesión informativa.",
                8,
                0,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-informativa.pdf",
                    "INTERNA",
                    "Acta de sesión informativa"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-GOB-SESION-INFORMATIVA", rechazoInformativa.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task AdoptarResolucion_ConflictoIdempotenciaCuandoCambianMetadatosDeActaConMismosBytes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                9,
                6,
                1,
                escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct)).Valor;

        var bytesActa = "Contenido idempotente de acta firmada"u8.ToArray();
        var conservarHasta = new DateOnly(2040, 12, 31);
        var comando = new AdoptarResolucionComando(
            Guid.CreateVersion7(),
            sesion.SesionId,
            "RES-IDEMP-01",
            "REGLAMENTO",
            "Resolución para validar idempotencia de metadatos.",
            6,
            0,
            0,
            false,
            new ActaResolucionEntrada(
                "acta-original.pdf",
                "INTERNA",
                bytesActa,
                IdPoliticaContableDigital,
                ConservarHasta: conservarHasta),
            "MAYORIA_SIMPLE",
            "ORDINARIA");

        var adoptada = await servicio.AdoptarResolucion(comando, ct);
        Assert.True(adoptada.EsExito, adoptada.EsFallo ? adoptada.Error.Mensaje : string.Empty);

        var reintento = await servicio.AdoptarResolucion(comando, ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(adoptada.Valor.ResolucionId, reintento.Valor.ResolucionId);
        Assert.Equal(adoptada.Valor.ArchivoId, reintento.Valor.ArchivoId);

        var cambioNombre = await servicio.AdoptarResolucion(
            comando with { Acta = comando.Acta with { NombreArchivo = "acta-renombrada.pdf" } },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", cambioNombre.Error.Codigo);

        var cambioClasificacion = await servicio.AdoptarResolucion(
            comando with { Acta = comando.Acta with { Clasificacion = "CONFIDENCIAL" } },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", cambioClasificacion.Error.Codigo);

        var cambioPolitica = await servicio.AdoptarResolucion(
            comando with { Acta = comando.Acta with { PoliticaRetencionId = IdPoliticaBitacoraDigital } },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", cambioPolitica.Error.Codigo);

        var cambioConservar = await servicio.AdoptarResolucion(
            comando with { Acta = comando.Acta with { ConservarHasta = new DateOnly(2041, 12, 31) } },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", cambioConservar.Error.Codigo);

        var cambioConservarNulo = await servicio.AdoptarResolucion(
            comando with { Acta = comando.Acta with { ConservarHasta = null } },
            ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", cambioConservarNulo.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task ValidacionesAutorizacionYPolitica_RechazaUsuarioConFechaBajaYPoliticaInexistente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                9,
                6,
                1,
                escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct)).Valor;

        var bytesActa = "Acta para prueba de política y tamaño"u8.ToArray();
        var politicaInexistente = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-POL-01",
                "OTRA",
                "Política inexistente.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-pol.pdf",
                    "INTERNA",
                    bytesActa,
                    Guid.CreateVersion7()),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-CMP-POLITICA-NO-ENCONTRADA", politicaInexistente.Error.Codigo);

        var tamanoCero = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-TAM-01",
                "OTRA",
                "Tamaño declarado cero.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-tam-cero.pdf",
                    "INTERNA",
                    bytesActa,
                    IdPoliticaContableDigital,
                    TamanoBytesDeclarado: 0),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", tamanoCero.Error.Codigo);

        setup.Execute(
            "UPDATE aud_usuario SET fecha_baja = '2026-11-26' WHERE usuario_id = @id;",
            new { id = escenario.UsuarioActasId.ToString("D") });

        var rechazoSesionPorBaja = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                9,
                6,
                1,
                escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct);
        Assert.Equal("E-SEG-SESION", rechazoSesionPorBaja.Error.Codigo);

        var rechazoResolucionPorBaja = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-BAJA-01",
                "OTRA",
                "Usuario con fecha de baja.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-baja.pdf",
                    "INTERNA",
                    bytesActa,
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-SEG-SESION", rechazoResolucionPorBaja.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task AdoptarResolucion_LimpiaArchivoHuerfanoCuandoFallaDespuesDeGuardarEnAlmacen()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (cargoPendienteId, _) = SembrarCargosDePrueba(setup, escenario.UsuarioActasId, escenario.SesionActasId);

        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var almacenDir = Path.Combine(CarpetaTemporal, "archivos_huerfanos_d4");
        var almacen = new AlmacenArchivoDigitalLocal(almacenDir);

        var servicioConcurrencia = new ServicioRegistrarSesionYResoluciones(
            udt,
            new SesionActual(),
            new SesionRepositorio(),
            new ConceptoCargoRepositorio(),
            new CargoSocioConcurrenciaFalsaRepositorio(new CargoSocioRepositorio()),
            new ArchivoDigitalRepositorio(),
            almacen,
            traductor,
            reloj);

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = (await servicioConcurrencia.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "EXTRAORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                9,
                6,
                1,
                escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct)).Valor;

        var falloConcurrencia = await servicioConcurrencia.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-HUERF-01",
                "OTRA",
                "Fallo simulado de concurrencia tras guardar archivo en disco.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-huerfana-01.pdf",
                    "INTERNA",
                    "Bytes que deben eliminarse tras rollback"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CondonarCargoSocio,
                CargoSocioId: cargoPendienteId),
            ct);

        Assert.True(falloConcurrencia.EsFallo);
        Assert.Equal("E-GOB-CARGO-CONCURRENCIA", falloConcurrencia.Error.Codigo);
        Assert.Empty(Directory.GetFiles(almacenDir));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_resolucion_organo;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM cmp_archivo_digital;"));

        var servicioFalloSql = new ServicioRegistrarSesionYResoluciones(
            udt,
            new SesionActual(),
            new SesionRepositorio(),
            new ConceptoCargoFalloSqlRepositorio(new ConceptoCargoRepositorio()),
            new CargoSocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            traductor,
            reloj);

        var falloSql = await servicioFalloSql.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-HUERF-02",
                "REGLAMENTO",
                "Fallo SQL posterior a guardar archivo en disco.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-huerfana-02.pdf",
                    "INTERNA",
                    "Bytes que deben eliminarse tras SqliteException"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                new DatosConceptoCargoEntrada("CUOTA_FALLO_SQL", "FIJO", 1500, FechaOperativaBase)),
            ct);

        Assert.True(falloSql.EsFallo);
        Assert.Empty(Directory.GetFiles(almacenDir));

        var servicioFalloSqlYLimpiezaIo = new ServicioRegistrarSesionYResoluciones(
            udt,
            new SesionActual(),
            new SesionRepositorio(),
            new ConceptoCargoFalloSqlRepositorio(new ConceptoCargoRepositorio()),
            new CargoSocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            new AlmacenFalloLimpiezaIo(almacen),
            traductor,
            reloj);

        var falloSqlConIoLimpieza = await servicioFalloSqlYLimpiezaIo.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-HUERF-03",
                "REGLAMENTO",
                "Fallo SQL con IOException al limpiar archivo huérfano.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-huerfana-03.pdf",
                    "INTERNA",
                    "Bytes con limpieza fallida"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                new DatosConceptoCargoEntrada("CUOTA_FALLO_IO", "FIJO", 1500, FechaOperativaBase)),
            ct);

        Assert.True(falloSqlConIoLimpieza.EsFallo);
        Assert.Equal(TipoError.Tecnico, falloSqlConIoLimpieza.Error.Tipo);
        Assert.Single(Directory.GetFiles(almacenDir));
        foreach (var archivoRestante in Directory.GetFiles(almacenDir))
        {
            File.Delete(archivoRestante);
        }

        var archivoPrevioId = Guid.CreateVersion7();
        var servicioConfirmarConArchivoDistinto = new ServicioRegistrarSesionYResoluciones(
            new UnidadDeTrabajoConfirmarIdempotenteFalsa(udt, archivoPrevioId),
            new SesionActual(),
            new SesionRepositorio(),
            new ConceptoCargoRepositorio(),
            new CargoSocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            traductor,
            reloj);

        var confirmacionOtroArchivo = await servicioConfirmarConArchivoDistinto.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-HUERF-04",
                "OTRA",
                "Confirmación concurrente que devuelve otro archivo previo.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-huerfana-04.pdf",
                    "INTERNA",
                    "Bytes que deben eliminarse tras Confirmar idempotente"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);

        Assert.True(confirmacionOtroArchivo.EsExito);
        Assert.Equal(archivoPrevioId, confirmacionOtroArchivo.Valor.ArchivoId);
        Assert.Empty(Directory.GetFiles(almacenDir));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_resolucion_organo;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM cmp_archivo_digital;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    public async Task AdoptarResolucion_IdempotenciaConceptoSinVigenteDesde_MantieneExitoTrasCambioFechaOperativaYRechazaVigenciaExplicitaDistinta()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 10,
                Presentes: 8,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(8).ToArray()),
            ct)).Valor;

        var comandoConcepto = new AdoptarResolucionComando(
            Guid.CreateVersion7(),
            sesion.SesionId,
            "RES-IDEMP-VIG-01",
            "TASAS",
            "Crea concepto de cargo con vigencia inicial tomada de la fecha operativa.",
            7,
            1,
            0,
            false,
            new ActaResolucionEntrada(
                "acta-idemp-vigencia.pdf",
                "INTERNA",
                "Acta idempotencia vigencia concepto"u8.ToArray(),
                IdPoliticaContableDigital),
            "MAYORIA_SIMPLE",
            "ORDINARIA",
            TipoEfectoMonetarioResolucion.CrearConceptoCargo,
            new DatosConceptoCargoEntrada(
                "CUOTA_OPERATIVA_DIA",
                "FIJO",
                Valor: 1800,
                VigenteDesde: null,
                VigenteHasta: new DateOnly(2027, 11, 26)));

        var original = await servicio.AdoptarResolucion(comandoConcepto, ct);
        Assert.True(original.EsExito, original.EsFallo ? original.Error.Mensaje : string.Empty);
        Assert.NotNull(original.Valor.ConceptoCargoId);
        Assert.Null(original.Valor.ConceptoVigenteDesdeSolicitado);
        Assert.Equal("2026-11-26", setup.ExecuteScalar<string>(
            "SELECT vigente_desde FROM per_concepto_cargo WHERE concepto_id = @id;",
            new { id = original.Valor.ConceptoCargoId!.Value.ToString("D") }));

        setup.Execute(
            """
            UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE estado = 'ABIERTA';
            UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z'
                WHERE estado = 'EN_CIERRE';
            INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
            VALUES (@id, '2026-11-27', 'ABIERTA', '2026-11-27T00:00:00.000Z', @actor);
            """,
            new { id = Guid.CreateVersion7().ToString("D"), actor = IdUsuarioTecnico.ToString("D") });

        var reintentoTrasAvance = await servicio.AdoptarResolucion(comandoConcepto, ct);
        Assert.True(reintentoTrasAvance.EsExito, reintentoTrasAvance.EsFallo ? reintentoTrasAvance.Error.Mensaje : string.Empty);
        Assert.Equal(original.Valor.ResolucionId, reintentoTrasAvance.Valor.ResolucionId);
        Assert.Equal(original.Valor.ConceptoCargoId, reintentoTrasAvance.Valor.ConceptoCargoId);
        Assert.Equal(original.Valor.ArchivoId, reintentoTrasAvance.Valor.ArchivoId);

        var reintentoVigenciaExplicitaNueva = await servicio.AdoptarResolucion(
            comandoConcepto with
            {
                ConceptoCargo = comandoConcepto.ConceptoCargo! with { VigenteDesde = new DateOnly(2026, 11, 27) },
            },
            ct);
        Assert.True(reintentoVigenciaExplicitaNueva.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", reintentoVigenciaExplicitaNueva.Error.Codigo);

        var reintentoVigenciaExplicitaAnterior = await servicio.AdoptarResolucion(
            comandoConcepto with
            {
                ConceptoCargo = comandoConcepto.ConceptoCargo! with { VigenteDesde = FechaOperativaBase },
            },
            ct);
        Assert.True(reintentoVigenciaExplicitaAnterior.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", reintentoVigenciaExplicitaAnterior.Error.Codigo);

        Assert.Equal(1L, setup.ExecuteScalar<long>("SELECT count(*) FROM per_concepto_cargo;"));
        Assert.Single(Directory.GetFiles(almacenDir));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task AdoptarResolucion_SesionInvalidaOAuditor_RechazaAntesDeHashearOCrearArtefacto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, almacenDir) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        SesionRegistrada sesion;
        using (SesionActual.Establecer(escenario.UsuarioActasId, "usuario.actas", escenario.SesionActasId, ["SECRETARIO"]))
        {
            sesion = (await servicio.RegistrarSesion(
                new RegistrarSesionComando(
                    Guid.CreateVersion7(),
                    escenario.OrganoDirectivoId,
                    "ORDINARIA",
                    "PRESENCIAL",
                    AhoraBaseUtc,
                    null,
                    9,
                    6,
                    1,
                    escenario.DignatariosDirectivoIds.Take(6).ToArray()),
                ct)).Valor;
        }

        var sesionSinActor = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.Empty,
                Guid.Empty,
                "CLASE_INVALIDA",
                "MODALIDAD_INVALIDA",
                AhoraBaseUtc,
                null,
                0,
                0,
                0),
            ct);
        Assert.Equal("E-SEG-SESION", sesionSinActor.Error.Codigo);

        var resolucionSinActor = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.Empty,
                Guid.Empty,
                string.Empty,
                "MATERIA_INVALIDA",
                string.Empty,
                0,
                0,
                0,
                false,
                null!,
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-SEG-SESION", resolucionSinActor.Error.Codigo);

        var bytesActa = "Acta enviada por usuario auditor"u8.ToArray();
        var huellaValida = Convert.ToHexStringLower(SHA256.HashData(bytesActa));

        using (SesionActual.Establecer(escenario.UsuarioAuditorId, "auditor.gobierno", escenario.SesionAuditorId, ["AUDITOR"]))
        {
            var rechazoPayloadValido = await servicio.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesion.SesionId,
                    "RES-AUD-01",
                    "OTRA",
                    "Intento de adopción por auditor con payload válido.",
                    4,
                    0,
                    0,
                    false,
                    new ActaResolucionEntrada(
                        "acta-auditor-valido.pdf",
                        "INTERNA",
                        bytesActa,
                        IdPoliticaContableDigital,
                        huellaValida,
                        bytesActa.LongLength),
                    "MAYORIA_SIMPLE",
                    "ORDINARIA"),
                ct);
            Assert.True(rechazoPayloadValido.EsFallo);
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", rechazoPayloadValido.Error.Codigo);

            var rechazoPayloadInvalido = await servicio.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    string.Empty,
                    "OTRA",
                    string.Empty,
                    0,
                    0,
                    0,
                    false,
                    new ActaResolucionEntrada(
                        "acta-auditor-invalido.pdf",
                        "INTERNA",
                        bytesActa,
                        Guid.CreateVersion7(),
                        new string('0', 64),
                        9999L),
                    "MAYORIA_SIMPLE",
                    "ORDINARIA"),
                ct);
            Assert.True(rechazoPayloadInvalido.EsFallo);
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", rechazoPayloadInvalido.Error.Codigo);
        }

        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_resolucion_organo;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM cmp_archivo_digital;"));
        Assert.True(!Directory.Exists(almacenDir) || Directory.GetFiles(almacenDir).Length == 0);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task DisparadoresSqlite_BloqueanBorradoInmutabilidadYSuplantacionActor()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (cargoPendienteId, _) = SembrarCargosDePrueba(setup, escenario.UsuarioActasId, escenario.SesionActasId);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        SesionRegistrada sesion;
        ResolucionAdoptada resConcepto;

        using (SesionActual.Establecer(escenario.UsuarioActasId, "usuario.actas", escenario.SesionActasId, ["SECRETARIO"]))
        {
            sesion = (await servicio.RegistrarSesion(
                new RegistrarSesionComando(
                    Guid.CreateVersion7(),
                    escenario.OrganoDirectivoId,
                    "ORDINARIA",
                    "PRESENCIAL",
                    AhoraBaseUtc,
                    null,
                    9,
                    6,
                    1,
                    escenario.DignatariosDirectivoIds.Take(6).ToArray()),
                ct)).Valor;

            resConcepto = (await servicio.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesion.SesionId,
                    "RES-TRG-01",
                    "TASAS",
                    "Concepto de prueba de inmutabilidad.",
                    6,
                    0,
                    0,
                    false,
                    new ActaResolucionEntrada(
                        "acta-trg-01.pdf",
                        "INTERNA",
                        "Contenido acta trigger"u8.ToArray(),
                        IdPoliticaContableDigital),
                    "MAYORIA_SIMPLE",
                    "ORDINARIA",
                    TipoEfectoMonetarioResolucion.CrearConceptoCargo,
                    new DatosConceptoCargoEntrada("TRG_CONCEPTO", "FIJO", 1200, FechaOperativaBase)),
                ct)).Valor;
        }

        SesionDePrueba = escenario.SesionActasId;
        using var cxTrigger = AbrirConexion();

        var exDelSesion = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("DELETE FROM gob_sesion WHERE sesion_id = @id;", new { id = sesion.SesionId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelSesion.Message, StringComparison.Ordinal);

        var exUpdSesion = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("UPDATE gob_sesion SET clase = 'EXTRAORDINARIA' WHERE sesion_id = @id;", new { id = sesion.SesionId.ToString("D") }));
        Assert.Contains("E-DAT-002", exUpdSesion.Message, StringComparison.Ordinal);

        var exDelResolucion = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("DELETE FROM gob_resolucion_organo WHERE resolucion_id = @id;", new { id = resConcepto.ResolucionId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelResolucion.Message, StringComparison.Ordinal);

        var exUpdResolucion = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("UPDATE gob_resolucion_organo SET texto = 'Alterado' WHERE resolucion_id = @id;", new { id = resConcepto.ResolucionId.ToString("D") }));
        Assert.Contains("E-DAT-002", exUpdResolucion.Message, StringComparison.Ordinal);

        var exDelArchivo = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("DELETE FROM cmp_archivo_digital WHERE archivo_id = @id;", new { id = resConcepto.ArchivoId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelArchivo.Message, StringComparison.Ordinal);

        var exActorSuplantado = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute(
                """
                INSERT INTO cmp_archivo_digital (
                    archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                    registrado_en, registrado_por, politica_retencion_id
                ) VALUES (
                    @id, 'suplantado.pdf', 'ACTA', 'INTERNA', @huella, 10, @fecha, @suplantado, @pol
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    huella = new string('c', 64),
                    fecha = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    suplantado = escenario.UsuarioAuditorId.ToString("D"),
                    pol = IdPoliticaContableDigital.ToString("D"),
                }));
        Assert.Contains("E-SEG-001", exActorSuplantado.Message, StringComparison.Ordinal);

        var exUpdConcepto = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("UPDATE per_concepto_cargo SET valor = 9999 WHERE concepto_id = @id;", new { id = resConcepto.ConceptoCargoId!.Value.ToString("D") }));
        Assert.Contains("E-DAT-003", exUpdConcepto.Message, StringComparison.Ordinal);

        var exDelCargo = Assert.Throws<SqliteException>(() =>
            cxTrigger.Execute("DELETE FROM per_cargo_socio WHERE cargo_socio_id = @id;", new { id = cargoPendienteId.ToString("D") }));
        Assert.Contains("E-DAT-001", exDelCargo.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-3")]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task GrpcKestrelTlsSpki_FlujoCompletoRegistrarSesionYAdoptarResolucion()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var ct = TestContext.Current.CancellationToken;
        var claveBd = "Clave!Gobierno#2026";
        var tokenActas = SesionActual.GenerarTokenOpaco();
        var rutaCifrada = CrearBaseCifradaConEscenarioGobierno("gobierno-tls.db", claveBd, tokenActas, out var escenario, out var cargoPendienteId);

        using var rsaCa = RSA.Create(2048);
        using var rsaSrv = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var certSrv = CrearCertificadoFirmadoPorCa(certCa, rsaSrv);

        var clavePfx = "Pfx!Gobierno#2026";
        var rutaPfx = Path.Combine(CarpetaTemporal, "servidor-d4.pfx");
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);
        var rutaAlmacen = Path.Combine(CarpetaTemporal, "archivos_grpc_d4");
        var huellaSpki = CanalServicio.CalcularHuellaSpki(certCa);

        await using var aplicacion = Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaCifrada}",
            $"--Datos:ClaveBase={claveBd}",
            "--Datos:Proteccion=Ninguna",
            $"--AlmacenArchivos:Directorio={rutaAlmacen}",
        ]);

        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>()
                .Addresses.Single();

            using var canalSinSesion = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = huellaSpki,
            });
            var clienteAnonimo = canalSinSesion.Cliente<ClientePruebaGobierno>();

            var asistentesSeisTexto = escenario.DignatariosDirectivoIds
                .Take(6)
                .Select(static id => id.ToString("D"))
                .ToArray();

            var reqSinSesion = CrearMensajeContrato("D4.RegistrarSesionSolicitud",
                ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                ("clase", 1),
                ("modalidad", 1),
                ("inicio_utc", AhoraBaseUtc.ToString("O", CultureInfo.InvariantCulture)),
                ("socios_habilitados", 9),
                ("presentes", 6),
                ("convocatoria_numero", 1),
                ("asistentes_habilitados_ids", asistentesSeisTexto));

            var exAnon = await Assert.ThrowsAsync<RpcException>(() =>
                clienteAnonimo.RegistrarSesionAsync(reqSinSesion, ct));
            Assert.Equal(StatusCode.Unauthenticated, exAnon.StatusCode);

            using var canalAutenticado = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = huellaSpki,
            });
            aplicacion.Services.GetRequiredService<ValidadorSesion>().RegistrarActividad(escenario.SesionActasId);
            canalAutenticado.EstablecerSesion(tokenActas);
            var cliente = canalAutenticado.Cliente<ClientePruebaGobierno>();

            var respSesion = await cliente.RegistrarSesionAsync(reqSinSesion, ct);
            Assert.True(LeerCampo<bool>(respSesion, "exito"), respSesion.ToString());
            var sesionMsg = LeerCampo<IMessage>(respSesion, "sesion");
            Assert.True(LeerCampo<bool>(sesionMsg, "quorum"));
            Assert.Equal("PADRON_DIGNATARIOS_ORGANO", LeerCampo<string>(sesionMsg, "fuente_padron"));
            var asistentesRespuesta = ((System.Collections.IList)LeerCampo<object>(sesionMsg, "asistentes_habilitados_ids"))
                .Cast<string>()
                .ToArray();
            Assert.Equal(
                asistentesSeisTexto.OrderBy(static id => id, StringComparer.Ordinal).ToArray(),
                asistentesRespuesta);
            var sesionIdTexto = LeerCampo<string>(sesionMsg, "sesion_id");

            var bytesActa = "Acta firmada enviada por gRPC TLS + SPKI"u8.ToArray();
            var reqResolucion = CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("sesion_id", sesionIdTexto),
                ("numero", "RES-GRPC-2026-01"),
                ("materia", 7),
                ("texto", "Resolución aprobada mediante canal TLS gRPC con pinning SPKI."),
                ("votos_favor", 5),
                ("votos_contra", 1),
                ("abstenciones", 0),
                ("voto_secreto", false),
                ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                    ("nombre_archivo", "acta-grpc-01.pdf"),
                    ("clasificacion", 2),
                    ("contenido", ByteString.CopyFrom(bytesActa)),
                    ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                ("tipo_efecto", 1),
                ("concepto_cargo", CrearMensajeContrato("D4.DatosConceptoCargoContrato",
                    ("codigo", "CARGO_GRPC_01"),
                    ("tipo_valor", 1),
                    ("valor", 1500L))),
                ("tipo_mayoria", 1),
                ("clasificacion_decision", 1));

            var respResolucion = await cliente.AdoptarResolucionAsync(reqResolucion, ct);
            Assert.True(LeerCampo<bool>(respResolucion, "exito"), respResolucion.ToString());
            var resMsg = LeerCampo<IMessage>(respResolucion, "resolucion");
            Assert.Equal("RES-GRPC-2026-01", LeerCampo<string>(resMsg, "numero"));
            Assert.NotEmpty(LeerCampo<string>(resMsg, "concepto_cargo_id"));
            Assert.Single(Directory.GetFiles(rutaAlmacen));

            var respCondonacion = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-GRPC-COND-02"),
                    ("materia", 8),
                    ("texto", "Condonación aprobada por canal TLS gRPC con pinning SPKI."),
                    ("votos_favor", 3),
                    ("votos_contra", 3),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1),
                    ("voto_dirimente_presidente", true),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-grpc-cond-02.pdf"),
                        ("clasificacion", 3),
                        ("contenido", ByteString.CopyFrom("Acta de condonación gRPC"u8.ToArray())),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 2),
                    ("cargo_socio_id", cargoPendienteId.ToString("D"))),
                ct);
            Assert.True(LeerCampo<bool>(respCondonacion, "exito"), respCondonacion.ToString());
            var condMsg = LeerCampo<IMessage>(respCondonacion, "resolucion");
            Assert.Equal(cargoPendienteId.ToString("D"), LeerCampo<string>(condMsg, "cargo_socio_condonado_id"));
            Assert.True(LeerCampo<bool>(condMsg, "voto_dirimente_presidente"));
            Assert.Equal(2, Directory.GetFiles(rutaAlmacen).Length);

            var respVotoSecretoRequerido = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-GRPC-DIG-NOSEC"),
                    ("materia", 8),
                    ("texto", "Elección de dignatario sin voto secreto por gRPC."),
                    ("votos_favor", 5),
                    ("votos_contra", 1),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-grpc-dig.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 0),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 2)),
                ct);
            Assert.False(LeerCampo<bool>(respVotoSecretoRequerido, "exito"));
            Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", LeerCampo<string>(LeerCampo<IMessage>(respVotoSecretoRequerido, "error"), "codigo"));

            foreach (var fechaInvalida in new[]
            {
                "2026-11-26Z",
                "16:00:00Z",
                "2026-11-26",
                "2026-11-26T16:00:00-05:00",
                "2026-11-26T16:00:00",
            })
            {
                var respFechaInvalida = await cliente.RegistrarSesionAsync(
                    CrearMensajeContrato("D4.RegistrarSesionSolicitud",
                        ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                        ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                        ("clase", 1),
                        ("modalidad", 1),
                        ("inicio_utc", fechaInvalida),
                        ("socios_habilitados", 9),
                        ("presentes", 6),
                        ("convocatoria_numero", 1),
                        ("asistentes_habilitados_ids", asistentesSeisTexto)),
                    ct);
                Assert.False(LeerCampo<bool>(respFechaInvalida, "exito"));
                var errMsg = LeerCampo<IMessage>(respFechaInvalida, "error");
                Assert.Equal("E-GOB-INICIO-INVALIDO", LeerCampo<string>(errMsg, "codigo"));
            }

            var respFechaFraccion = await cliente.RegistrarSesionAsync(
                CrearMensajeContrato("D4.RegistrarSesionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("organo_id", escenario.OrganoDirectivoId.ToString("D")),
                    ("clase", 2),
                    ("modalidad", 2),
                    ("inicio_utc", "2026-11-26T16:00:00.123Z"),
                    ("fin_utc", "2026-11-26T17:30:00.5+00:00"),
                    ("socios_habilitados", 9),
                    ("presentes", 6),
                    ("convocatoria_numero", 1),
                    ("asistentes_habilitados_ids", asistentesSeisTexto)),
                ct);
            Assert.True(LeerCampo<bool>(respFechaFraccion, "exito"), respFechaFraccion.ToString());

            var respTamanoCero = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-TAM-0"),
                    ("materia", 8),
                    ("texto", "Rechazo por tamaño cero explícito."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-tam-cero.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("tamano_bytes_declarado", 0L))),
                    ("tipo_efecto", 0),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respTamanoCero, "exito"));
            Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respTamanoCero, "error"), "codigo"));

            var respTamanoNegativo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-TAM-NEG"),
                    ("materia", 8),
                    ("texto", "Rechazo por tamaño negativo."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-tam-neg.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("tamano_bytes_declarado", -1L))),
                    ("tipo_efecto", 0),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respTamanoNegativo, "exito"));
            Assert.Equal("E-CMP-TAMANO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respTamanoNegativo, "error"), "codigo"));

            var respPoliticaInvalida = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-POL"),
                    ("materia", 8),
                    ("texto", "Rechazo por política de retención inválida."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-pol-invalida.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", "no-es-uuid"))),
                    ("tipo_efecto", 0),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respPoliticaInvalida, "exito"));
            Assert.Equal("E-CMP-POLITICA-RETENCION", LeerCampo<string>(LeerCampo<IMessage>(respPoliticaInvalida, "error"), "codigo"));

            var respConservarInvalido = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-CONS"),
                    ("materia", 8),
                    ("texto", "Rechazo por fecha conservar_hasta inválida."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-cons-invalida.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
                        ("conservar_hasta", "2026/12/31"))),
                    ("tipo_efecto", 0),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respConservarInvalido, "exito"));
            Assert.Equal("E-CMP-FECHA-INVALIDA", LeerCampo<string>(LeerCampo<IMessage>(respConservarInvalido, "error"), "codigo"));

            var respEfectoConceptoSinDatos = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-1"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto crear concepto sin datos."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-1.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 1),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoConceptoSinDatos, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoConceptoSinDatos, "error"), "codigo"));

            var respEfectoCondonarSinCargo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-2"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto condonar sin cargo_socio_id."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-2.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 2),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoCondonarSinCargo, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoCondonarSinCargo, "error"), "codigo"));

            var respSinMayoriaGrpc = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-SIN-MAY"),
                    ("materia", 7),
                    ("texto", "Rechazo gRPC al omitir tipo_mayoria."),
                    ("votos_favor", 5),
                    ("votos_contra", 1),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-sin-may.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respSinMayoriaGrpc, "exito"));
            Assert.Equal("E-GOB-TIPO-MAYORIA", LeerCampo<string>(LeerCampo<IMessage>(respSinMayoriaGrpc, "error"), "codigo"));

            var respSinClasifGrpc = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-SIN-CLASIF"),
                    ("materia", 8),
                    ("texto", "Rechazo gRPC al omitir clasificacion_decision."),
                    ("votos_favor", 5),
                    ("votos_contra", 1),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-sin-clasif.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_mayoria", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respSinClasifGrpc, "exito"));
            Assert.Equal("E-GOB-CLASIFICACION-DECISION", LeerCampo<string>(LeerCampo<IMessage>(respSinClasifGrpc, "error"), "codigo"));

            var respEfectoNingunoConCargo = await cliente.AdoptarResolucionAsync(
                CrearMensajeContrato("D4.AdoptarResolucionSolicitud",
                    ("comando_id", CrearMensajeContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                    ("sesion_id", sesionIdTexto),
                    ("numero", "RES-ERR-EF-0"),
                    ("materia", 8),
                    ("texto", "Rechazo por efecto ninguno con cargo_socio_id."),
                    ("votos_favor", 4),
                    ("votos_contra", 0),
                    ("abstenciones", 0),
                    ("voto_secreto", false),
                    ("acta", CrearMensajeContrato("D4.ActaFirmadaContrato",
                        ("nombre_archivo", "acta-efecto-0.pdf"),
                        ("clasificacion", 2),
                        ("contenido", ByteString.CopyFrom(bytesActa)),
                        ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")))),
                    ("tipo_efecto", 0),
                    ("cargo_socio_id", cargoPendienteId.ToString("D")),
                    ("tipo_mayoria", 1),
                    ("clasificacion_decision", 1)),
                ct);
            Assert.False(LeerCampo<bool>(respEfectoNingunoConCargo, "exito"));
            Assert.Equal("E-GOB-EFECTO-INCONSISTENTE", LeerCampo<string>(LeerCampo<IMessage>(respEfectoNingunoConCargo, "error"), "codigo"));

            Assert.Equal(2, Directory.GetFiles(rutaAlmacen).Length);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }

        var fabricaVerif = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaCifrada, ClaveBase = claveBd, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabricaVerif.VerificarArranque().Estado);
        using var cxVerif = fabricaVerif.Abrir();
        Assert.Equal("CONDONADO", cxVerif.ExecuteScalar<string>(
            "SELECT estado FROM per_cargo_socio WHERE cargo_socio_id = @id;",
            new { id = cargoPendienteId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public async Task RegistrarSesion_AsambleaDeSociosPrimeraYSegundaConvocatoria_ExigeMasDeLaMitadDeHabilitados()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var primeraMitadExacta = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 10,
                Presentes: 5,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(5).ToArray()),
            ct);
        Assert.True(primeraMitadExacta.EsExito, primeraMitadExacta.EsFallo ? primeraMitadExacta.Error.Mensaje : string.Empty);
        Assert.False(primeraMitadExacta.Valor.Quorum);
        Assert.Equal("PADRON_SOCIOS_ACTIVOS", primeraMitadExacta.Valor.FuentePadron);

        var rechazoPrimeraSinQuorum = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                primeraMitadExacta.Valor.SesionId,
                "RES-ASAM-1C-NOQ",
                "OTRA",
                "Intento de resolución con mitad exacta en 1ra convocatoria.",
                5,
                0,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-1c-noq.pdf",
                    "INTERNA",
                    "Acta sin quórum 1ra convocatoria"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-GOB-SIN-QUORUM", rechazoPrimeraSinQuorum.Error.Codigo);

        var segundaMitadExacta = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(1),
                null,
                SociosHabilitados: 10,
                Presentes: 5,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(5).ToArray()),
            ct);
        Assert.True(segundaMitadExacta.EsExito, segundaMitadExacta.EsFallo ? segundaMitadExacta.Error.Mensaje : string.Empty);
        Assert.False(segundaMitadExacta.Valor.Quorum);

        var rechazoSegundaSinQuorum = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                segundaMitadExacta.Valor.SesionId,
                "RES-ASAM-2C-NOQ",
                "OTRA",
                "Intento de resolución con mitad exacta en 2da convocatoria.",
                5,
                0,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-2c-noq.pdf",
                    "INTERNA",
                    "Acta sin quórum 2da convocatoria"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.Equal("E-GOB-SIN-QUORUM", rechazoSegundaSinQuorum.Error.Codigo);

        var comandoSegundaConQuorum = new RegistrarSesionComando(
            Guid.CreateVersion7(),
            escenario.OrganoAsambleaId,
            "ORDINARIA",
            "PRESENCIAL",
            AhoraBaseUtc.AddHours(2),
            null,
            SociosHabilitados: 0,
            Presentes: 6,
            ConvocatoriaNumero: 2,
            AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(6).ToArray());

        var segundaConQuorum = await servicio.RegistrarSesion(comandoSegundaConQuorum, ct);
        Assert.True(segundaConQuorum.EsExito, segundaConQuorum.EsFallo ? segundaConQuorum.Error.Mensaje : string.Empty);
        Assert.True(segundaConQuorum.Valor.Quorum);
        Assert.Equal(10, segundaConQuorum.Valor.SociosHabilitados);

        var resolucionSegunda = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                segundaConQuorum.Valor.SesionId,
                "RES-ASAM-2C-OK",
                "REGLAMENTO",
                "Resolución adoptada en 2da convocatoria con 50%+1 de socios habilitados.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada(
                    "acta-2c-ok.pdf",
                    "INTERNA",
                    "Acta válida 2da convocatoria"u8.ToArray(),
                    IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct);
        Assert.True(resolucionSegunda.EsExito, resolucionSegunda.EsFallo ? resolucionSegunda.Error.Mensaje : string.Empty);

        var sesionCeroPresentes = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "EXTRAORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(3),
                null,
                SociosHabilitados: 0,
                Presentes: 0,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: []),
            ct);
        Assert.True(sesionCeroPresentes.EsExito, sesionCeroPresentes.EsFallo ? sesionCeroPresentes.Error.Mensaje : string.Empty);
        Assert.False(sesionCeroPresentes.Valor.Quorum);
        Assert.Empty(sesionCeroPresentes.Valor.AsistentesHabilitadosIds);

        SembrarSocios(setup, cantidad: 1, prefijoNumero: "SOC-NEW", prefijoIdentificacion: "1791");
        var reintentoDerivado = await servicio.RegistrarSesion(comandoSegundaConQuorum, ct);
        Assert.True(reintentoDerivado.EsExito, reintentoDerivado.EsFallo ? reintentoDerivado.Error.Mensaje : string.Empty);
        Assert.Equal(segundaConQuorum.Valor.SesionId, reintentoDerivado.Valor.SesionId);
        Assert.Equal(10, reintentoDerivado.Valor.SociosHabilitados);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public async Task RegistrarSesion_PadronAutoritativo_RechazaNoHabilitadosCesadosOtroOrganoDuplicadosYConteosFabricados()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        var socioInactivoId = SembrarSocios(setup, cantidad: 1, prefijoNumero: "SOC-RET", prefijoIdentificacion: "1720", estado: "RETIRADO", fechaSalida: "2026-11-20")[0];
        var socioCesadoId = SembrarSocios(setup, cantidad: 1, prefijoNumero: "SOC-CES", prefijoIdentificacion: "1721")[0];
        SembrarDignatarios(setup, escenario.OrganoDirectivoId, [socioCesadoId], cargo: "VOCAL", posesion: "2026-01-01", cese: "2026-11-20", motivoCese: "RENUNCIA");

        var organoControlId = Guid.CreateVersion7();
        var organoVacioId = Guid.CreateVersion7();
        setup.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@controlId, 'CONTROL', 0, 'SOCIOS'),
                   (@vacioId, 'ELECTORAL', 0, 'SOCIOS');
            """,
            new { controlId = organoControlId.ToString("D"), vacioId = organoVacioId.ToString("D") });

        var socioOtroOrganoId = SembrarSocios(setup, cantidad: 1, prefijoNumero: "SOC-CTL", prefijoIdentificacion: "1722")[0];
        SembrarDignatarios(setup, organoControlId, [socioOtroOrganoId], cargo: "VOCAL");

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var asistenteInactivo = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 0,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [escenario.SociosActivosIds[0], socioInactivoId]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", asistenteInactivo.Error.Codigo);

        var dignatarioCesado = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [escenario.DignatariosDirectivoIds[0], socioCesadoId]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", dignatarioCesado.Error.Codigo);

        var dignatarioOtroOrgano = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [escenario.DignatariosDirectivoIds[0], socioOtroOrganoId]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", dignatarioOtroOrgano.Error.Codigo);

        var asistenteDuplicado = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [escenario.DignatariosDirectivoIds[0], escenario.DignatariosDirectivoIds[0]]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-DUPLICADO", asistenteDuplicado.Error.Codigo);

        var presentesSinNomina = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 6,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: []),
            ct);
        Assert.Equal("E-GOB-ASISTENCIA-REQUERIDA", presentesSinNomina.Error.Codigo);

        var presentesInconsistentes = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 5,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct);
        Assert.Equal("E-GOB-PRESENTES-INVALIDOS", presentesInconsistentes.Error.Codigo);

        var habilitadosFabricados = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 5,
                Presentes: 4,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(4).ToArray()),
            ct);
        Assert.Equal("E-GOB-SOCIOS-HABILITADOS-INVALIDOS", habilitadosFabricados.Error.Codigo);

        var organoSinPadron = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoVacioId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 0,
                Presentes: 0,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: []),
            ct);
        Assert.Equal("E-GOB-SOCIOS-HABILITADOS-INVALIDOS", organoSinPadron.Error.Codigo);

        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public async Task AdoptarResolucion_MayoriasDiferenciadasVotoDirimenteYVotoSecreto_ValidaReglasYPersisteEvidenciaEnAudComando()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        var organoUnipersonalId = Guid.CreateVersion7();
        setup.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@id, 'CONTROL', 1, 'SOCIOS');
            """,
            new { id = organoUnipersonalId.ToString("D") });
        SembrarDignatarios(setup, organoUnipersonalId, [escenario.SociosActivosIds[9]], cargo: "VOCAL");

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesionSeis = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 9,
                Presentes: 6,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(6).ToArray()),
            ct)).Valor;

        var sesionSiete = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoDirectivoId,
                "EXTRAORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(1),
                null,
                SociosHabilitados: 9,
                Presentes: 7,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.DignatariosDirectivoIds.Take(7).ToArray()),
            ct)).Valor;

        var sesionUnipersonal = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoUnipersonalId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(2),
                null,
                SociosHabilitados: 1,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [escenario.SociosActivosIds[9]]),
            ct)).Valor;

        var bytesActa = "Acta oficial de resoluciones colegiadas"u8.ToArray();

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-23A-FAIL",
                "REGLAMENTO",
                "3 de 6 no cumple dos tercios de asistentes.",
                3,
                2,
                1,
                false,
                new ActaResolucionEntrada("acta-23a-fail.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES",
                "ORDINARIA"),
            ct)).Error.Codigo);

        var okDosTerciosAsistentes = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-23A-OK",
                "REGLAMENTO",
                "4 de 6 cumple exactamente dos tercios de asistentes.",
                4,
                2,
                0,
                false,
                new ActaResolucionEntrada("acta-23a-ok.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES",
                "ORDINARIA"),
            ct);
        Assert.True(okDosTerciosAsistentes.EsExito, okDosTerciosAsistentes.EsFallo ? okDosTerciosAsistentes.Error.Mensaje : string.Empty);
        Assert.Equal("MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES", okDosTerciosAsistentes.Valor.TipoMayoria);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSiete.SesionId,
                "RES-23H-FAIL",
                "OTRA",
                "5 de 9 habilitados no alcanza dos tercios del padrón.",
                5,
                2,
                0,
                false,
                new ActaResolucionEntrada("acta-23h-fail.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS",
                "ORDINARIA"),
            ct)).Error.Codigo);

        var okDosTerciosHabilitados = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSiete.SesionId,
                "RES-23H-OK",
                "OTRA",
                "6 de 9 habilitados cumple exactamente dos tercios del padrón.",
                6,
                1,
                0,
                false,
                new ActaResolucionEntrada("acta-23h-ok.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS",
                "ORDINARIA"),
            ct);
        Assert.True(okDosTerciosHabilitados.EsExito, okDosTerciosHabilitados.EsFallo ? okDosTerciosHabilitados.Error.Mensaje : string.Empty);
        Assert.Equal("MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS", okDosTerciosHabilitados.Valor.TipoMayoria);

        Assert.Equal("E-GOB-EMPATE-SIN-DIRIMENTE", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-EMP-NO-DIR",
                "OTRA",
                "Empate 3 a 3 sin voto dirimente expreso.",
                3,
                3,
                0,
                false,
                new ActaResolucionEntrada("acta-emp-nodir.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA"),
            ct)).Error.Codigo);

        var cmdDirimenteId = Guid.CreateVersion7();
        var cmdDirimente = new AdoptarResolucionComando(
            cmdDirimenteId,
            sesionSeis.SesionId,
            "RES-EMP-DIR-OK",
            "OTRA",
            "Empate 3 a 3 decidido con voto dirimente expreso de presidencia.",
            3,
            3,
            0,
            false,
            new ActaResolucionEntrada("acta-emp-dir.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
            "MAYORIA_SIMPLE",
            "ORDINARIA",
            VotoDirimentePresidente: true);

        var okDirimente = await servicio.AdoptarResolucion(cmdDirimente, ct);
        Assert.True(okDirimente.EsExito, okDirimente.EsFallo ? okDirimente.Error.Mensaje : string.Empty);
        Assert.True(okDirimente.Valor.VotoDirimentePresidente);

        Assert.Equal(1L, setup.ExecuteScalar<long>(
            "SELECT count(*) FROM gob_resolucion_organo WHERE resolucion_id = @id;",
            new { id = okDirimente.Valor.ResolucionId.ToString("D") }));
        var jsonComando = setup.ExecuteScalar<string>(
            "SELECT resultado_json FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = cmdDirimenteId.ToString("D") });
        Assert.Contains("\"votoDirimentePresidente\":true", jsonComando, StringComparison.Ordinal);
        Assert.Contains("\"tipoMayoria\":\"MAYORIA_SIMPLE\"", jsonComando, StringComparison.Ordinal);

        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", (await servicio.AdoptarResolucion(
            cmdDirimente with { VotoDirimentePresidente = false },
            ct)).Error.Codigo);

        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", (await servicio.AdoptarResolucion(
            cmdDirimente with { TipoMayoria = "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES" },
            ct)).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionUnipersonal.SesionId,
                "RES-UNI-DIR",
                "OTRA",
                "Voto dirimente improcedente en órgano unipersonal.",
                1,
                0,
                0,
                false,
                new ActaResolucionEntrada("acta-uni-dir.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ORDINARIA",
                VotoDirimentePresidente: true),
            ct)).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-EXC-PUB",
                "EXCLUSION",
                "Exclusión sin voto secreto.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada("acta-exc-pub.pdf", "CONFIDENCIAL", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "EXCLUSION_SOCIO"),
            ct)).Error.Codigo);

        var okExclusion = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-EXC-SEC",
                "EXCLUSION",
                "Exclusión con voto secreto obligatorio.",
                5,
                1,
                0,
                true,
                new ActaResolucionEntrada("acta-exc-sec.pdf", "CONFIDENCIAL", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "EXCLUSION_SOCIO"),
            ct);
        Assert.True(okExclusion.EsExito, okExclusion.EsFallo ? okExclusion.Error.Mensaje : string.Empty);

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesionSeis.SesionId,
                "RES-DIG-PUB",
                "OTRA",
                "Elección de dignatario sin voto secreto.",
                5,
                1,
                0,
                false,
                new ActaResolucionEntrada("acta-dig-pub.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
                "MAYORIA_SIMPLE",
                "ELECCION_O_REMOCION_DIGNATARIO"),
            ct)).Error.Codigo);

        var cmdEleccion = new AdoptarResolucionComando(
            Guid.CreateVersion7(),
            sesionSeis.SesionId,
            "RES-DIG-SEC",
            "OTRA",
            "Elección de dignatario con voto secreto obligatorio.",
            5,
            1,
            0,
            true,
            new ActaResolucionEntrada("acta-dig-sec.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital),
            "MAYORIA_SIMPLE",
            "ELECCION_O_REMOCION_DIGNATARIO");
        var okEleccion = await servicio.AdoptarResolucion(cmdEleccion, ct);
        Assert.True(okEleccion.EsExito, okEleccion.EsFallo ? okEleccion.Error.Mensaje : string.Empty);
        Assert.Equal("ELECCION_O_REMOCION_DIGNATARIO", okEleccion.Valor.ClasificacionDecision);

        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", (await servicio.AdoptarResolucion(
            cmdEleccion with { ClasificacionDecision = "ORDINARIA" },
            ct)).Error.Codigo);

        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public async Task RegistrarSesion_ExcluyeSuplentesDelPadron_EnOrganoUnipersonalColegiadoYRepresentantes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        var organoUnipersonalId = Guid.CreateVersion7();
        var organoComiteId = Guid.CreateVersion7();
        var organoRepresentantesId = Guid.CreateVersion7();
        setup.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@unipersonalId, 'CONTROL', 1, 'SOCIOS'),
                   (@comiteId, 'COMITE_CREDITO', 0, 'SOCIOS'),
                   (@repId, 'GOBIERNO', 0, 'REPRESENTANTES');
            """,
            new
            {
                unipersonalId = organoUnipersonalId.ToString("D"),
                comiteId = organoComiteId.ToString("D"),
                repId = organoRepresentantesId.ToString("D"),
            });

        var principalUni = escenario.SociosActivosIds[0];
        var suplenteUni = escenario.SociosActivosIds[1];
        SembrarDignatarios(setup, organoUnipersonalId, [principalUni], cargo: "VOCAL", calidad: "PRINCIPAL");
        SembrarDignatarios(setup, organoUnipersonalId, [suplenteUni], cargo: "VOCAL", calidad: "SUPLENTE");

        var principalesTres = escenario.SociosActivosIds.Take(3).ToArray();
        var suplentesTres = escenario.SociosActivosIds.Skip(3).Take(3).ToArray();
        SembrarDignatarios(setup, organoComiteId, principalesTres, cargo: "VOCAL", calidad: "PRINCIPAL");
        SembrarDignatarios(setup, organoComiteId, suplentesTres, cargo: "VOCAL", calidad: "SUPLENTE");

        SembrarDignatarios(setup, organoRepresentantesId, principalesTres, cargo: "REPRESENTANTE_ASAMBLEA", calidad: "PRINCIPAL");
        SembrarDignatarios(setup, organoRepresentantesId, suplentesTres, cargo: "REPRESENTANTE_ASAMBLEA", calidad: "SUPLENTE");

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesionUniOk = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoUnipersonalId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 0,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [principalUni]),
            ct);
        Assert.True(sesionUniOk.EsExito, sesionUniOk.EsFallo ? sesionUniOk.Error.Mensaje : string.Empty);
        Assert.Equal(1, sesionUniOk.Valor.SociosHabilitados);
        Assert.True(sesionUniOk.Valor.Quorum);

        var sesionUniSuplente = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoUnipersonalId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddMinutes(30),
                null,
                SociosHabilitados: 1,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [suplenteUni]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", sesionUniSuplente.Error.Codigo);

        var sesionComiteOk = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoComiteId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(1),
                null,
                SociosHabilitados: 0,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: principalesTres.Take(2).ToArray()),
            ct);
        Assert.True(sesionComiteOk.EsExito, sesionComiteOk.EsFallo ? sesionComiteOk.Error.Mensaje : string.Empty);
        Assert.Equal(3, sesionComiteOk.Valor.SociosHabilitados);
        Assert.True(sesionComiteOk.Valor.Quorum);

        var sesionComiteSuplente = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoComiteId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(2),
                null,
                SociosHabilitados: 3,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [principalesTres[0], suplentesTres[0]]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", sesionComiteSuplente.Error.Codigo);

        var sesionRepOk = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepresentantesId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(3),
                null,
                SociosHabilitados: 0,
                Presentes: 2,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: principalesTres.Take(2).ToArray()),
            ct);
        Assert.True(sesionRepOk.EsExito, sesionRepOk.EsFallo ? sesionRepOk.Error.Mensaje : string.Empty);
        Assert.Equal(3, sesionRepOk.Valor.SociosHabilitados);
        Assert.True(sesionRepOk.Valor.Quorum);
        Assert.Equal("PADRON_REPRESENTANTES_ASAMBLEA", sesionRepOk.Valor.FuentePadron);

        var sesionRepSuplente = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepresentantesId,
                "ORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc.AddHours(4),
                null,
                SociosHabilitados: 3,
                Presentes: 2,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: [principalesTres[0], suplentesTres[0]]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", sesionRepSuplente.Error.Codigo);
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task RegistrarSesion_CalculaPadronHistoricoALaFechaDeLaSesion_EnSociosRepresentantesYDignatariosYFallaSiFaltaEvidencia()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        var fechaSesionUtc = new DateTimeOffset(2026, 6, 15, 15, 0, 0, TimeSpan.Zero);

        // Escenario histórico sobre los 10 socios base (ingresados 2026-01-01):
        // - socio[0]: sigue ACTIVO.
        // - socio[1]: se retiró DESPUÉS de la sesión (2026-07-10) -> estaba habilitado el 2026-06-15.
        // - socio[2..9]: se retiraron ANTES de la sesión (2026-05-01) -> no estaban habilitados el 2026-06-15.
        var socioActivo = escenario.SociosActivosIds[0];
        var socioRetiradoDespues = escenario.SociosActivosIds[1];
        var sociosRetiradosAntes = escenario.SociosActivosIds.Skip(2).ToArray();

        setup.Execute(
            """
            UPDATE per_socio
            SET estado = 'RETIRADO', fecha_salida = '2026-07-10'
            WHERE socio_id = @id;
            INSERT INTO per_socio_estado_hist (
                hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto
            ) VALUES (
                @histId, @id, 'ACTIVO', 'RETIRADO', 'RETIRO', '2026-07-05', '2026-07-10'
            );
            """,
            new { id = socioRetiradoDespues.ToString("D"), histId = Guid.CreateVersion7().ToString("D") });

        foreach (var socioPrevio in sociosRetiradosAntes)
        {
            setup.Execute(
                """
                UPDATE per_socio
                SET estado = 'RETIRADO', fecha_salida = '2026-05-01'
                WHERE socio_id = @id;
                INSERT INTO per_socio_estado_hist (
                    hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto
                ) VALUES (
                    @histId, @id, 'ACTIVO', 'RETIRADO', 'RETIRO', '2026-04-25', '2026-05-01'
                );
                """,
                new { id = socioPrevio.ToString("D"), histId = Guid.CreateVersion7().ToString("D") });
        }

        // Órganos de representantes y comité colegiado con dignatarios históricos:
        // 1 activo + 1 retirado/cesado después (2026-07-10) + 1 cesado antes (2026-05-01).
        var organoRepId = Guid.CreateVersion7();
        var organoComiteId = Guid.CreateVersion7();
        setup.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@repId, 'GOBIERNO', 0, 'REPRESENTANTES'),
                   (@comiteId, 'COMITE_CREDITO', 0, 'SOCIOS');
            """,
            new { repId = organoRepId.ToString("D"), comiteId = organoComiteId.ToString("D") });

        SembrarDignatarios(setup, organoRepId, [socioActivo], cargo: "REPRESENTANTE_ASAMBLEA", posesion: "2026-01-01");
        SembrarDignatarios(setup, organoRepId, [socioRetiradoDespues], cargo: "REPRESENTANTE_ASAMBLEA", posesion: "2026-01-01", cese: "2026-07-10", motivoCese: "RENUNCIA");
        SembrarDignatarios(setup, organoRepId, [sociosRetiradosAntes[0]], cargo: "REPRESENTANTE_ASAMBLEA", posesion: "2026-01-01", cese: "2026-05-01", motivoCese: "RENUNCIA");

        SembrarDignatarios(setup, organoComiteId, [socioActivo], cargo: "PRESIDENTE", posesion: "2026-01-01");
        SembrarDignatarios(setup, organoComiteId, [socioRetiradoDespues], cargo: "SECRETARIO", posesion: "2026-01-01", cese: "2026-07-10", motivoCese: "RENUNCIA");
        SembrarDignatarios(setup, organoComiteId, [sociosRetiradosAntes[0]], cargo: "VOCAL", posesion: "2026-01-01", cese: "2026-05-01", motivoCese: "RENUNCIA");

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        // 1. Asamblea de socios: retirado posterior ausente sigue contando en denominador (1/2 -> sin quórum).
        var asambleaSinQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc,
                null,
                SociosHabilitados: 0,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo]),
            ct);
        Assert.True(asambleaSinQuorum.EsExito, asambleaSinQuorum.EsFallo ? asambleaSinQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, asambleaSinQuorum.Valor.SociosHabilitados);
        Assert.False(asambleaSinQuorum.Valor.Quorum);

        // 2. Asamblea de socios: retirado posterior asistente es aceptado y logra quórum (2/2).
        var asambleaConQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddMinutes(30),
                null,
                SociosHabilitados: 2,
                Presentes: 2,
                ConvocatoriaNumero: 2,
                AsistentesHabilitadosIds: [socioActivo, socioRetiradoDespues]),
            ct);
        Assert.True(asambleaConQuorum.EsExito, asambleaConQuorum.EsFallo ? asambleaConQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, asambleaConQuorum.Valor.SociosHabilitados);
        Assert.True(asambleaConQuorum.Valor.Quorum);
        Assert.Contains(socioRetiradoDespues, asambleaConQuorum.Valor.AsistentesHabilitadosIds);

        // 3. Socio retirado antes de la sesión no está habilitado.
        var asambleaRetiradoAntes = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(1),
                null,
                SociosHabilitados: 2,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo, sociosRetiradosAntes[0]]),
            ct);
        Assert.Equal("E-GOB-ASISTENTE-NO-HABILITADO", asambleaRetiradoAntes.Error.Codigo);

        // 4. Representantes: retirado/cesado posterior cuenta en denominador (1/2 sin quórum; 2/2 con quórum).
        var repSinQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(2),
                null,
                SociosHabilitados: 0,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo]),
            ct);
        Assert.True(repSinQuorum.EsExito, repSinQuorum.EsFallo ? repSinQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, repSinQuorum.Valor.SociosHabilitados);
        Assert.False(repSinQuorum.Valor.Quorum);

        var repConQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoRepId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(3),
                null,
                SociosHabilitados: 2,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo, socioRetiradoDespues]),
            ct);
        Assert.True(repConQuorum.EsExito, repConQuorum.EsFallo ? repConQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, repConQuorum.Valor.SociosHabilitados);
        Assert.True(repConQuorum.Valor.Quorum);

        // 5. Dignatarios de órgano colegiado: retirado/cesado posterior cuenta en denominador y puede asistir.
        var comiteSinQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoComiteId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(4),
                null,
                SociosHabilitados: 0,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo]),
            ct);
        Assert.True(comiteSinQuorum.EsExito, comiteSinQuorum.EsFallo ? comiteSinQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, comiteSinQuorum.Valor.SociosHabilitados);
        Assert.False(comiteSinQuorum.Valor.Quorum);

        var comiteConQuorum = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                organoComiteId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(5),
                null,
                SociosHabilitados: 2,
                Presentes: 2,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo, socioRetiradoDespues]),
            ct);
        Assert.True(comiteConQuorum.EsExito, comiteConQuorum.EsFallo ? comiteConQuorum.Error.Mensaje : string.Empty);
        Assert.Equal(2, comiteConQuorum.Valor.SociosHabilitados);
        Assert.True(comiteConQuorum.Valor.Quorum);

        // 6. Sin evidencia histórica suficiente (estado RETIRADO sin fecha_salida ni per_socio_estado_hist):
        //    falla cerrado con E-GOB-PADRON-HISTORICO-INCOMPLETO sin persistir sesiones.
        _ = SembrarSocios(
            setup,
            cantidad: 1,
            prefijoNumero: "SOC-INCOMPLETO",
            prefijoIdentificacion: "1788",
            estado: "RETIRADO",
            fechaIngreso: "2026-01-01",
            fechaSalida: null);

        var sesionesAntes = setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion;");
        var falloEvidencia = await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "ORDINARIA",
                "PRESENCIAL",
                fechaSesionUtc.AddHours(6),
                null,
                SociosHabilitados: 0,
                Presentes: 1,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: [socioActivo]),
            ct);
        Assert.True(falloEvidencia.EsFallo);
        Assert.Equal("E-GOB-PADRON-HISTORICO-INCOMPLETO", falloEvidencia.Error.Codigo);
        Assert.Equal(sesionesAntes, setup.ExecuteScalar<long>("SELECT count(*) FROM gob_sesion;"));
        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-4")]
    public async Task AdoptarResolucion_ExigeTipoMayoriaYClasificacionExplicita_YValidaConsistenciaNormativa()
    {
        var ct = TestContext.Current.CancellationToken;
        using var setup = AbrirConexion();
        var escenario = PrepararEscenarioBase(setup);
        var (servicio, _) = CrearServicio(new FakeTimeProvider(AhoraBaseUtc));

        using var contexto = SesionActual.Establecer(
            escenario.UsuarioActasId,
            "usuario.actas",
            escenario.SesionActasId,
            ["SECRETARIO"]);

        var sesion = (await servicio.RegistrarSesion(
            new RegistrarSesionComando(
                Guid.CreateVersion7(),
                escenario.OrganoAsambleaId,
                "EXTRAORDINARIA",
                "PRESENCIAL",
                AhoraBaseUtc,
                null,
                SociosHabilitados: 10,
                Presentes: 8,
                ConvocatoriaNumero: 1,
                AsistentesHabilitadosIds: escenario.SociosActivosIds.Take(8).ToArray()),
            ct)).Valor;

        var bytesActa = "Acta de validación de clasificación y mayoría explícita"u8.ToArray();
        var acta = new ActaResolucionEntrada("acta-clasif.pdf", "INTERNA", bytesActa, IdPoliticaContableDigital);

        // Omitir tipo de mayoría no puede activar mayoría simple por defecto.
        Assert.Equal("E-GOB-TIPO-MAYORIA", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-SIN-MAYORIA",
                "REGLAMENTO",
                "Omisión de tipo de mayoría.",
                6,
                2,
                0,
                false,
                acta,
                TipoMayoria: null,
                ClasificacionDecision: "ORDINARIA"),
            ct)).Error.Codigo);

        Assert.Equal("E-GOB-TIPO-MAYORIA", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-MAYORIA-VACIA",
                "REGLAMENTO",
                "Tipo de mayoría en blanco.",
                6,
                2,
                0,
                false,
                acta,
                TipoMayoria: "   ",
                ClasificacionDecision: "ORDINARIA"),
            ct)).Error.Codigo);

        // Omitir clasificación de decisión no puede permitir votación abierta ni mayoría insuficiente.
        Assert.Equal("E-GOB-CLASIFICACION-DECISION", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-SIN-CLASIF",
                "OTRA",
                "Omisión de clasificación normativa.",
                6,
                2,
                0,
                false,
                acta,
                TipoMayoria: "MAYORIA_SIMPLE",
                ClasificacionDecision: null),
            ct)).Error.Codigo);

        // Contradicción materia EXCLUSION vs clasificación ORDINARIA (y viceversa).
        Assert.Equal("E-GOB-CLASIFICACION-INCOMPATIBLE", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-EXC-ORD",
                "EXCLUSION",
                "Exclusión declarada indebidamente como ordinaria.",
                6,
                2,
                0,
                true,
                acta,
                TipoMayoria: "MAYORIA_SIMPLE",
                ClasificacionDecision: "ORDINARIA"),
            ct)).Error.Codigo);

        Assert.Equal("E-GOB-CLASIFICACION-INCOMPATIBLE", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-REG-EXC",
                "REGLAMENTO",
                "Clasificación de exclusión con materia de reglamento.",
                6,
                2,
                0,
                true,
                acta,
                TipoMayoria: "MAYORIA_SIMPLE",
                ClasificacionDecision: "EXCLUSION_SOCIO"),
            ct)).Error.Codigo);

        // Disolución voluntaria (Art. 318 / Art. 56) rechaza mayoría simple o 2/3 de asistentes.
        Assert.Equal("E-GOB-MAYORIA-INSUFICIENTE-CLASIFICACION", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-DIS-SIMPLE",
                "OTRA",
                "Disolución voluntaria con mayoría simple improcedente.",
                7,
                1,
                0,
                false,
                acta,
                TipoMayoria: "MAYORIA_SIMPLE",
                ClasificacionDecision: "DISOLUCION_VOLUNTARIA"),
            ct)).Error.Codigo);

        Assert.Equal("E-GOB-MAYORIA-INSUFICIENTE-CLASIFICACION", (await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                Guid.CreateVersion7(),
                sesion.SesionId,
                "RES-DIS-23A",
                "OTRA",
                "Disolución voluntaria con 2/3 de asistentes improcedente.",
                7,
                1,
                0,
                false,
                acta,
                TipoMayoria: "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES",
                ClasificacionDecision: "DISOLUCION_VOLUNTARIA"),
            ct)).Error.Codigo);

        // Disolución voluntaria con 2/3 de habilitados (7/10 >= 6.67) sí procede y deja trazabilidad.
        var cmdDisolucionId = Guid.CreateVersion7();
        var okDisolucion = await servicio.AdoptarResolucion(
            new AdoptarResolucionComando(
                cmdDisolucionId,
                sesion.SesionId,
                "RES-DIS-23H-OK",
                "OTRA",
                "Disolución voluntaria aprobada con al menos 2/3 de socios habilitados.",
                7,
                1,
                0,
                false,
                acta,
                TipoMayoria: "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS",
                ClasificacionDecision: "DISOLUCION_VOLUNTARIA"),
            ct);
        Assert.True(okDisolucion.EsExito, okDisolucion.EsFallo ? okDisolucion.Error.Mensaje : string.Empty);
        Assert.Equal("DISOLUCION_VOLUNTARIA", okDisolucion.Valor.ClasificacionDecision);
        Assert.Equal("MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS", okDisolucion.Valor.TipoMayoria);

        var jsonDisolucion = setup.ExecuteScalar<string>(
            "SELECT resultado_json FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = cmdDisolucionId.ToString("D") });
        Assert.Contains("\"clasificacionDecision\":\"DISOLUCION_VOLUNTARIA\"", jsonDisolucion, StringComparison.Ordinal);

        Assert.Equal(0L, setup.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    private (ServicioRegistrarSesionYResoluciones Servicio, string DirectorioAlmacen) CrearServicio(FakeTimeProvider reloj)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var udt = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var almacenDir = Path.Combine(CarpetaTemporal, "archivos_digitales_d4");
        var almacen = new AlmacenArchivoDigitalLocal(almacenDir);

        var servicio = new ServicioRegistrarSesionYResoluciones(
            udt,
            new SesionActual(),
            new SesionRepositorio(),
            new ConceptoCargoRepositorio(),
            new CargoSocioRepositorio(),
            new ArchivoDigitalRepositorio(),
            almacen,
            traductor,
            reloj);

        return (servicio, almacenDir);
    }

    private static EscenarioGobierno PrepararEscenarioBase(SqliteConnection cx, string? tokenActas = null)
    {
        var usuarioActasId = Guid.CreateVersion7();
        var usuarioAuditorId = Guid.CreateVersion7();
        var usuarioCajeroId = Guid.CreateVersion7();
        var usuarioBloqueadoId = Guid.CreateVersion7();
        var sesionActasId = Guid.CreateVersion7();
        var sesionAuditorId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var sesionBloqueadoId = Guid.CreateVersion7();
        var organoDirectivoId = Guid.CreateVersion7();
        var organoAsambleaId = Guid.CreateVersion7();

        void CrearUsuarioConRol(Guid usuarioId, Guid sesionId, string codigo, string identificacion, string nombreUsuario, Guid rolId, string estado, string? huellaToken)
        {
            var personaId = Guid.CreateVersion7();
            cx.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @identificacion, @codigo, 'Gobierno',
                    '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T00:00:00Z'
                );
                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, @estado, '2026-01-01'
                );
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesionId, @usuarioId, @inicioSesion, '127.0.0.1', 'Caja-Test', 'EXITO', @huellaToken);
                """,
                new
                {
                    personaId = personaId.ToString("D"),
                    identificacion,
                    codigo,
                    usuarioId = usuarioId.ToString("D"),
                    nombreUsuario,
                    estado,
                    rolId = rolId.ToString("D"),
                    asignadoPor = IdUsuarioTecnico.ToString("D"),
                    sesionId = sesionId.ToString("D"),
                    inicioSesion = (tokenActas is null ? AhoraBaseUtc : DateTimeOffset.UtcNow).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    huellaToken,
                });
        }

        var huellaTokenActas = SesionActual.CalcularHuellaToken(tokenActas ?? SesionActual.GenerarTokenOpaco());
        CrearUsuarioConRol(usuarioActasId, sesionActasId, "Actas", "1701000001", "usuario.actas", IdRolActas, "ACTIVO", huellaTokenActas);
        CrearUsuarioConRol(usuarioAuditorId, sesionAuditorId, "Auditor", "1701000002", "auditor.gobierno", IdRolAuditor, "ACTIVO", SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()));
        CrearUsuarioConRol(usuarioCajeroId, sesionCajeroId, "Cajero", "1701000003", "cajero.gobierno", IdRolCajero, "ACTIVO", SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()));
        CrearUsuarioConRol(usuarioBloqueadoId, sesionBloqueadoId, "Bloq", "1701000004", "bloqueado.gobierno", IdRolActas, "ACTIVO", SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()));
        cx.Execute("UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @id;", new { id = usuarioBloqueadoId.ToString("D") });

        cx.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@dirId, 'DIRECTIVO', 0, 'SOCIOS'),
                   (@asamId, 'GOBIERNO', 0, 'SOCIOS');
            """,
            new
            {
                rolId = IdRolActas.ToString("D"),
                permiso = ServicioRegistrarSesionYResoluciones.PermisoRegistrarSesionYResoluciones,
                dirId = organoDirectivoId.ToString("D"),
                asamId = organoAsambleaId.ToString("D"),
            });

        var sociosActivosIds = SembrarSocios(cx, cantidad: 10, prefijoNumero: "SOC-BASE", prefijoIdentificacion: "1710");
        var dignatariosDirectivoIds = sociosActivosIds.Take(9).ToArray();
        SembrarDignatarios(cx, organoDirectivoId, dignatariosDirectivoIds);

        return new EscenarioGobierno(
            usuarioActasId,
            usuarioAuditorId,
            usuarioCajeroId,
            usuarioBloqueadoId,
            sesionActasId,
            sesionAuditorId,
            sesionCajeroId,
            sesionBloqueadoId,
            organoDirectivoId,
            organoAsambleaId,
            sociosActivosIds,
            dignatariosDirectivoIds);
    }

    private static Guid[] SembrarSocios(
        SqliteConnection cx,
        int cantidad,
        string prefijoNumero,
        string prefijoIdentificacion,
        string estado = "ACTIVO",
        string fechaIngreso = "2026-01-01",
        string? fechaSalida = null)
    {
        var ids = new Guid[cantidad];
        for (var i = 0; i < cantidad; i++)
        {
            var personaId = Guid.CreateVersion7();
            var socioId = Guid.CreateVersion7();
            var secuencia = (i + 1).ToString("D6", CultureInfo.InvariantCulture);
            cx.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @identificacion, @nombres, 'Padron',
                    '1989-04-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00Z'
                );
                INSERT INTO per_socio (
                    socio_id, persona_id, numero_socio, fecha_ingreso, fecha_salida, estado, es_fundador
                ) VALUES (
                    @socioId, @personaId, @numeroSocio, @fechaIngreso, @fechaSalida, @estado, 1
                );
                """,
                new
                {
                    personaId = personaId.ToString("D"),
                    identificacion = $"{prefijoIdentificacion}{secuencia}",
                    nombres = $"Socio{secuencia}",
                    socioId = socioId.ToString("D"),
                    numeroSocio = $"{prefijoNumero}-{secuencia}",
                    fechaIngreso,
                    fechaSalida,
                    estado,
                });
            ids[i] = socioId;
        }

        return ids;
    }

    private static void SembrarDignatarios(
        SqliteConnection cx,
        Guid organoId,
        Guid[] sociosIds,
        string cargo = "VOCAL",
        string posesion = "2026-01-01",
        string? cese = null,
        string? motivoCese = null,
        string calidad = "PRINCIPAL")
    {
        for (var i = 0; i < sociosIds.Length; i++)
        {
            var cargoActual = cargo == "VOCAL"
                ? i switch
                {
                    0 => "PRESIDENTE",
                    1 => "VICEPRESIDENTE",
                    2 => "SECRETARIO",
                    _ => "VOCAL",
                }
                : cargo;

            cx.Execute(
                """
                INSERT INTO gob_dignatario (
                    dignatario_id, organo_id, socio_id, cargo, calidad, posesion, cese, motivo_cese
                ) VALUES (
                    @dignatarioId, @organoId, @socioId, @cargo, @calidad, @posesion, @cese, @motivoCese
                );
                """,
                new
                {
                    dignatarioId = Guid.CreateVersion7().ToString("D"),
                    organoId = organoId.ToString("D"),
                    socioId = sociosIds[i].ToString("D"),
                    cargo = cargoActual,
                    calidad,
                    posesion,
                    cese,
                    motivoCese,
                });
        }
    }

    private static (Guid CargoPendienteId, Guid CargoPagadoId) SembrarCargosDePrueba(
        SqliteConnection cx,
        Guid usuarioId,
        Guid sesionUsuarioId)
    {
        var organoBaseId = Guid.CreateVersion7();
        var sesionBaseId = Guid.CreateVersion7();
        var conceptoBaseId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cargoPendienteId = Guid.CreateVersion7();
        var cargoPagadoId = Guid.CreateVersion7();

        cx.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoBaseId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (
                sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero
            ) VALUES (
                @sesionBaseId, @organoBaseId, 'ORDINARIA', 'PRESENCIAL', '2026-11-25T15:00:00Z', 5, 4, 1, 1
            );
            INSERT INTO per_concepto_cargo (
                concepto_id, codigo, tipo_valor, valor, vigente_desde
            ) VALUES (
                @conceptoBaseId, 'MULTA_INASIST', 'FIJO', 1000, '2026-11-25'
            );
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', '1709990001', 'Socio', 'Prueba',
                '1988-01-15', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'COMERCIANTE', 'COMERCIO', 150000, 0, '2026-11-25T10:00:00Z'
            );
            INSERT INTO per_socio (
                socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador
            ) VALUES (
                @socioId, @personaSocioId, 'SOC-0001', '2026-11-25', 'ACTIVO', 1
            );
            INSERT INTO per_cargo_socio (
                cargo_socio_id, socio_id, concepto_id, sesion_id, fecha, valor, pagado, estado
            ) VALUES (
                @cargoPendienteId, @socioId, @conceptoBaseId, @sesionBaseId, '2026-11-25', 1000, 200, 'PENDIENTE'
            ), (
                @cargoPagadoId, @socioId, @conceptoBaseId, @sesionBaseId, '2026-11-25', 1000, 1000, 'PAGADO'
            );
            """,
            new
            {
                organoBaseId = organoBaseId.ToString("D"),
                sesionBaseId = sesionBaseId.ToString("D"),
                conceptoBaseId = conceptoBaseId.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                socioId = socioId.ToString("D"),
                cargoPendienteId = cargoPendienteId.ToString("D"),
                cargoPagadoId = cargoPagadoId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                sesionUsuarioId = sesionUsuarioId.ToString("D"),
            });

        return (cargoPendienteId, cargoPagadoId);
    }

    private string CrearBaseCifradaConEscenarioGobierno(
        string nombreArchivo,
        string claveBd,
        string tokenActas,
        out EscenarioGobierno escenario,
        out Guid cargoPendienteId)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(destino, claveBd))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using (var cx = new SqliteConnection(cadena))
        {
            cx.Open();
            FuncionesSql.Registrar(cx, () => SesionActual.SesionTecnicaSistemaId);
            cx.Execute("PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            cx.Execute($"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");
            using (var txSchema = cx.BeginTransaction(deferred: false))
            {
                cx.Execute(File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "schema_completo.sql")), transaction: txSchema);
                txSchema.Commit();
            }

            cx.Execute(File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "05_semilla.sql")));
            cx.Execute("PRAGMA auto_vacuum = INCREMENTAL; VACUUM; PRAGMA journal_mode = WAL;");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveBd, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var abierta = fabrica.Abrir();
        escenario = PrepararEscenarioBase(abierta, tokenActas);
        (cargoPendienteId, _) = SembrarCargosDePrueba(abierta, escenario.UsuarioActasId, escenario.SesionActasId);
        return destino;
    }

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA D4", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(X509Certificate2 certCa, RSA rsaSrv)
    {
        var req = new CertificateRequest("CN=localhost", rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(30),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private static IMessage CrearMensajeContrato(string tipoRelativo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{tipoRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in valores)
        {
            var descriptor = instancia.Descriptor.FindFieldByName(campo);
            if (descriptor.IsRepeated && valor is System.Collections.IEnumerable elementos)
            {
                var lista = (System.Collections.IList)descriptor.Accessor.GetValue(instancia);
                foreach (var elemento in elementos)
                {
                    lista.Add(elemento);
                }
            }
            else
            {
                descriptor.Accessor.SetValue(instancia, valor);
            }
        }

        return instancia;
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private sealed class CargoSocioConcurrenciaFalsaRepositorio(ICargoSocioRepositorio interno) : ICargoSocioRepositorio
    {
        public Task<SICAFIN.Dominio.PersonasSociosYOrganos.CargoSocio?> ObtenerPorId(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            Guid cargoSocioId,
            CancellationToken ct = default) =>
            interno.ObtenerPorId(transaccion, cargoSocioId, ct);

        public Task<bool> MarcarCondonado(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            Guid cargoSocioId,
            CancellationToken ct = default) =>
            Task.FromResult(false);
    }

    private sealed class ConceptoCargoFalloSqlRepositorio(IConceptoCargoRepositorio interno) : IConceptoCargoRepositorio
    {
        public Task<bool> ExisteCodigoVigenteEnRango(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            string codigo,
            DateOnly vigenteDesde,
            DateOnly? vigenteHasta,
            CancellationToken ct = default) =>
            interno.ExisteCodigoVigenteEnRango(transaccion, codigo, vigenteDesde, vigenteHasta, ct);

        public Task Insertar(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            SICAFIN.Dominio.PersonasSociosYOrganos.ConceptoCargo concepto,
            CancellationToken ct = default) =>
            transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO tabla_inexistente_scrum43 (id) VALUES (1);",
                    transaction: transaccion.Transaccion,
                    cancellationToken: ct));

        public Task<SICAFIN.Dominio.PersonasSociosYOrganos.ConceptoCargo?> ObtenerPorId(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            Guid conceptoId,
            CancellationToken ct = default) =>
            interno.ObtenerPorId(transaccion, conceptoId, ct);
    }

    private sealed class AlmacenFalloLimpiezaIo(IAlmacenArchivoDigital interno) : IAlmacenArchivoDigital
    {
        public Task Guardar(Guid archivoId, ReadOnlyMemory<byte> contenido, CancellationToken ct = default) =>
            interno.Guardar(archivoId, contenido, ct);

        public Task<byte[]?> Leer(Guid archivoId, CancellationToken ct = default) =>
            interno.Leer(archivoId, ct);

        public Task EliminarSiExiste(Guid archivoId, CancellationToken ct = default) =>
            throw new IOException("Fallo simulado de E/S al limpiar archivo huérfano.");
    }

    private sealed class UnidadDeTrabajoConfirmarIdempotenteFalsa(
        IUnidadDeTrabajo interno,
        Guid archivoPrevioId) : IUnidadDeTrabajo
    {
        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) =>
            interno.YaProcesado(comandoId, ct);

        public Task<Resultado<ComandoProcesado?>> YaProcesado(
            Guid comandoId,
            string operacionEsperada,
            CancellationToken ct = default) =>
            interno.YaProcesado(comandoId, operacionEsperada, ct);

        public async Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default) =>
            new TransaccionConfirmarIdempotenteFalsa(await interno.Iniciar(ct).ConfigureAwait(false), archivoPrevioId);

        public Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> registroSecuencial,
            CancellationToken ct = default) =>
            interno.EjecutarSecuencialTrasRechazo(transaccionRechazada, registroSecuencial, ct);

        private sealed class TransaccionConfirmarIdempotenteFalsa(
            ITransaccionUnidadDeTrabajo interno,
            Guid archivoPrevioId) : ITransaccionUnidadDeTrabajo
        {
            public System.Data.IDbConnection Conexion => interno.Conexion;

            public System.Data.IDbTransaction Transaccion => interno.Transaccion;

            public Task<Resultado<ComandoProcesado?>> YaProcesado(
                Guid comandoId,
                string operacionEsperada,
                string? entidadTablaEsperada = null,
                CancellationToken ct = default) =>
                interno.YaProcesado(comandoId, operacionEsperada, entidadTablaEsperada, ct);

            public async Task<Resultado<T>> Confirmar<T>(
                Guid comandoId,
                string operacion,
                string entidadTabla,
                string registroId,
                T resultado,
                CancellationToken ct = default)
            {
                await interno.Deshacer(ct).ConfigureAwait(false);
                if (resultado is ResolucionAdoptada resolucion)
                {
                    object previo = resolucion with { ArchivoId = archivoPrevioId };
                    return Resultado<T>.Exito((T)previo);
                }

                return Resultado<T>.Exito(resultado);
            }

            public Task<Resultado> Confirmar(CancellationToken ct = default) =>
                interno.Confirmar(ct);

            public Task Deshacer(CancellationToken ct = default) =>
                interno.Deshacer(ct);

            public ValueTask DisposeAsync() =>
                interno.DisposeAsync();
        }
    }

    private sealed record EscenarioGobierno(
        Guid UsuarioActasId,
        Guid UsuarioAuditorId,
        Guid UsuarioCajeroId,
        Guid UsuarioBloqueadoId,
        Guid SesionActasId,
        Guid SesionAuditorId,
        Guid SesionCajeroId,
        Guid SesionBloqueadoId,
        Guid OrganoDirectivoId,
        Guid OrganoAsambleaId,
        Guid[] SociosActivosIds,
        Guid[] DignatariosDirectivoIds);

    public sealed class ClientePruebaGobierno : ClientBase<ClientePruebaGobierno>
    {
        private static readonly Marshaller<byte[]> MarshallerCrudo = Marshallers.Create(static b => b, static b => b);

        private static readonly Method<byte[], byte[]> MetodoRegistrarSesion = new(
            MethodType.Unary,
            "sicafin.d4.v1.ServicioGobierno",
            "RegistrarSesion",
            MarshallerCrudo,
            MarshallerCrudo);

        private static readonly Method<byte[], byte[]> MetodoAdoptarResolucion = new(
            MethodType.Unary,
            "sicafin.d4.v1.ServicioGobierno",
            "AdoptarResolucion",
            MarshallerCrudo,
            MarshallerCrudo);

        public ClientePruebaGobierno(CallInvoker invocador) : base(invocador)
        {
        }

        private ClientePruebaGobierno(ClientBaseConfiguration configuration) : base(configuration)
        {
        }

        protected override ClientePruebaGobierno NewInstance(ClientBaseConfiguration configuration) => new(configuration);

        public async Task<IMessage> RegistrarSesionAsync(IMessage solicitud, CancellationToken ct = default)
        {
            var respuestaBytes = await CallInvoker
                .AsyncUnaryCall(MetodoRegistrarSesion, null, new CallOptions(cancellationToken: ct), solicitud.ToByteArray())
                .ResponseAsync
                .ConfigureAwait(false);
            var plantilla = CrearMensajeContrato("D4.RegistrarSesionRespuesta");
            plantilla.MergeFrom(respuestaBytes);
            return plantilla;
        }

        public async Task<IMessage> AdoptarResolucionAsync(IMessage solicitud, CancellationToken ct = default)
        {
            var respuestaBytes = await CallInvoker
                .AsyncUnaryCall(MetodoAdoptarResolucion, null, new CallOptions(cancellationToken: ct), solicitud.ToByteArray())
                .ResponseAsync
                .ConfigureAwait(false);
            var plantilla = CrearMensajeContrato("D4.AdoptarResolucionRespuesta");
            plantilla.MergeFrom(respuestaBytes);
            return plantilla;
        }
    }
}
