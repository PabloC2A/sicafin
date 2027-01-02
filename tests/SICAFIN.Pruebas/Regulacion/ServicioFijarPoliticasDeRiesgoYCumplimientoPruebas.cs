using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-96")]
public sealed class ServicioFijarPoliticasDeRiesgoYCumplimientoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-1")]
    [Trait("Criterio", "SCRUM-96/CA-3")]
    [Trait("Criterio", "SCRUM-96/CA-6")]
    public async Task FijarPolitica_FlujoPrincipalBandaPoliticaYRegla_QuedanVigentesYVersionadasSinRomperBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var segmentoNuevoId = await SembrarSegmentoCreditoAsync(conexion, "COMERCIAL_PRU", "Comercial prueba", ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.rie",
            ctx.SesionId,
            [ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioFijarPoliticasDeRiesgoYCumplimiento>();

        // 1. Registrar banda de calificación A1 para el segmento
        var bandaV1 = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            BandaCalificacion: new MatrizCalificacionEntrada(
                ctx.ArticuloVigenteId,
                "CARTERA",
                segmentoNuevoId,
                "A1",
                "DIAS_MORA",
                0,
                0,
                1_000_000,
                1_990_000,
                FechaHoy)), ct);

        Assert.True(bandaV1.Exito, bandaV1.Error?.Mensaje);
        Assert.Equal(ServicioFijarPoliticasDeRiesgoYCumplimiento.TipoElementoBanda, bandaV1.Datos!.TipoElemento);
        Assert.NotNull(bandaV1.Datos.BandaCalificacion);
        var matrizIdV1 = bandaV1.Datos.BandaCalificacion!.MatrizCalificacionId;

        // 2. Registrar política de provisión dentro del rango de la banda A1
        var politicaV1 = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            PoliticaProvision: new PoliticaProvisionEntrada(
                matrizIdV1,
                1_500_000,
                FechaHoy)), ct);

        Assert.True(politicaV1.Exito, politicaV1.Error?.Mensaje);
        Assert.Equal(ServicioFijarPoliticasDeRiesgoYCumplimiento.TipoElementoPolitica, politicaV1.Datos!.TipoElemento);
        Assert.Equal(1_500_000, politicaV1.Datos.PoliticaProvision!.PctProvision);

        // 3. Versionar la banda A1 sin tocar código: cierra automáticamente la versión previa
        var fechaV2 = FechaHoy.AddDays(30);
        var bandaV2 = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            BandaCalificacion: new MatrizCalificacionEntrada(
                ctx.ArticuloVigenteId,
                "CARTERA",
                segmentoNuevoId,
                "A1",
                "DIAS_MORA",
                0,
                0,
                1_200_000,
                1_990_000,
                fechaV2)), ct);

        Assert.True(bandaV2.Exito, bandaV2.Error?.Mensaje);
        Assert.Equal(matrizIdV1, bandaV2.Datos!.BandaCalificacion!.VersionAnteriorCerradaId);

        // 4. Registrar regla de cumplimiento
        var reglaRes = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            ReglaCumplimiento: new ReglaCumplimientoEntrada(
                ctx.ArticuloVigenteId,
                ctx.ParametroNormativoId,
                ctx.GrupoCajaId,
                "RGL-CUMPL-96-01",
                "Validación preventiva de límite de riesgo por operación.",
                "PREVENTIVO",
                "TRANSACCION",
                "valor_medido <= valor_limite",
                "BLOQUEO")), ct);

        Assert.True(reglaRes.Exito, reglaRes.Error?.Mensaje);
        Assert.Equal(ServicioFijarPoliticasDeRiesgoYCumplimiento.TipoElementoRegla, reglaRes.Datos!.TipoElemento);
        Assert.Equal("RGL-CUMPL-96-01", reglaRes.Datos.ReglaCumplimiento!.Codigo);

        // 5. Consultar vigentes a fechaV2
        var consulta = await servicio.ConsultarPoliticas(new ConsultarPoliticasRiesgoCumplimientoConsulta(
            TipoActivo: "CARTERA",
            SegmentoId: segmentoNuevoId,
            SoloVigentes: true,
            FechaReferencia: fechaV2), ct);

        Assert.True(consulta.Exito, consulta.Error?.Mensaje);
        Assert.Single(consulta.Datos!.BandasCalificacion);
        Assert.Equal(bandaV2.Datos.BandaCalificacion.MatrizCalificacionId, consulta.Datos.BandasCalificacion[0].MatrizCalificacionId);
        Assert.Contains(consulta.Datos.ReglasCumplimiento, r => r.Codigo == "RGL-CUMPL-96-01");

        var referencias = scope.ServiceProvider.GetRequiredService<ServicioConsultarReferenciasRegulacion>();
        var segmentos = await referencias.Consultar("SEGMENTOS", ct: ct);
        Assert.True(segmentos.Exito, segmentos.Error?.Mensaje);
        Assert.Contains(segmentos.Datos!, item => item.Id == segmentoNuevoId.ToString("D") && item.Etiqueta.Contains("Comercial prueba", StringComparison.Ordinal));
        var matrices = await referencias.Consultar("MATRICES", ct: ct);
        Assert.True(matrices.Exito, matrices.Error?.Mensaje);
        Assert.Contains(matrices.Datos!, item => item.Id == bandaV2.Datos.BandaCalificacion.MatrizCalificacionId.ToString("D")
            && item.Etiqueta.Contains("Cartera", StringComparison.Ordinal)
            && item.Etiqueta.Contains("Días de mora", StringComparison.Ordinal));
        var grupos = await referencias.Consultar("GRUPOS", ct: ct);
        Assert.True(grupos.Exito, grupos.Error?.Mensaje);
        Assert.Contains(grupos.Datos!, item => item.Id == ctx.GrupoCajaId.ToString("D") && !item.Etiqueta.Contains(item.Id, StringComparison.Ordinal));

        // bitácora encadenada intacta
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-1")]
    public async Task FijarPolitica_SinResolucionCompetenteDeDirectivo_RechazaYNoPersiste()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var resolucionNoDirectivo = await ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
            conexion,
            tipoOrgano: "CONTROL",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-CTRL-96",
            texto: "Resolución emitida por órgano de control no competente.");

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.rie",
            ctx.SesionId,
            [ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioFijarPoliticasDeRiesgoYCumplimiento>();

        var respuesta = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            resolucionNoDirectivo,
            ReglaCumplimiento: new ReglaCumplimientoEntrada(
                ctx.ArticuloVigenteId,
                ctx.ParametroNormativoId,
                ctx.GrupoCajaId,
                "RGL-NO-DIR-01",
                "Intento sin resolución del directivo.",
                "PREVENTIVO",
                "TRANSACCION",
                "x <= y",
                "BLOQUEO")), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", respuesta.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM reg_regla_cumplimiento WHERE codigo = 'RGL-NO-DIR-01';"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-2")]
    public async Task FijarPolitica_PorcentajeProvisionFueraDeBanda_RechazaConCre005()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var matrizSemillaId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT matriz_calificacion_id FROM cre_matriz_calificacion WHERE tipo_activo = 'CARTERA' AND categoria = 'A1' LIMIT 1;",
            cancellationToken: ct)));

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.rie",
            ctx.SesionId,
            [ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioFijarPoliticasDeRiesgoYCumplimiento>();

        // Banda A1 tiene rango 1_000_000..1_990_000; 5_000_000 queda fuera de banda
        var respuesta = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            PoliticaProvision: new PoliticaProvisionEntrada(
                matrizSemillaId,
                5_000_000,
                FechaHoy)), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal(CodigosError.Cre005, respuesta.Error.Codigo);
        Assert.DoesNotContain("SQLite", respuesta.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-4")]
    [Trait("Criterio", "SCRUM-96/CA-6")]
    public async Task Disparadores_RechazosDeIntegridadYReglaDeRango_SeTraducenACodigosFuncionales()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var segmentoId = await SembrarSegmentoCreditoAsync(conexion, "SOLAPE_PRU", "Segmento solape", ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.rie",
            ctx.SesionId,
            [ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioFijarPoliticasDeRiesgoYCumplimiento>();
        var traductor = scope.ServiceProvider.GetRequiredService<ITraductorErrores>();

        var bandaRes = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            BandaCalificacion: new MatrizCalificacionEntrada(
                ctx.ArticuloVigenteId,
                "CARTERA",
                segmentoId,
                "B1",
                "DIAS_MORA",
                31,
                45,
                6_000_000,
                9_990_000,
                FechaHoy)), ct);
        Assert.True(bandaRes.Exito, bandaRes.Error?.Mensaje);
        var matrizId = bandaRes.Datos!.BandaCalificacion!.MatrizCalificacionId;

        var polRes = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            PoliticaProvision: new PoliticaProvisionEntrada(matrizId, 7_000_000, FechaHoy)), ct);
        Assert.True(polRes.Exito, polRes.Error?.Mensaje);
        var politicaId = polRes.Datos!.PoliticaProvision!.PoliticaProvisionId;

        var regRes = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            ReglaCumplimiento: new ReglaCumplimientoEntrada(
                ctx.ArticuloVigenteId,
                ctx.ParametroNormativoId,
                ctx.GrupoCajaId,
                "RGL-TRIG-96",
                "Regla para verificar disparadores.",
                "DETECTIVO",
                "CIERRE_DIARIO",
                "a <= b",
                "ALERTA")), ct);
        Assert.True(regRes.Exito, regRes.Error?.Mensaje);
        var reglaId = regRes.Datos!.ReglaCumplimiento!.ReglaId;

        // 1. Solape de vigencias en servicio -> E-DAT-006 traducido sin texto SQL
        var solapeBanda = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            BandaCalificacion: new MatrizCalificacionEntrada(
                ctx.ArticuloVigenteId,
                "CARTERA",
                segmentoId,
                "B1",
                "DIAS_MORA",
                31,
                45,
                6_000_000,
                9_990_000,
                FechaHoy,
                CerrarVersionAnterior: false)), ct);
        Assert.True(solapeBanda.EsFallo);
        Assert.Equal(CodigosError.Dat006, solapeBanda.Error.Codigo);

        var solapePolitica = await servicio.FijarPolitica(new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            PoliticaProvision: new PoliticaProvisionEntrada(
                matrizId,
                7_500_000,
                FechaHoy,
                CerrarVersionAnterior: false)), ct);
        Assert.True(solapePolitica.EsFallo);
        Assert.Equal(CodigosError.Dat006, solapePolitica.Error.Codigo);

        // 2. Disparador trg_cre_politica_provision__dentro_rango directo en SQLite -> E-CRE-005
        var exRango = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            """
            INSERT INTO cre_politica_provision (politica_provision_id, matriz_calificacion_id, pct_provision, resolucion_id, vigente_desde)
            VALUES (@id, @matriz, 50000000, @res, @fecha);
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                matriz = matrizId.ToString("D"),
                res = ctx.ResolucionId.ToString("D"),
                fecha = FechaHoy.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            }));
        Assert.Equal(CodigosError.Cre005, traductor.Traducir(exRango).Codigo);

        // 3. Versión inmutable -> E-DAT-003
        var exInmutableMatriz = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "UPDATE cre_matriz_calificacion SET pct_maximo = 9999999 WHERE matriz_calificacion_id = @id;",
            new { id = matrizId.ToString("D") }));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exInmutableMatriz).Codigo);

        var exInmutablePol = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "UPDATE cre_politica_provision SET pct_provision = 8000000 WHERE politica_provision_id = @id;",
            new { id = politicaId.ToString("D") }));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exInmutablePol).Codigo);

        // 4. Cierre de vigencia ya cerrada -> E-DAT-004
        await conexion.ExecuteAsync(
            "UPDATE cre_politica_provision SET vigente_hasta = @h WHERE politica_provision_id = @id;",
            new { id = politicaId.ToString("D"), h = FechaHoy.AddDays(5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        var exDobleCierre = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "UPDATE cre_politica_provision SET vigente_hasta = @h WHERE politica_provision_id = @id;",
            new { id = politicaId.ToString("D"), h = FechaHoy.AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }));
        Assert.Equal(CodigosError.Dat004, traductor.Traducir(exDobleCierre).Codigo);

        // 5. Sin borrado en las 3 tablas -> E-DAT-001
        var exDelMatriz = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "DELETE FROM cre_matriz_calificacion WHERE matriz_calificacion_id = @id;",
            new { id = matrizId.ToString("D") }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelMatriz).Codigo);

        var exDelPol = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "DELETE FROM cre_politica_provision WHERE politica_provision_id = @id;",
            new { id = politicaId.ToString("D") }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelPol).Codigo);

        var exDelRegla = await Assert.ThrowsAsync<SqliteException>(() => conexion.ExecuteAsync(
            "DELETE FROM reg_regla_cumplimiento WHERE regla_id = @id;",
            new { id = reglaId.ToString("D") }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exDelRegla).Codigo);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-5")]
    [Trait("Criterio", "SCRUM-96/CA-6")]
    public async Task FijarPolitica_ComandoRepetido_DevuelveResultadoOriginalSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);

        using var sesion = SesionActual.Establecer(
            ctx.UsuarioId,
            "rep.legal.rie",
            ctx.SesionId,
            [ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioFijarPoliticasDeRiesgoYCumplimiento>();

        var comando = new FijarPoliticaRiesgoCumplimientoComando(
            Guid.CreateVersion7(),
            ctx.ResolucionId,
            ReglaCumplimiento: new ReglaCumplimientoEntrada(
                ctx.ArticuloVigenteId,
                ctx.ParametroNormativoId,
                ctx.GrupoCajaId,
                "RGL-IDEMP-96",
                "Regla de cumplimiento idempotente.",
                "PREVENTIVO",
                "TRANSACCION",
                "valor <= limite",
                "BLOQUEO"));

        var primero = await servicio.FijarPolitica(comando, ct);
        var segundo = await servicio.FijarPolitica(comando, ct);

        Assert.True(primero.Exito, primero.Error?.Mensaje);
        Assert.True(segundo.Exito, segundo.Error?.Mensaje);
        Assert.Equal(primero.Datos!.ReglaCumplimiento!.ReglaId, segundo.Datos!.ReglaCumplimiento!.ReglaId);
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM reg_regla_cumplimiento WHERE codigo = 'RGL-IDEMP-96';"));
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

    private sealed record ContextoPoliticas(
        Guid UsuarioId,
        Guid SesionId,
        Guid ResolucionId,
        Guid ArticuloVigenteId,
        Guid ParametroNormativoId,
        Guid GrupoCajaId);

    private async Task<ContextoPoliticas> PrepararRepresentanteLegal(SqliteConnection conexion, CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioFijarPoliticasDeRiesgoYCumplimiento.RolPermitido },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@persona, 'N', 'C', '1710034096', 'Representante', 'Legal Riesgo', '1988-05-10',
                'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'DIRECTIVO', 'GESTION', 100000, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuario, @persona, 'rep.legal.rie', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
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
                permiso = ServicioFijarPoliticasDeRiesgoYCumplimiento.PermisoFijarPoliticas,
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

        var resolucionId = await ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
            conexion,
            tipoOrgano: "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-RIE-01",
            texto: "Aprueba políticas de riesgo y cumplimiento de la caja.");

        var articuloId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT articulo_id FROM reg_articulo_norma WHERE estado_vigencia = 'VIGENTE' LIMIT 1;",
            cancellationToken: ct)));
        var parametroId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT parametro_id FROM reg_parametro_normativo LIMIT 1;",
            cancellationToken: ct)));
        var grupoId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT grupo_id FROM reg_grupo_caja LIMIT 1;",
            cancellationToken: ct)));

        return new ContextoPoliticas(usuarioId, sesionId, resolucionId, articuloId, parametroId, grupoId);
    }

    private static async Task<Guid> SembrarSegmentoCreditoAsync(
        SqliteConnection conexion,
        string codigo,
        string nombre,
        CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT INTO cre_segmento_credito (segmento_id, codigo, nombre) VALUES (@id, @codigo, @nombre);",
            new { id = id.ToString("D"), codigo, nombre },
            cancellationToken: ct));
        return id;
    }
}
