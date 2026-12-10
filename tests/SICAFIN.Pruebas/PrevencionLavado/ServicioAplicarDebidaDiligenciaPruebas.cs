using System.Reflection;
using System.Text.Json;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.PrevencionLavado;

/// <summary>Aplicar debida diligencia.</summary>
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-44")]
public sealed class ServicioAplicarDebidaDiligenciaPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);

    public ServicioAplicarDebidaDiligenciaPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    private static FormularioConozca EntradaFormulario(bool esPep = false) => new(
        "Quito",
        new DateOnly(2026, 1, 2),
        "A01",
        "Comercio",
        100,
        200,
        50,
        -1,
        "Ahorros",
        "Persona",
        esPep,
        true,
        true,
        null);

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void SerializaConActorSesionYFechasExplicitas()
    {
        var sesion = new SesionPrueba(Guid.CreateVersion7());
        var resultado = CrearServicioConSesion(sesion).PrepararFormulario(EntradaFormulario());
        Assert.True(resultado.EsExito);
        using var json = JsonDocument.Parse(resultado.Valor);
        Assert.Equal("2026-01-02", json.RootElement.GetProperty("fecha_inicio").GetString());
        Assert.Equal(sesion.UsuarioId.ToString(), json.RootElement.GetProperty("recepcionado_por_usuario_id").GetString());
        Assert.Equal(-1, json.RootElement.GetProperty("patrimonio_centavos").GetInt64());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("conyuge_o_conviviente").ValueKind);
        Assert.Equal(15, json.RootElement.EnumerateObject().Count());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public void RechazaEntradasInvalidasSinExponerDatos()
    {
        var servicio = CrearServicioConSesion(new SesionPrueba(Guid.CreateVersion7()));
        var baseEntrada = EntradaFormulario();
        var invalidos = new[]
        {
            baseEntrada with { CiudadInicio = " " },
            baseEntrada with { IngresoMensualCentavos = -1 },
            baseEntrada with { ActivosCentavos = -1 },
            baseEntrada with { PasivosCentavos = -1 },
            baseEntrada with { AutorizaVerificacion = false },
            baseEntrada with { DeclaracionVeracidad = false },
            baseEntrada with { ConyugeOConviviente = new("secreto", " ") },
        };

        foreach (var entrada in invalidos)
        {
            var resultado = servicio.PrepararFormulario(entrada);
            Assert.True(resultado.EsFallo);
            Assert.DoesNotContain("secreto", resultado.Error.Mensaje, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    public void RechazaSesionNoAutorizada()
    {
        Assert.True(CrearServicioConSesion(new SesionPrueba(Guid.Empty)).PrepararFormulario(EntradaFormulario()).EsFallo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    [Trait("Criterio", "SCRUM-44/CA-5")]
    public async Task FlujoPrincipal_PersonaRegistrada_CreaContraparteConsultaListasRegistraConozcaYPerfila()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaId = SembrarPersona(conexion, "1702000044", esPep: false);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var inicio = await servicio.IniciarDiligencia(new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaId,
            "SOCIO",
            "SIMPLIFICADA",
            "VINCULACION"), ct);

        Assert.True(inicio.EsExito, inicio.EsFallo ? inicio.Error.Mensaje : string.Empty);
        var diligencia = inicio.Valor;
        Assert.False(diligencia.SuspendidaPorCoincidencia);
        Assert.False(diligencia.BloqueaOperaciones);
        Assert.Null(diligencia.Resultado);
        Assert.Equal("IDENTIFICACION", diligencia.Etapa);
        Assert.Equal(new DateOnly(2026, 11, 26), diligencia.Fecha);
        // 5 días término desde 2026-11-26 (jueves), saltando 28/29 nov -> 2026-12-03.
        Assert.Equal(new DateOnly(2026, 12, 3), diligencia.FechaLimiteVerificacion);
        Assert.Equal(4, diligencia.ConsultasListas.Count);
        Assert.All(diligencia.ConsultasListas, static c => Assert.False(c.Coincidencia));

        var factores = ObtenerFactoresSembrados(conexion);
        var calificaciones = factores
            .Select(f => new CalificacionFactorEntrada(f.FactorId, 200_000L, 500_000L))
            .ToArray();

        var registro = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            diligencia.DdId,
            EntradaFormulario(esPep: false),
            "KYC-2026-V1",
            DeclaraConflictoInteres: false,
            ArchivoId: null,
            DeclaracionPep: null,
            calificaciones), ct);

        Assert.True(registro.EsExito, registro.EsFallo ? registro.Error.Mensaje : string.Empty);
        var perfil = registro.Valor;
        Assert.Equal(100_000L, perfil.PuntajeTotalMillonesimas);
        Assert.Equal("BAJO", perfil.NivelRiesgo);
        Assert.Equal("VERIFICACION", perfil.EtapaDiligencia);
        Assert.Equal("CONFORME", perfil.ResultadoDiligencia);
        Assert.Null(perfil.PepId);
        Assert.Equal(4, perfil.Detalles.Count);

        Assert.Equal(
            ("BAJO", 12L),
            conexion.QuerySingle<(string, long)>(
                "SELECT nivel_riesgo_actual, frecuencia_actualizacion_meses FROM pla_contraparte WHERE contraparte_id = @id;",
                new { id = diligencia.ContraparteId.ToString("D") }));
        Assert.Equal(
            ("PERSONA_NATURAL", "KYC-2026-V1", 0L),
            conexion.QuerySingle<(string, string, long)>(
                "SELECT tipo, version_formato, declara_conflicto_interes FROM pla_formulario_conozca WHERE formulario_id = @id;",
                new { id = perfil.FormularioId.ToString("D") }));
        Assert.Equal(
            ("VERIFICACION", "CONFORME", 0L),
            conexion.QuerySingle<(string, string, long)>(
                "SELECT etapa, resultado, bloquea_operaciones FROM pla_debida_diligencia WHERE dd_id = @id;",
                new { id = diligencia.DdId.ToString("D") }));
        Assert.Equal(4L, conexion.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_consulta_lista WHERE persona_id = @id AND coincidencia = 0;",
            new { id = personaId.ToString("D") }));
        Assert.Equal(4L, conexion.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_perfil_riesgo_detalle WHERE perfil_riesgo_id = @id;",
            new { id = perfil.PerfilRiesgoId.ToString("D") }));
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-2")]
    [Trait("Criterio", "SCRUM-44/CA-5")]
    public async Task IniciarDiligencia_ConCoincidenciaEnListas_SuspendeDiligenciaBloqueaYTerminaSinConozca()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaId = SembrarPersona(conexion, "1702000045", esPep: false);
        var listaOnuId = conexion.QuerySingle<Guid>("SELECT lista_id FROM pla_lista_control WHERE fuente = 'ONU' LIMIT 1;");
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var inicio = await servicio.IniciarDiligencia(new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaId,
            "PROVEEDOR",
            "REFORZADA",
            "VINCULACION",
            ConsultasListas: [new ConsultaListaEntrada(listaOnuId, Coincidencia: true)]), ct);

        Assert.True(inicio.EsExito, inicio.EsFallo ? inicio.Error.Mensaje : string.Empty);
        var diligencia = inicio.Valor;
        Assert.True(diligencia.SuspendidaPorCoincidencia);
        Assert.True(diligencia.BloqueaOperaciones);
        Assert.Equal("NO_CONFORME", diligencia.Resultado);
        Assert.False(string.IsNullOrWhiteSpace(diligencia.AvisoOficial));
        Assert.Single(diligencia.ConsultasListas, c => c.ListaId == listaOnuId && c.Coincidencia);

        Assert.Equal(1L, conexion.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pla_consulta_lista WHERE persona_id = @id AND coincidencia = 1;",
            new { id = personaId.ToString("D") }));
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_formulario_conozca;"));
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_perfil_riesgo;"));

        var factores = ObtenerFactoresSembrados(conexion);
        var rechazoConozca = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            diligencia.DdId,
            EntradaFormulario(),
            "KYC-2026-V1",
            false,
            null,
            null,
            factores.Select(f => new CalificacionFactorEntrada(f.FactorId, 200_000L, 200_000L)).ToArray()), ct);

        Assert.True(rechazoConozca.EsFallo);
        Assert.Equal("E-PLA-DILIGENCIA-BLOQUEADA", rechazoConozca.Error.Codigo);
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    [Trait("Criterio", "SCRUM-44/CA-5")]
    public async Task FlujoPepYReforzada_ExigeDeclaracionPepYCalculaPerfilAlto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaPepId = SembrarPersona(conexion, "1702000046", esPep: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var rechazoSimplificada = await servicio.IniciarDiligencia(new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaPepId,
            "DIGNATARIO",
            "SIMPLIFICADA",
            "NOMBRAMIENTO"), ct);
        Assert.True(rechazoSimplificada.EsFallo);
        Assert.Equal("E-PLA-DILIGENCIA-REFORZADA-REQUERIDA", rechazoSimplificada.Error.Codigo);

        var inicio = await servicio.IniciarDiligencia(new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaPepId,
            "DIGNATARIO",
            "REFORZADA",
            "NOMBRAMIENTO",
            DiasProrrogaUafe: 3), ct);
        Assert.True(inicio.EsExito, inicio.EsFallo ? inicio.Error.Mensaje : string.Empty);
        // 8 días término desde 2026-11-26 (jueves) -> 2026-12-08 (martes).
        Assert.Equal(new DateOnly(2026, 12, 8), inicio.Valor.FechaLimiteVerificacion);

        var factores = ObtenerFactoresSembrados(conexion);
        var calificacionesAltas = factores
            .Select(f => new CalificacionFactorEntrada(f.FactorId, 900_000L, 800_000L))
            .ToArray();

        var rechazoSinPep = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            inicio.Valor.DdId,
            EntradaFormulario(esPep: true),
            "KYC-2026-V1",
            DeclaraConflictoInteres: true,
            ArchivoId: null,
            DeclaracionPep: null,
            calificacionesAltas), ct);
        Assert.True(rechazoSinPep.EsFallo);
        Assert.Equal("E-PLA-PEP-DECLARACION-REQUERIDA", rechazoSinPep.Error.Codigo);

        var registro = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            inicio.Valor.DdId,
            EntradaFormulario(esPep: true),
            "KYC-2026-V1",
            DeclaraConflictoInteres: true,
            ArchivoId: null,
            new DeclaracionPepEntrada(
                "PEP_NACIONAL",
                "Concejal",
                "Gobierno Autónomo",
                "Remuneración pública y ahorros declarados",
                new DateOnly(2025, 5, 1),
                null,
                "Cónyuge"),
            calificacionesAltas), ct);

        Assert.True(registro.EsExito, registro.EsFallo ? registro.Error.Mensaje : string.Empty);
        Assert.NotNull(registro.Valor.PepId);
        Assert.Equal(720_000L, registro.Valor.PuntajeTotalMillonesimas);
        Assert.Equal("ALTO", registro.Valor.NivelRiesgo);
        Assert.Equal(
            ("PEP_NACIONAL", oficial.UsuarioId.ToString("D"), "Cónyuge"),
            conexion.QuerySingle<(string, string, string)>(
                "SELECT categoria, aprobado_por, relacionados FROM pla_declaracion_pep WHERE pep_id = @id;",
                new { id = registro.Valor.PepId!.Value.ToString("D") }));
        Assert.Equal(
            "ALTO",
            conexion.QuerySingle<string>(
                "SELECT nivel_riesgo_actual FROM pla_contraparte WHERE contraparte_id = @id;",
                new { id = inicio.Valor.ContraparteId.ToString("D") }));
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-4")]
    [Trait("Criterio", "SCRUM-44/CA-5")]
    public async Task ComandosRepetidos_DevuelvenResultadoOriginalYRechazanConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaId = SembrarPersona(conexion, "1702000047", esPep: false);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var cmdInicio = new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaId,
            "EMPLEADO",
            "REFORZADA",
            "VINCULACION");

        var inicio1 = await servicio.IniciarDiligencia(cmdInicio, ct);
        var inicio2 = await servicio.IniciarDiligencia(cmdInicio, ct);
        Assert.True(inicio1.EsExito);
        Assert.True(inicio2.EsExito);
        Assert.Equal(inicio1.Valor.DdId, inicio2.Valor.DdId);
        Assert.Equal(inicio1.Valor.ContraparteId, inicio2.Valor.ContraparteId);
        Assert.Equal(1L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_debida_diligencia;"));
        Assert.Equal(4L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_consulta_lista;"));

        var conflictoInicio = await servicio.IniciarDiligencia(cmdInicio with { Disparador = "OTRO" }, ct);
        Assert.True(conflictoInicio.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoInicio.Error.Codigo);

        var factores = ObtenerFactoresSembrados(conexion);
        var cmdConozca = new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            inicio1.Valor.DdId,
            EntradaFormulario(),
            "KYC-2026-V1",
            false,
            null,
            null,
            factores.Select(f => new CalificacionFactorEntrada(f.FactorId, 500_000L, 1_000_000L)).ToArray());

        var conozca1 = await servicio.RegistrarConozca(cmdConozca, ct);
        var conozca2 = await servicio.RegistrarConozca(cmdConozca, ct);
        Assert.True(conozca1.EsExito);
        Assert.True(conozca2.EsExito);
        Assert.Equal(conozca1.Valor.FormularioId, conozca2.Valor.FormularioId);
        Assert.Equal(conozca1.Valor.PerfilRiesgoId, conozca2.Valor.PerfilRiesgoId);
        Assert.Equal(1L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_formulario_conozca;"));
        Assert.Equal(1L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_perfil_riesgo;"));

        var conflictoConozca = await servicio.RegistrarConozca(cmdConozca with { VersionFormato = "KYC-2026-V2" }, ct);
        Assert.True(conflictoConozca.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoConozca.Error.Codigo);
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    public async Task AutorizacionYReglasNormativas_RechazanSinPermisoOSimplificadaParaRiesgoMedioOAlto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var cajero = SembrarUsuario(conexion, IdRolCajero, concederPermiso: false, "1701000090");
        var personaId = SembrarPersona(conexion, "1702000048", esPep: false);
        var servicio = CrearServicio();

        var comandoSinSesion = new IniciarDiligenciaComando(Guid.CreateVersion7(), personaId, "SOCIO", "SIMPLIFICADA", "VINCULACION");
        Assert.Equal("E-SEG-SESION", (await servicio.IniciarDiligencia(comandoSinSesion, ct)).Error.Codigo);

        using (EstablecerSesion(cajero))
        {
            Assert.Equal("E-SEG-PERMISO", (await servicio.IniciarDiligencia(comandoSinSesion, ct)).Error.Codigo);
        }

        using var contextoOficial = EstablecerSesion(oficial);
        var inicio = await servicio.IniciarDiligencia(comandoSinSesion, ct);
        Assert.True(inicio.EsExito);

        var factores = ObtenerFactoresSembrados(conexion);
        var conozcaRiesgoMedio = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            inicio.Valor.DdId,
            EntradaFormulario(),
            "KYC-2026-V1",
            false,
            null,
            null,
            factores.Select(f => new CalificacionFactorEntrada(f.FactorId, 600_000L, 600_000L)).ToArray()), ct);
        Assert.True(conozcaRiesgoMedio.EsFallo);
        Assert.Equal("E-PLA-DILIGENCIA-REFORZADA-REQUERIDA", conozcaRiesgoMedio.Error.Codigo);
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_formulario_conozca;"));
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_perfil_riesgo;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    [Trait("Criterio", "SCRUM-44/CA-5")]
    public async Task DisparadoresDeIntegridad_ProtegenTablasPlaYTraducenCodigosE()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaId = SembrarPersona(conexion, "1702000049", esPep: false);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var inicio = await servicio.IniciarDiligencia(new IniciarDiligenciaComando(
            Guid.CreateVersion7(),
            personaId,
            "SOCIO",
            "REFORZADA",
            "VINCULACION"), ct);
        Assert.True(inicio.EsExito);
        var factores = ObtenerFactoresSembrados(conexion);
        var conozca = await servicio.RegistrarConozca(new RegistrarConozcaComando(
            Guid.CreateVersion7(),
            inicio.Valor.DdId,
            EntradaFormulario(),
            "KYC-2026-V1",
            false,
            null,
            null,
            factores.Select(f => new CalificacionFactorEntrada(f.FactorId, 200_000L, 500_000L)).ToArray()), ct);
        Assert.True(conozca.EsExito);

        var traductor = new TraductorErrores();
        using var cnActiva = CrearFabrica().Abrir();

        var exInmutable = Assert.Throws<SqliteException>(() => cnActiva.Execute(
            "UPDATE pla_formulario_conozca SET version_formato = 'ALTERADA' WHERE formulario_id = @id;",
            new { id = conozca.Valor.FormularioId.ToString("D") }));
        Assert.Equal("E-DAT-002", traductor.Traducir(exInmutable).Codigo);

        var exCorte = Assert.Throws<SqliteException>(() => cnActiva.Execute(
            "UPDATE pla_perfil_riesgo SET puntaje_total = 0 WHERE perfil_riesgo_id = @id;",
            new { id = conozca.Valor.PerfilRiesgoId.ToString("D") }));
        Assert.Equal("E-DAT-005", traductor.Traducir(exCorte).Codigo);

        var exBorrado = Assert.Throws<SqliteException>(() => cnActiva.Execute(
            "DELETE FROM pla_debida_diligencia WHERE dd_id = @id;",
            new { id = inicio.Valor.DdId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exBorrado).Codigo);

        var exActor = Assert.Throws<SqliteException>(() => cnActiva.Execute(
            """
            INSERT INTO pla_debida_diligencia (
                dd_id, contraparte_id, tipo, etapa, fecha_limite_verificacion, bloquea_operaciones,
                disparador, medidas, fecha, resultado, analista_id
            ) VALUES (
                @ddId, @contraparteId, 'REFORZADA', 'IDENTIFICACION', '2026-12-03', 0,
                'MANUAL', 'Medidas', '2026-11-26', NULL, @otroUsuario
            );
            """,
            new
            {
                ddId = Guid.CreateVersion7().ToString("D"),
                contraparteId = inicio.Valor.ContraparteId.ToString("D"),
                otroUsuario = SesionActual.UsuarioSistemaId.ToString("D"),
            }));
        Assert.Equal("E-SEG-001", traductor.Traducir(exActor).Codigo);
        AssertCadenaIntegra(cnActiva);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-44/CA-1")]
    [Trait("Criterio", "SCRUM-44/CA-2")]
    [Trait("Criterio", "SCRUM-44/CA-3")]
    [Trait("Criterio", "SCRUM-44/CA-4")]
    public async Task GrpcYModulo_EjecutanIniciarDiligenciaYRegistrarConozcaDeExtremoAExtremo()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var personaId = SembrarPersona(conexion, "1702000050", esPep: false);
        using var contexto = EstablecerSesion(oficial);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        var modulos = RegistroServicios.Registrar(servicios, configuracion);
        Assert.Contains(modulos, static m => m is ModuloPrevencionDeLavado);
        servicios.AddSingleton(CrearFabrica());
        await using var proveedor = servicios.BuildServiceProvider();
        await using var alcance = proveedor.CreateAsyncScope();
        var grpc = ActivatorUtilities.CreateInstance<PrevencionDeLavadoGrpc>(alcance.ServiceProvider);
        var llamada = new ContextoGrpcPrueba(ct);

        var solIniciar = CrearContratoPrevencionLavado(
            "PrevencionLavado.IniciarDiligenciaSolicitud",
            ("comando_id", CrearContratoPrevencionLavado("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("persona_id", personaId.ToString("D")),
            ("disparador", "VINCULACION"));
        EstablecerEnum(solIniciar, "tipo_rol", 1); // SOCIO
        EstablecerEnum(solIniciar, "tipo_diligencia", 1); // SIMPLIFICADA

        var respIniciar = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.IniciarDiligencia), solIniciar, llamada);
        Assert.True(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(respIniciar, "exito"));
        var ddId = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respIniciar, "dd_id");
        Assert.True(Guid.TryParseExact(ddId, "D", out _));
        Assert.Equal("2026-12-03", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respIniciar, "fecha_limite_verificacion"));

        var form = CrearContratoPrevencionLavado(
            "PrevencionLavado.DatosFormularioConozcaContrato",
            ("ciudad_inicio", "Quito"),
            ("fecha_inicio", "2026-11-26"),
            ("codigo_ciiu", "G4711"),
            ("actividad_economica", "Comercio"),
            ("ingreso_mensual", CrearContratoPrevencionLavado("Comun.Dinero", ("centavos", 150_000L))),
            ("activos", CrearContratoPrevencionLavado("Comun.Dinero", ("centavos", 500_000L))),
            ("pasivos", CrearContratoPrevencionLavado("Comun.Dinero", ("centavos", 100_000L))),
            ("patrimonio", CrearContratoPrevencionLavado("Comun.Dinero", ("centavos", 400_000L))),
            ("origen_fondos", "Actividad comercial"),
            ("beneficiario_final", "Titular"),
            ("es_pep", false),
            ("autoriza_verificacion", true),
            ("declaracion_veracidad", true),
            ("version_formato", "KYC-2026-V1"));

        var solConozca = CrearContratoPrevencionLavado(
            "PrevencionLavado.RegistrarConozcaSolicitud",
            ("comando_id", CrearContratoPrevencionLavado("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("dd_id", ddId),
            ("formulario", form));
        var listaCalif = (System.Collections.IList)solConozca.Descriptor.FindFieldByName("calificaciones_factores").Accessor.GetValue(solConozca);
        foreach (var factor in ObtenerFactoresSembrados(conexion))
        {
            listaCalif.Add(CrearContratoPrevencionLavado(
                "PrevencionLavado.CalificacionFactorRiesgoEntrada",
                ("factor_id", factor.FactorId.ToString("D")),
                ("probabilidad", CrearContratoPrevencionLavado("Comun.Tasa", ("millonesimas", 200_000L))),
                ("impacto", CrearContratoPrevencionLavado("Comun.Tasa", ("millonesimas", 500_000L)))));
        }

        var respConozca = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.RegistrarConozca), solConozca, llamada);
        Assert.True(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(respConozca, "exito"));
        Assert.Equal("BAJO", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respConozca, "nivel_riesgo"));
        Assert.Equal(100_000L, ServicioDefinirProductoDeAhorroPruebas.LeerCampo<long>(respConozca, "puntaje_total_millonesimas"));
        Assert.Equal("CONFORME", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respConozca, "resultado_diligencia"));
        AssertCadenaIntegra(conexion);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioAplicarDebidaDiligencia CrearServicio()
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        return new ServicioAplicarDebidaDiligencia(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ContraparteRepositorio(),
            new ParametrosVigentes(new ConsultaSql(fabrica)),
            TimeProvider.System);
    }

    private ServicioAplicarDebidaDiligencia CrearServicioConSesion(ISesion sesion)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        return new ServicioAplicarDebidaDiligencia(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new ContraparteRepositorio(),
            new ParametrosVigentes(new ConsultaSql(fabrica)),
            TimeProvider.System);
    }

    private static Guid SembrarPersona(SqliteConnection conexion, string identificacion, bool esPep)
    {
        var personaId = Guid.CreateVersion7();
        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, es_pep, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Persona', 'Prueba',
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, @esPep, 0, '2026-11-26T00:00:00Z'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                esPep = esPep ? 1L : 0L,
            });
        return personaId;
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection conexion,
        Guid rolId,
        bool concederPermiso,
        string identificacion = "1701000044")
    {
        var usuario = new UsuarioSembrado(Guid.CreateVersion7(), Guid.CreateVersion7());
        var personaId = Guid.CreateVersion7();

        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Oficial', 'Cumplimiento',
                '1988-03-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-11-26T00:00:00Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'oficial.' || @identificacion, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @inicio, '127.0.0.1', 'QA', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuario.UsuarioId.ToString("D"),
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                inicio = AhoraUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            });

        if (concederPermiso)
        {
            conexion.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new
                {
                    rolId = rolId.ToString("D"),
                    permiso = ServicioAplicarDebidaDiligencia.PermisoAplicar,
                });
        }

        return usuario;
    }

    private static (Guid FactorId, long Peso)[] ObtenerFactoresSembrados(SqliteConnection conexion)
    {
        ManejadoresDeTipo.Registrar();
        return conexion.Query<(Guid, long)>(
            "SELECT factor_id, peso FROM pla_factor_riesgo WHERE metodologia_version = 1 ORDER BY dimension ASC;")
            .ToArray();
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(
            usuario.UsuarioId,
            "oficial.cumplimiento",
            usuario.SesionId,
            [ServicioAplicarDebidaDiligencia.RolPermitido]);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private static IMessage CrearContratoPrevencionLavado(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato(nombre, valores);

    private static void EstablecerEnum(IMessage mensaje, string campo, int valor)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo);
        descriptor.Accessor.SetValue(mensaje, Enum.ToObject(descriptor.EnumType.ClrType, valor));
    }

    private static async Task<IMessage> InvocarGrpc(
        PrevencionDeLavadoGrpc grpc,
        string metodoNombre,
        IMessage solicitud,
        ServerCallContext llamada)
    {
        var metodo = typeof(PrevencionDeLavadoGrpc).GetMethod(metodoNombre)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, llamada])!;
        return (IMessage)await tarea;
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId);

    private sealed class SesionPrueba(Guid usuarioId) : ISesion
    {
        public Guid? UsuarioId => usuarioId;
        public string? NombreUsuario => null;
        public Guid? SesionId => null;
        public IReadOnlyList<string> Roles => [];
        public bool Autenticada => true;
        public bool EsSistema => false;
        public IDisposable AmbitoSistema() => throw new NotSupportedException();
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.prevencion_lavado.v1.ServicioPrevencionDeLavado/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
