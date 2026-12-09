using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-116")]
public sealed class ServicioRegistrarNormaYObligacionesPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    [Trait("Criterio", "SCRUM-116/CA-5")]
    public async Task RegistrarNorma_FlujoPrincipalCompleto_RegistraNormaArticulosConflictosObligacionesYBitacoraEncadenada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.nor",
            ctx.SesionId,
            [ServicioRegistrarNormaYObligaciones.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioRegistrarNormaYObligaciones>();

        var res = await servicio.RegistrarNorma(new RegistrarNormaComando(
            Guid.CreateVersion7(),
            ctx.EnteSepsId,
            6,
            "RESOLUCION",
            ctx.NormaSuperiorId,
            "Codificación SEPS · Libro I",
            "SEPS-2026-PRU-116",
            "Norma técnica de prueba para cajas de ahorro y comunales",
            FechaHoy,
            FechaHoy,
            null,
            "RO 900 de 26/11/2026",
            "https://www.seps.gob.ec/norma-116",
            Articulos:
            [
                new ArticuloNormaEntrada("Art. 1", "Ámbito expreso para cajas.", "EXPRESO_CAJAS"),
                new ArticuloNormaEntrada("Art. 2", "Integración normativa SFPS.", "INTEGRACION_SFPS"),
            ],
            Conflictos:
            [
                new ConflictoNormativoEntrada(
                    ctx.NormaSuperiorId,
                    "Destino de excedentes",
                    "JERARQUIA",
                    "Prevalece la norma superior según Constitución Art. 425.",
                    null,
                    FechaHoy),
            ],
            Obligaciones:
            [
                new ObligacionReporteEntrada(
                    ctx.EnteSepsId,
                    "REP-CAJA-116",
                    "MENSUAL",
                    15,
                    0,
                    "ZIP_XML_MD5"),
            ]), ct);

        Assert.True(res.Exito);
        Assert.NotNull(res.Datos);
        Assert.Equal("SEPS-2026-PRU-116", res.Datos.Norma.Numero);
        Assert.Equal(2, res.Datos.Articulos.Count);
        Assert.Single(res.Datos.Conflictos);
        Assert.Equal(ctx.NormaSuperiorId, res.Datos.Conflictos[0].NormaPrevaleceId);
        Assert.Single(res.Datos.Obligaciones);
        Assert.Equal("REP-CAJA-116", res.Datos.Obligaciones[0].Codigo);

        var consulta = await servicio.ConsultarNormas(
            new ConsultarNormasConsulta(NormaId: res.Datos.Norma.NormaId, SoloVigentes: true, FechaReferencia: FechaHoy),
            ct);
        Assert.True(consulta.Exito);
        Assert.Single(consulta.Datos!.Normas);
        Assert.Equal(2, consulta.Datos.Articulos.Count);
        Assert.Single(consulta.Datos.Conflictos);
        Assert.Single(consulta.Datos.Obligaciones);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-2")]
    [Trait("Criterio", "SCRUM-116/CA-3")]
    [Trait("Criterio", "SCRUM-116/CA-5")]
    public async Task DerogarArticulo_ConParametroVigenteRechazaConEReg004_SinParametroVigenteDeroga()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.nor",
            ctx.SesionId,
            [ServicioRegistrarNormaYObligaciones.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioRegistrarNormaYObligaciones>();

        // 1. Crear norma derogatoria nueva con un artículo libre (sin parámetros)
        var normaNueva = await servicio.RegistrarNorma(new RegistrarNormaComando(
            Guid.CreateVersion7(),
            ctx.EnteSepsId,
            6,
            "RESOLUCION",
            ctx.NormaSuperiorId,
            "Codificación SEPS",
            "SEPS-2026-DER-116",
            "Resolución derogatoria de prueba",
            FechaHoy,
            FechaHoy,
            null,
            "RO 901 de 26/11/2026",
            "https://www.seps.gob.ec/der-116",
            Articulos:
            [
                new ArticuloNormaEntrada("Art. Unico", "Artículo sin parámetros vigentes.", "EXPRESO_CAJAS"),
            ]), ct);
        Assert.True(normaNueva.Exito);
        var normaDerogatoriaId = normaNueva.Datos!.Norma.NormaId;
        var articuloSinParametroId = normaNueva.Datos.Articulos[0].ArticuloId;

        // 2. Intentar derogar un artículo que SÍ fundamenta parámetro vigente -> dispara trg_reg_articulo_norma__derogar_sin_parametros (E-REG-004)
        var rechazo = await servicio.DerogarArticulo(new DerogarArticuloComando(
            Guid.CreateVersion7(),
            ctx.ArticuloConParametroVigenteId,
            FechaHoy,
            normaDerogatoriaId), ct);

        Assert.False(rechazo.Exito);
        Assert.NotNull(rechazo.Error);
        Assert.False(rechazo.Error.EsTecnico);
        Assert.Equal("E-REG-004", rechazo.Error.Codigo);
        Assert.DoesNotContain("SQLite", rechazo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 3. Derogar el artículo sin parámetros vigentes -> éxito y registra fecha + norma derogatoria
        var exitoDerogacion = await servicio.DerogarArticulo(new DerogarArticuloComando(
            Guid.CreateVersion7(),
            articuloSinParametroId,
            FechaHoy,
            normaDerogatoriaId), ct);

        Assert.True(exitoDerogacion.Exito);
        Assert.Equal("DEROGADO", exitoDerogacion.Datos!.EstadoVigencia);
        Assert.Equal(FechaHoy, exitoDerogacion.Datos.FechaDerogacion);
        Assert.Equal(normaDerogatoriaId, exitoDerogacion.Datos.NormaDerogatoriaId);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-3")]
    public async Task RegistrarNorma_VigenciaSolapadaConMismoNumero_TraduceDisparadorEDat006ComoErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.nor",
            ctx.SesionId,
            [ServicioRegistrarNormaYObligaciones.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioRegistrarNormaYObligaciones>();

        var primera = await servicio.RegistrarNorma(new RegistrarNormaComando(
            Guid.CreateVersion7(),
            ctx.EnteSepsId,
            6,
            "RESOLUCION",
            ctx.NormaSuperiorId,
            "Codificación SEPS",
            "SEPS-SOLAPE-116",
            "Primera versión de norma",
            FechaHoy,
            FechaHoy,
            null,
            "RO 902",
            "https://www.seps.gob.ec/solape-1"), ct);
        Assert.True(primera.Exito);

        var solapada = await servicio.RegistrarNorma(new RegistrarNormaComando(
            Guid.CreateVersion7(),
            ctx.EnteSepsId,
            6,
            "RESOLUCION",
            ctx.NormaSuperiorId,
            "Codificación SEPS",
            "SEPS-SOLAPE-116",
            "Segunda versión solapada",
            FechaHoy.AddDays(1),
            FechaHoy.AddDays(1),
            null,
            "RO 903",
            "https://www.seps.gob.ec/solape-2"), ct);

        Assert.False(solapada.Exito);
        Assert.NotNull(solapada.Error);
        Assert.False(solapada.Error.EsTecnico);
        Assert.Equal("E-DAT-006", solapada.Error.Codigo);
        Assert.DoesNotContain("SQLite", solapada.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-4")]
    [Trait("Criterio", "SCRUM-116/CA-5")]
    public async Task RegistrarNorma_MismoComandoId_EsIdempotenteYNoDuplicaRegistros()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.nor",
            ctx.SesionId,
            [ServicioRegistrarNormaYObligaciones.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioRegistrarNormaYObligaciones>();

        var comando = new RegistrarNormaComando(
            Guid.CreateVersion7(),
            ctx.EnteSepsId,
            6,
            "RESOLUCION",
            ctx.NormaSuperiorId,
            "Codificación SEPS",
            "SEPS-IDEMP-116",
            "Norma idempotente de prueba",
            FechaHoy,
            FechaHoy,
            null,
            "RO 904",
            "https://www.seps.gob.ec/idemp-116",
            Articulos:
            [
                new ArticuloNormaEntrada("Art. 1", "Artículo único idempotente.", "EXPRESO_CAJAS"),
            ],
            Obligaciones:
            [
                new ObligacionReporteEntrada(ctx.EnteSepsId, "REP-IDEMP-116", "ANUAL", 31, 0, "PDF"),
            ]);

        var primero = await servicio.RegistrarNorma(comando, ct);
        var segundo = await servicio.RegistrarNorma(comando, ct);

        Assert.True(primero.Exito);
        Assert.True(segundo.Exito);
        Assert.Equal(primero.Datos!.Norma.NormaId, segundo.Datos!.Norma.NormaId);
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM reg_norma WHERE numero = 'SEPS-IDEMP-116';"));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM rep_obligacion_reporte WHERE codigo = 'REP-IDEMP-116';"));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private ServiceProvider CrearProveedor()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        new ModuloComun().RegistrarServicios(servicios, configuracion);
        servicios.AddSingleton(fabrica);
        new ModuloNormasYParametros().RegistrarServicios(servicios, configuracion);
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        return servicios.BuildServiceProvider();
    }

    private sealed record ContextoNormas(
        Guid UsuarioId,
        Guid SesionId,
        Guid EnteSepsId,
        Guid NormaSuperiorId,
        Guid ArticuloConParametroVigenteId);

    private async Task<ContextoNormas> PrepararRepresentanteLegal(SqliteConnection conexion, CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioRegistrarNormaYObligaciones.RolPermitido },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@persona, 'N', 'C', '1710034116', 'Representante', 'Legal Normas', '1988-05-10',
                'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'DIRECTIVO', 'GESTION', 100000, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuario, @persona, 'rep.legal.nor', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @usuario, '2026-11-28T08:00:00.000Z', '127.0.0.1', 'QA', 'EXITO', @huella);
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuario, @rolId, '2026-01-01', NULL, @sistema);
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                persona = persona.ToString("D"),
                usuario = usuarioId.ToString("D"),
                sesion = sesionId.ToString("D"),
                rolId,
                permiso = ServicioRegistrarNormaYObligaciones.PermisoRegistrarNorma,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        var fechaAbierta = await conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado = 'ABIERTA' LIMIT 1;",
            cancellationToken: ct));
        if (fechaAbierta is null)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO reg_fecha_operativa (fecha_negocio, estado, abierta_por) VALUES (@fecha, 'ABIERTA', @sistema);",
                new { fecha = FechaHoy.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), sistema = SesionActual.UsuarioSistemaId.ToString("D") },
                cancellationToken: ct));
        }

        var enteSepsId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT ente_id FROM reg_ente_regulador WHERE codigo = 'SEPS' LIMIT 1;",
            cancellationToken: ct)));
        var normaSuperiorId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT norma_id FROM reg_norma WHERE nivel_jerarquico <= 3 LIMIT 1;",
            cancellationToken: ct)));
        var articuloConParametroVigenteId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            """
            SELECT a.articulo_id
            FROM reg_articulo_norma a
            JOIN reg_parametro_normativo p ON p.articulo_id = a.articulo_id
            WHERE a.estado_vigencia = 'VIGENTE'
              AND p.vigente_hasta IS NULL
            LIMIT 1;
            """,
            cancellationToken: ct)));

        return new ContextoNormas(usuarioId, sesionId, enteSepsId, normaSuperiorId, articuloConParametroVigenteId);
    }
}
