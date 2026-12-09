using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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

[Trait("Historia", "SCRUM-66")]
public sealed class ServicioMantenerManualDeCreditoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-1")]
    [Trait("Criterio", "SCRUM-66/CA-3")]
    public async Task VersionarManual_FlujoPrincipalYSegundaVersion_VigenteDesdeFechaYConservaHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var productoId = await SembrarProductoCreditoAsync(conexion, ctx.ResolucionId, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioMantenerManualDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioMantenerManualDeCredito>();

        var contenidoV1 = Encoding.UTF8.GetBytes("Manual de credito v1 aprobado por el organo directivo.");
        var huellaV1 = Convert.ToHexStringLower(SHA256.HashData(contenidoV1));

        var v1 = await servicio.VersionarManual(new VersionarManualCreditoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            VigenteDesde: FechaHoy,
            NivelesAprobacion:
            [
                new NivelAprobacionEntrada(0, 100_000, "BAJO", ctx.OrganoComiteId, 2),
                new NivelAprobacionEntrada(100_001, 500_000, "MEDIO", ctx.OrganoDirectivoId, 3),
            ],
            FechaUltimaRevision: FechaHoy,
            FechaEnvioSeps: FechaHoy.AddDays(5),
            NuevoArchivo: new ArchivoManualEntrada("manual_credito_v1.pdf", "INTERNA", contenidoV1, huellaV1),
            RequisitosDocumentales:
            [
                new RequisitoDocumentalManualEntrada(productoId, "Solicitud de crédito firmada", true, false),
                new RequisitoDocumentalManualEntrada(productoId, "Cédula del garante", true, true),
            ]), ct);

        Assert.True(v1.Exito, v1.Error?.Mensaje);
        Assert.Equal(1, v1.Datos!.Version);
        Assert.Equal(huellaV1, v1.Datos.HuellaArchivoSha256);
        Assert.NotNull(v1.Datos.ArchivoId);
        Assert.Equal(2, v1.Datos.NivelesAprobacion.Count);
        Assert.Equal(2, v1.Datos.RequisitosDocumentales.Count);

        var resV2 = await SembrarResolucionDirectivoAsync(conexion, "RES-DIR-MAN-02", "CREDITO", ct);
        var fechaV2 = FechaHoy.AddDays(10);
        var v2 = await servicio.VersionarManual(new VersionarManualCreditoComando(
            Guid.CreateVersion7(),
            resV2,
            VigenteDesde: fechaV2,
            NivelesAprobacion:
            [
                new NivelAprobacionEntrada(0, 200_000, "MEDIO", ctx.OrganoComiteId, 2),
            ],
            ArchivoId: v1.Datos.ArchivoId), ct);

        Assert.True(v2.Exito, v2.Error?.Mensaje);
        Assert.Equal(v1.Datos.ManualId, v2.Datos!.ManualId);
        Assert.Equal(2, v2.Datos.Version);

        var consultaAntesV2 = await servicio.ConsultarManualCredito(FechaHoy.AddDays(5), ct);
        Assert.True(consultaAntesV2.Exito, consultaAntesV2.Error?.Mensaje);
        Assert.Equal(v1.Datos.VersionManualId, consultaAntesV2.Datos!.VersionVigente!.VersionManualId);
        Assert.Equal(2, consultaAntesV2.Datos.HistorialVersiones.Count);

        var consultaEnV2 = await servicio.ConsultarManualCredito(fechaV2, ct);
        Assert.True(consultaEnV2.Exito, consultaEnV2.Error?.Mensaje);
        Assert.Equal(v2.Datos.VersionManualId, consultaEnV2.Datos!.VersionVigente!.VersionManualId);
        Assert.Contains(consultaEnV2.Datos.HistorialVersiones, h => h.VersionManualId == v1.Datos.VersionManualId && h.Version == 1);
        Assert.Contains(consultaEnV2.Datos.HistorialVersiones, h => h.VersionManualId == v2.Datos.VersionManualId && h.Version == 2);

        // Verifica disparadores de protección contra borrado (E-DAT-001) en pla_version_manual y cre_nivel_aprobacion
        var traductor = scope.ServiceProvider.GetRequiredService<ITraductorErrores>();
        var exVersion = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync("DELETE FROM pla_version_manual WHERE version_manual_id = @id;", new { id = v1.Datos.VersionManualId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exVersion).Codigo);

        var exNivel = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync("DELETE FROM cre_nivel_aprobacion WHERE nivel_id = @id;", new { id = v1.Datos.NivelesAprobacion[0].NivelId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(exNivel).Codigo);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-1")]
    public async Task VersionarManual_SinResolucionDeOrganoDirectivo_RechazaYNoPersiste()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var resolucionNoDirectivo = await ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
            conexion,
            tipoOrgano: "CONTROL",
            quorum: 1,
            ct,
            materia: "CREDITO",
            numero: "RES-CTRL-01",
            texto: "Resolución de órgano de control no competente.");

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioMantenerManualDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioMantenerManualDeCredito>();

        var respuesta = await servicio.VersionarManual(new VersionarManualCreditoComando(
            Guid.CreateVersion7(),
            resolucionNoDirectivo,
            FechaHoy,
            [new NivelAprobacionEntrada(0, 100_000, "BAJO", ctx.OrganoComiteId, 1)]), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", respuesta.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM pla_version_manual;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-2")]
    [Trait("Criterio", "SCRUM-66/CA-3")]
    public async Task VersionarManual_ComandoRepetido_DevuelveResultadoOriginalSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioMantenerManualDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioMantenerManualDeCredito>();

        var comando = new VersionarManualCreditoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            FechaHoy,
            [new NivelAprobacionEntrada(0, 150_000, "BAJO", ctx.OrganoComiteId, 2)]);

        var primero = await servicio.VersionarManual(comando, ct);
        var segundo = await servicio.VersionarManual(comando, ct);

        Assert.True(primero.Exito, primero.Error?.Mensaje);
        Assert.True(segundo.Exito, segundo.Error?.Mensaje);
        Assert.Equal(primero.Datos!.VersionManualId, segundo.Datos!.VersionManualId);
        Assert.Equal(1, segundo.Datos.Version);

        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM pla_manual_interno WHERE tipo = 'CREDITO';"));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM pla_version_manual;"));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM cre_nivel_aprobacion;"));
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

    private sealed record ContextoManual(
        Guid UsuarioId,
        Guid SesionId,
        Guid ResolucionId,
        Guid OrganoDirectivoId,
        Guid OrganoComiteId);

    private async Task<ContextoManual> PrepararRepresentanteLegal(SqliteConnection conexion, CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioMantenerManualDeCredito.RolPermitido },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@persona, 'N', 'C', '1710034065', 'Representante', 'Legal Prueba', '1988-05-10',
                'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'DIRECTIVO', 'GESTION', 100000, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuario, @persona, 'rep.legal', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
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
                permiso = ServicioMantenerManualDeCredito.PermisoMantenerManualDeCredito,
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

        var resolucionId = await SembrarResolucionDirectivoAsync(conexion, "RES-DIR-MAN-01", "REGLAMENTO", ct);
        var organoDirectivoId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT s.organo_id FROM gob_resolucion_organo r JOIN gob_sesion s ON s.sesion_id = r.sesion_id WHERE r.resolucion_id = @id;",
            new { id = resolucionId.ToString("D") },
            cancellationToken: ct)));

        var organoComiteId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (@id, 'COMITE_CREDITO', 0, 'SOCIOS');",
            new { id = organoComiteId.ToString("D") },
            cancellationToken: ct));

        return new ContextoManual(usuarioId, sesionId, resolucionId, organoDirectivoId, organoComiteId);
    }

    private static Task<Guid> SembrarResolucionDirectivoAsync(
        SqliteConnection conexion,
        string numero,
        string materia,
        CancellationToken ct) =>
        ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
            conexion,
            tipoOrgano: "DIRECTIVO",
            quorum: 1,
            ct,
            materia: materia,
            numero: numero,
            texto: "Aprueba manual de crédito institucional.");

    private static async Task<Guid> SembrarProductoCreditoAsync(
        SqliteConnection conexion,
        Guid resolucionId,
        CancellationToken ct)
    {
        var segmentoId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT segmento_id FROM cre_segmento_credito LIMIT 1;",
            cancellationToken: ct));
        var productoId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoId, 'CREDITO', 'CRE_MAN_TEST', 'Crédito manual prueba', 'EN_EVALUACION', 10000, @resolucionId, '2026-01-01');
            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos)
            VALUES (@productoId, @segmentoId, 'Crédito manual prueba', 'FRANCES', 150000, 500000, 24, 0, 1);
            """,
            new
            {
                productoId = productoId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                segmentoId,
            },
            cancellationToken: ct));

        return productoId;
    }
}
