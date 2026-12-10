using System.Reflection;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Territorio;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-33")]
public sealed class ServicioMantenerDivisionTerritorialYTiposDeRelacionPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string Instante = "2026-12-05T15:00:00.000Z";

    private const int TipoParroquiaUrbana = 1;
    private const int TipoParroquiaRural = 2;

    public ServicioMantenerDivisionTerritorialYTiposDeRelacionPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-1")]
    [Trait("Criterio", "SCRUM-33/CA-3")]
    public async Task MantenerYListarPorGrpc_ProvinciasCantonesParroquiasYTiposRelacion_PersisteActualizaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.territorio", "1710003301", concederPermiso: true);
        var tiposIniciales = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_tipo_relacion;");
        var eventosIniciales = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");

        var grpc = CrearGrpc();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");
        var callContext = new ContextoGrpcPrueba(ct);

        // 1. Registrar provincia, cantón, parroquias (urbana y rural) y tipo de relación por gRPC.
        var respProv = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudProvincia(Guid.CreateVersion7(), "17", "Pichincha"),
            callContext);
        AssertExitoGrpc(respProv);
        Assert.Equal(ServicioMantenerDivisionTerritorialYTiposDeRelacion.TablaProvincia, LeerTexto(respProv, "tabla"));
        Assert.Equal("17", LeerTexto(respProv, "registro_id"));
        Assert.Equal("Pichincha", LeerTexto(LeerSubmensaje(respProv, "provincia"), "nombre"));

        var respCanton = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudCanton(Guid.CreateVersion7(), "1701", "17", "Quito"),
            callContext);
        AssertExitoGrpc(respCanton);
        Assert.Equal(ServicioMantenerDivisionTerritorialYTiposDeRelacion.TablaCanton, LeerTexto(respCanton, "tabla"));
        Assert.Equal("1701", LeerTexto(respCanton, "registro_id"));

        var respParroquiaUrbana = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudParroquia(Guid.CreateVersion7(), "170150", "1701", "Iñaquito", TipoParroquiaUrbana),
            callContext);
        AssertExitoGrpc(respParroquiaUrbana);
        Assert.Equal(ServicioMantenerDivisionTerritorialYTiposDeRelacion.TablaParroquia, LeerTexto(respParroquiaUrbana, "tabla"));

        var respParroquiaRural = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudParroquia(Guid.CreateVersion7(), "170155", "1701", "Alangasí", TipoParroquiaRural),
            callContext);
        AssertExitoGrpc(respParroquiaRural);

        var respTipoRel = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudTipoRelacion(Guid.CreateVersion7(), string.Empty, "tutor_legal", 2),
            callContext);
        AssertExitoGrpc(respTipoRel);
        Assert.Equal(ServicioMantenerDivisionTerritorialYTiposDeRelacion.TablaTipoRelacion, LeerTexto(respTipoRel, "tabla"));
        var tipoRelDto = LeerSubmensaje(respTipoRel, "tipo_relacion");
        var tipoRelId = LeerTexto(tipoRelDto, "tipo_relacion_id");
        Assert.True(Guid.TryParseExact(tipoRelId, "D", out var tipoGuid) && tipoGuid.Version == 7);
        Assert.Equal("TUTOR_LEGAL", LeerTexto(tipoRelDto, "codigo"));
        Assert.Equal(2, LeerInt(tipoRelDto, "grado_maximo"));

        // 2. Actualizar provincia, cantón, parroquia y tipo de relación existente.
        var respProvAct = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudProvincia(Guid.CreateVersion7(), "17", "Provincia de Pichincha"),
            callContext);
        AssertExitoGrpc(respProvAct);
        Assert.Equal("Provincia de Pichincha", LeerTexto(LeerSubmensaje(respProvAct, "provincia"), "nombre"));

        var respTipoAct = await InvocarMantenerAsync(
            grpc,
            CrearSolicitudTipoRelacion(Guid.CreateVersion7(), tipoRelId, "TUTOR_AUTORIZADO", 3),
            callContext);
        AssertExitoGrpc(respTipoAct);
        Assert.Equal("TUTOR_AUTORIZADO", LeerTexto(LeerSubmensaje(respTipoAct, "tipo_relacion"), "codigo"));
        Assert.Equal(3, LeerInt(LeerSubmensaje(respTipoAct, "tipo_relacion"), "grado_maximo"));

        // 3. Verificar consulta gRPC filtrada y completa.
        var listadoCompleto = await InvocarListarAsync(
            grpc,
            CrearContrato("ControlAcceso.ListarDivisionTerritorialYTiposRelacionSolicitud", ("provincia_id", string.Empty), ("canton_id", string.Empty)),
            callContext);
        AssertExitoGrpc(listadoCompleto);
        Assert.Single(LeerLista(listadoCompleto, "provincias"));
        Assert.Single(LeerLista(listadoCompleto, "cantones"));
        Assert.Equal(2, LeerLista(listadoCompleto, "parroquias").Length);
        Assert.Equal((int)tiposIniciales + 1, LeerLista(listadoCompleto, "tipos_relacion").Length);

        var listadoFiltrado = await InvocarListarAsync(
            grpc,
            CrearContrato("ControlAcceso.ListarDivisionTerritorialYTiposRelacionSolicitud", ("provincia_id", "99"), ("canton_id", "1701")),
            callContext);
        AssertExitoGrpc(listadoFiltrado);
        Assert.Empty(LeerLista(listadoFiltrado, "cantones"));
        Assert.Equal(2, LeerLista(listadoFiltrado, "parroquias").Length);

        // 4. Verificar persistencia exacta y bitácora encadenada atribuida a la sesión del admin.
        Assert.Equal("Provincia de Pichincha", cn.ExecuteScalar<string>(
            "SELECT nombre FROM reg_provincia WHERE provincia_id = '17';"));
        Assert.Equal(("17", "Quito"), cn.QuerySingle<(string, string)>(
            "SELECT provincia_id, nombre FROM reg_canton WHERE canton_id = '1701';"));
        Assert.Equal(("1701", "Alangasí", "RURAL"), cn.QuerySingle<(string, string, string)>(
            "SELECT canton_id, nombre, tipo FROM reg_parroquia WHERE parroquia_id = '170155';"));
        Assert.Equal(("TUTOR_AUTORIZADO", 3L), cn.QuerySingle<(string, long)>(
            "SELECT codigo, grado_maximo FROM per_tipo_relacion WHERE tipo_relacion_id = @id;",
            new { id = tipoRelId }));

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        Assert.True(cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;") > eventosIniciales);
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_provincia' AND accion = 'INSERT' AND sesion_usuario_id = @sid;",
            new { sid = admin.SesionId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_provincia' AND accion = 'UPDATE' AND sesion_usuario_id = @sid;",
            new { sid = admin.SesionId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'per_tipo_relacion' AND accion = 'UPDATE' AND sesion_usuario_id = @sid;",
            new { sid = admin.SesionId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-1")]
    [Trait("Criterio", "SCRUM-33/CA-3")]
    public async Task MantenerTerritorio_ReferenciasInexistentesOCodigoDuplicado_RechazaSinMutacion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.valid", "1710003302", concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        // 1. Cantón sin provincia existente.
        var cantonSinProv = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new CantonEntrada("0901", "09", "Guayaquil")),
            ct);
        VerificarRechazo(cantonSinProv, "E-REG-PROVINCIA-NO-ENCONTRADA");

        // 2. Parroquia sin cantón existente.
        var parroquiaSinCanton = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new ParroquiaEntrada("090150", "0901", "Tarqui", "URBANA")),
            ct);
        VerificarRechazo(parroquiaSinCanton, "E-REG-CANTON-NO-ENCONTRADO");

        // 3. Tipo de relación duplicado respecto a la semilla (CONYUGE).
        var tipoDuplicado = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new TipoRelacionEntrada(null, "conyuge", 1)),
            ct);
        VerificarRechazo(tipoDuplicado, "E-PER-TIPO-RELACION-DUPLICADO");

        // 4. Actualización de tipo de relación inexistente.
        var tipoInexistente = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new TipoRelacionEntrada(Guid.CreateVersion7(), "NUEVO", 1)),
            ct);
        VerificarRechazo(tipoInexistente, "E-PER-TIPO-RELACION-NO-ENCONTRADO");

        // 5. Elemento nulo y ComandoId no v7.
        var sinElemento = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), null),
            ct);
        VerificarRechazo(sinElemento, "E-REG-CATALOGO-ELEMENTO");

        var comandoNoV7 = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.NewGuid(), new ProvinciaEntrada("09", "Guayas")),
            ct);
        VerificarRechazo(comandoNoV7, "E-COM-COMANDO-ID");

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_provincia;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_canton;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_parroquia;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-2")]
    [Trait("Criterio", "SCRUM-33/CA-3")]
    public async Task MantenerTerritorio_ComandoRepetidoYConflicto_CumpleIdempotenciaSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var admin = SembrarUsuario(cn, RolAdminId, "admin.idem", "1710003303", concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(admin, "ADMINISTRADOR_SISTEMA");

        // Sembrar provincia y cantón para probar todas las tablas.
        Assert.True((await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new ProvinciaEntrada("01", "Azuay")), ct)).Exito);
        Assert.True((await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(Guid.CreateVersion7(), new CantonEntrada("0101", "01", "Cuenca")), ct)).Exito);

        var cmdParroquia = Guid.CreateVersion7();
        var entradaParroquia = new ParroquiaEntrada("010150", "0101", "El Sagrario", "URBANA");
        var respParroquia1 = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdParroquia, entradaParroquia), ct);
        Assert.True(respParroquia1.Exito, respParroquia1.Error?.Mensaje);

        var cmdTipo = Guid.CreateVersion7();
        var entradaTipo = new TipoRelacionEntrada(null, "APODERADO", 1);
        var respTipo1 = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdTipo, entradaTipo), ct);
        Assert.True(respTipo1.Exito, respTipo1.Error?.Mensaje);

        var eventosTrasOriginal = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;");
        var tiposTrasOriginal = cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_tipo_relacion;");

        // Repetición idempotente exacta.
        var respParroquia2 = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdParroquia, entradaParroquia), ct);
        Assert.True(respParroquia2.Exito);
        Assert.Equal(respParroquia1.Datos, respParroquia2.Datos);

        var respTipo2 = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdTipo, entradaTipo), ct);
        Assert.True(respTipo2.Exito);
        Assert.Equal(respTipo1.Datos, respTipo2.Datos);

        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_parroquia;"));
        Assert.Equal(tiposTrasOriginal, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_tipo_relacion;"));
        Assert.Equal(eventosTrasOriginal, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));

        // Conflicto de idempotencia: mismo ComandoId con datos distintos (misma tabla o distinta tabla).
        var conflictoMismaTabla = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdParroquia, new ParroquiaEntrada("010150", "0101", "Otro Nombre", "URBANA")),
            ct);
        VerificarRechazo(conflictoMismaTabla, "E-COM-IDEMPOTENCIA-CONFLICTO");

        var conflictoOtraTabla = await servicio.MantenerTerritorioParaServicio(
            new MantenerTerritorioComando(cmdTipo, new ProvinciaEntrada("02", "Bolívar")),
            ct);
        VerificarRechazo(conflictoOtraTabla, "E-COM-IDEMPOTENCIA-CONFLICTO");

        Assert.Equal(eventosTrasOriginal, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-1")]
    [Trait("Criterio", "SCRUM-33/CA-3")]
    public async Task MantenerYListar_SinSesionOSinPermiso_RechazaConErrorEsperado()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        var adminSinRolVigente = SembrarUsuario(cn, RolAdminId, "admin.sinpermiso", "1710003304", concederPermiso: false, rolHasta: "2026-01-02");
        var cajero = SembrarUsuario(cn, RolCajeroId, "cajero.territorio", "1710003305", concederPermiso: false);
        var auditor = SembrarUsuario(cn, RolAuditorId, "auditor.territorio", "1710003306", concederPermiso: false);
        var servicio = CrearServicio();
        var comando = new MantenerTerritorioComando(Guid.CreateVersion7(), new ProvinciaEntrada("17", "Pichincha"));

        // 1. Sin sesión activa -> E-SEG-SESION.
        VerificarRechazo(await servicio.MantenerTerritorioParaServicio(comando, ct), "E-SEG-SESION");
        VerificarRechazo(await servicio.ConsultarDivisionTerritorialYTiposParaServicio(ct: ct), "E-SEG-SESION");

        // 2. Sesión técnica del sistema -> E-SEG-SESION.
        using (new SesionActual().AmbitoSistema())
        {
            VerificarRechazo(await servicio.MantenerTerritorioParaServicio(comando, ct), "E-SEG-SESION");
        }

        // 3. Administrador sin asignación de rol vigente en la fecha operativa -> E-SEG-PERMISO-DENEGADO.
        using (EstablecerSesion(adminSinRolVigente, "ADMINISTRADOR_SISTEMA"))
        {
            VerificarRechazo(await servicio.MantenerTerritorioParaServicio(comando, ct), "E-SEG-PERMISO-DENEGADO");
            VerificarRechazo(await servicio.ConsultarDivisionTerritorialYTiposParaServicio(ct: ct), "E-SEG-PERMISO-DENEGADO");
        }

        // 4. Cajero y Auditor -> E-SEG-PERMISO-DENEGADO.
        using (EstablecerSesion(cajero, "CAJERO"))
        {
            VerificarRechazo(await servicio.MantenerTerritorioParaServicio(comando, ct), "E-SEG-PERMISO-DENEGADO");
        }

        using (EstablecerSesion(auditor, "AUDITOR"))
        {
            VerificarRechazo(await servicio.MantenerTerritorioParaServicio(comando, ct), "E-SEG-PERMISO-DENEGADO");
        }

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_provincia;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-1")]
    [Trait("Criterio", "SCRUM-33/CA-3")]
    public async Task DisparadoresNoDelete_EliminarEnTablasTerritorioOTipoRelacion_RechazaConDat001YMantieneBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Centro', 'URBANA');
            """);

        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);

        (string Tabla, string SqlDelete)[] casos =
        [
            ("reg_provincia", "DELETE FROM reg_provincia WHERE provincia_id = '17';"),
            ("reg_canton", "DELETE FROM reg_canton WHERE canton_id = '1701';"),
            ("reg_parroquia", "DELETE FROM reg_parroquia WHERE parroquia_id = '170150';"),
            ("per_tipo_relacion", "DELETE FROM per_tipo_relacion WHERE codigo = 'CONYUGE';"),
        ];

        foreach (var caso in casos)
        {
            var respuesta = await ejecutor.EjecutarParaServicio<string>(
                Guid.CreateVersion7(),
                "ControlAcceso.PruebaCandadoNoDelete",
                caso.Tabla,
                async (tx, token) =>
                {
                    await tx.Conexion.ExecuteAsync(new CommandDefinition(
                        caso.SqlDelete,
                        transaction: tx.Transaccion,
                        cancellationToken: token));
                    return new SalidaComando<string>(caso.Tabla, caso.Tabla);
                },
                ct: ct);

            VerificarRechazo(respuesta, CodigosError.Dat001);
            Assert.DoesNotContain(caso.Tabla, respuesta.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_provincia WHERE provincia_id = '17';"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_canton WHERE canton_id = '1701';"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM reg_parroquia WHERE parroquia_id = '170150';"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM per_tipo_relacion WHERE codigo = 'CONYUGE';"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-33/CA-1")]
    public void ModuloSeguridadYAdministracion_RegistraServicioYResuelveGrpcPorDI()
    {
        var servicios = new ServiceCollection();
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();

        servicios.AddLogging();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddScoped<ITraductorErrores, TraductorErrores>();
        servicios.AddSingleton(_ => CrearFabrica());
        servicios.AddScoped<ConsultaSql>();
        servicios.AddScoped<IParametrosVigentes, ParametrosVigentes>();
        servicios.AddScoped<SICAFIN.Aplicacion.Puertos.IUnidadDeTrabajo>(sp =>
            new UnidadDeTrabajo(sp.GetRequiredService<FabricaConexiones>(), sp.GetRequiredService<ITraductorErrores>(), TimeProvider.System));
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton<IRepositorioValidacionSesion>(sp => new RepositorioValidacionSesion(sp.GetRequiredService<FabricaConexiones>()));
        servicios.AddSingleton(Options.Create(new OpcionesSeguridad()));
        servicios.AddSingleton<ValidadorSesion>();
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        servicios.AddScoped<SeguridadYAdministracionGrpc>();

        using var proveedor = servicios.BuildServiceProvider(validateScopes: true);
        using var scope = proveedor.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioMantenerDivisionTerritorialYTiposDeRelacion>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SeguridadYAdministracionGrpc>());
    }

    private ServicioMantenerDivisionTerritorialYTiposDeRelacion CrearServicio()
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioMantenerDivisionTerritorialYTiposDeRelacion(
            ejecutor,
            uow,
            new ProvinciaRepositorio(),
            new CantonRepositorio(),
            new ParroquiaRepositorio(),
            new TipoRelacionRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor);
    }

    private SeguridadYAdministracionGrpc CrearGrpc()
    {
        var fabrica = CrearFabrica();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var sesion = new SesionActual();
        var sesionRepo = new SesionUsuarioRepositorio();
        var usuarioRepo = new UsuarioRepositorio(consultas);
        var institucionRepo = new InstitucionRepositorio();
        var oficinaRepo = new OficinaRepositorio();
        var vinculoRepo = new VinculoComunRepositorio();

        var servicioDivision = CrearServicio();
        var derivador = new DerivadorClaves();

        return new SeguridadYAdministracionGrpc(
            new ServicioIniciarSesion(uow, usuarioRepo, sesionRepo, derivador, sesion, TimeProvider.System, 5),
            new ServicioAdministrarUsuariosYRoles(
                uow,
                usuarioRepo,
                new RolRepositorio(),
                new SuplenciaRolRepositorio(),
                sesionRepo,
                new ParametrosVigentes(consultas),
                derivador,
                sesion,
                TimeProvider.System,
                traductor),
            new ServicioDesbloquearODarDeBajaAUnUsuario(uow, usuarioRepo, sesion, traductor, TimeProvider.System),
            new ServicioConfigurarInstitucionYOficinas(uow, institucionRepo, oficinaRepo, vinculoRepo, sesionRepo, sesion, traductor),
            new ServicioMantenerCatalogosExternos(uow, new EnteReguladorRepositorio(), new CatalogoExternoRepositorio(), new JerarquiaNormativaRepositorio(), new PoliticaRetencionRepositorio(), sesionRepo, sesion, traductor),
            new ServicioConfigurarCajasYTiposDeTransaccion(uow, new CajaRepositorio(), new TipoTransaccionRepositorio(), institucionRepo, oficinaRepo, sesionRepo, sesion, traductor),
            new ValidadorSesion(
                new RepositorioValidacionSesion(fabrica),
                Options.Create(new OpcionesSeguridad()),
                NullLogger<ValidadorSesion>.Instance,
                TimeProvider.System),
            NullLogger<SeguridadYAdministracionGrpc>.Instance,
            consultas,
            servicioDivision);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private static UsuarioSembrado SembrarUsuario(
        SqliteConnection cn,
        string rolId,
        string nombreUsuario,
        string cedula,
        bool concederPermiso,
        string? rolHasta = null)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Admin', 'Territorio',
                '1988-03-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @rolHasta, @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA Territorio', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                rolHasta,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                instante = Instante,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            });

        if (concederPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new
                {
                    rolId,
                    permiso = ServicioMantenerDivisionTerritorialYTiposDeRelacion.PermisoMantenerDivisionTerritorialYTiposDeRelacion,
                });
        }

        return new UsuarioSembrado(usuarioId, sesionId, nombreUsuario);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, string rol) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, [rol]);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo, $"Se esperaba rechazo {codigoEsperado}.");
        Assert.Null(respuesta.Datos);
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private static Task<IMessage> InvocarMantenerAsync(
        SeguridadYAdministracionGrpc grpc,
        IMessage solicitud,
        ServerCallContext context) =>
        InvocarRpcAsync(grpc, "MantenerDivisionTerritorialYTiposRelacion", solicitud, context);

    private static Task<IMessage> InvocarListarAsync(
        SeguridadYAdministracionGrpc grpc,
        IMessage solicitud,
        ServerCallContext context) =>
        InvocarRpcAsync(grpc, "ListarDivisionTerritorialYTiposRelacion", solicitud, context);

    private static async Task<IMessage> InvocarRpcAsync(
        SeguridadYAdministracionGrpc grpc,
        string metodo,
        IMessage solicitud,
        ServerCallContext context)
    {
        var methodInfo = typeof(SeguridadYAdministracionGrpc).GetMethod(metodo)
            ?? throw new InvalidOperationException($"No se encontró el método gRPC {metodo}.");
        var tarea = (Task)methodInfo.Invoke(grpc, [solicitud, context])!;
        await tarea.ConfigureAwait(false);
        return (IMessage)tarea.GetType().GetProperty("Result")!.GetValue(tarea)!;
    }

    private static IMessage CrearSolicitudProvincia(Guid comandoId, string provinciaId, string nombre) =>
        CrearContrato(
            "ControlAcceso.MantenerDivisionTerritorialYTiposRelacionSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("provincia", CrearContrato("ControlAcceso.ProvinciaDatosContrato", ("provincia_id", provinciaId), ("nombre", nombre))));

    private static IMessage CrearSolicitudCanton(Guid comandoId, string cantonId, string provinciaId, string nombre) =>
        CrearContrato(
            "ControlAcceso.MantenerDivisionTerritorialYTiposRelacionSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("canton", CrearContrato("ControlAcceso.CantonDatosContrato", ("canton_id", cantonId), ("provincia_id", provinciaId), ("nombre", nombre))));

    private static IMessage CrearSolicitudParroquia(Guid comandoId, string parroquiaId, string cantonId, string nombre, int tipo) =>
        CrearContrato(
            "ControlAcceso.MantenerDivisionTerritorialYTiposRelacionSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("parroquia", CrearContrato("ControlAcceso.ParroquiaDatosContrato", ("parroquia_id", parroquiaId), ("canton_id", cantonId), ("nombre", nombre), ("tipo", tipo))));

    private static IMessage CrearSolicitudTipoRelacion(Guid comandoId, string tipoRelacionId, string codigo, int gradoMaximo) =>
        CrearContrato(
            "ControlAcceso.MantenerDivisionTerritorialYTiposRelacionSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("tipo_relacion", CrearContrato("ControlAcceso.TipoRelacionDatosContrato", ("tipo_relacion_id", tipoRelacionId), ("codigo", codigo), ("grado_maximo", gradoMaximo))));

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

    private static void AssertExitoGrpc(IMessage respuesta)
    {
        var exito = (bool)respuesta.Descriptor.FindFieldByName("exito").Accessor.GetValue(respuesta)!;
        if (!exito)
        {
            var error = respuesta.Descriptor.FindFieldByName("error").Accessor.GetValue(respuesta) as IMessage;
            var codigo = error?.Descriptor.FindFieldByName("codigo").Accessor.GetValue(error)?.ToString();
            var mensaje = error?.Descriptor.FindFieldByName("mensaje").Accessor.GetValue(error)?.ToString();
            Assert.Fail($"Se esperaba éxito gRPC pero devolvió {codigo}: {mensaje}");
        }
    }

    private static IMessage LeerSubmensaje(IMessage mensaje, string campo) =>
        (IMessage)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static string LeerTexto(IMessage mensaje, string campo) =>
        (string)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static int LeerInt(IMessage mensaje, string campo) =>
        (int)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;

    private static IMessage[] LeerLista(IMessage mensaje, string campo)
    {
        var lista = (System.Collections.IList)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje)!;
        return lista.Cast<IMessage>().ToArray();
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed class ContextoGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.control_acceso.v1.ServicioSeguridadYAdministracion/Prueba";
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
}
