using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-64")]
public sealed class ServicioDefinirProductoDeCreditoPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-64/CA-1")]
    [Trait("Criterio", "SCRUM-64/CA-6")]
    public async Task DefinirProductoCredito_FlujoPrincipalConResolucionDirectivo_ActivaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var (segmentoId, _) = await SembrarSegmentoConTasaAsync(conexion, "MICRO_PRUEBA", "Microcrédito minorista", 220_000, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeCredito>();

        var respuesta = await servicio.DefinirProductoCredito(new DefinirProductoCreditoComando(
            Guid.CreateVersion7(),
            "CRE_MICRO_01",
            "Microcrédito productivo",
            segmentoId,
            NuevoSegmento: null,
            Metodo: "FRANCES",
            TasaNominalAnualMillonesimas: 185_000,
            MontoMinimoCentavos: 50_000,
            MontoMaximoCentavos: 500_000,
            PlazoMaxMeses: 24,
            PctEncajeMillonesimas: 50_000,
            GarantesRequeridos: 1,
            VigenteDesde: FechaHoy,
            ResolucionId: ctx.ResolucionId,
            EvaluacionRiesgo: new EvaluacionRiesgoEntrada("Sobreendeudamiento", "MEDIO", "Verificación de capacidad de pago", FechaHoy),
            ActivarAlDefinir: true,
            PerfilesSujeto:
            [
                new PerfilSujetoCreditoEntrada(18, 70, "Agricultura y comercio", "TODOS", 46_000),
            ],
            OrdenesImputacion:
            [
                new OrdenImputacionCanalEntrada(
                    null,
                    "VENTANILLA",
                    [
                        new PosicionImputacionEntrada("MORA", 1),
                        new PosicionImputacionEntrada("INTERES", 2),
                        new PosicionImputacionEntrada("CAPITAL", 3),
                    ]),
            ],
            RequisitosDocumentales:
            [
                new RequisitoDocumentalProductoEntrada("Cédula de ciudadanía", true, true),
                new RequisitoDocumentalProductoEntrada("Planilla de servicio básico", true, false),
            ]), ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var dto = respuesta.Datos!;
        Assert.Equal("ACTIVO", dto.Estado);
        Assert.Equal("CRE_MICRO_01", dto.Codigo);
        Assert.Equal("FRANCES", dto.Metodo);
        Assert.Equal(185_000L, dto.TasaNominalAnualMillonesimas);
        Assert.Equal(220_000L, dto.TasaEfectivaMaximaVigenteMillonesimas);
        Assert.Single(dto.PerfilesSujeto);
        Assert.Single(dto.OrdenesImputacion);
        Assert.Equal(3, dto.OrdenesImputacion[0].OrdenImputacion.Count);
        Assert.Equal(2, dto.RequisitosDocumentales.Count);

        var consulta = await servicio.ConsultarProductosCredito(soloActivos: true, ct);
        Assert.True(consulta.Exito);
        Assert.Contains(consulta.Datos!, p => p.ProductoId == dto.ProductoId && p.Estado == "ACTIVO");
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-64/CA-2")]
    [Trait("Criterio", "SCRUM-64/CA-6")]
    public async Task DefinirProductoCredito_SegmentoNuevoNoExistente_RegistraSegmentoYTasaYActiva()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var normaId = await ObtenerNormaVigenteAsync(conexion, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeCredito>();

        var respuesta = await servicio.DefinirProductoCredito(new DefinirProductoCreditoComando(
            Guid.CreateVersion7(),
            "CRE_NUEVO_SEG",
            "Crédito consumo comunitario",
            SegmentoId: null,
            NuevoSegmento: new NuevoSegmentoCreditoEntrada(
                "CONSUMO_COM",
                "Consumo comunitario",
                TasaEfectivaMaximaMillonesimas: 165_000,
                NormaId: normaId,
                VigenteDesde: FechaHoy),
            Metodo: "ALEMAN",
            TasaNominalAnualMillonesimas: 150_000,
            MontoMinimoCentavos: 20_000,
            MontoMaximoCentavos: 300_000,
            PlazoMaxMeses: 18,
            PctEncajeMillonesimas: 0,
            GarantesRequeridos: 0,
            VigenteDesde: FechaHoy,
            ResolucionId: ctx.ResolucionId,
            EvaluacionRiesgo: new EvaluacionRiesgoEntrada("Morosidad estacional", "BAJO", "Seguimiento mensual", FechaHoy),
            ActivarAlDefinir: true), ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        Assert.Equal("ACTIVO", respuesta.Datos!.Estado);
        Assert.Equal("CONSUMO_COM", respuesta.Datos.CodigoSegmento);

        var existeSegmento = await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM cre_segmento_credito WHERE codigo = 'CONSUMO_COM';");
        Assert.Equal(1L, existeSegmento);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-64/CA-3")]
    public async Task DefinirProductoCredito_TasaSuperaMaximaVigenteDelSegmento_RechazaYNoPersiste()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var (segmentoId, _) = await SembrarSegmentoConTasaAsync(conexion, "SEG_TOPE", "Segmento con tope", 160_000, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeCredito>();

        var respuesta = await servicio.DefinirProductoCredito(new DefinirProductoCreditoComando(
            Guid.CreateVersion7(),
            "CRE_TASA_ALTA",
            "Crédito fuera de tope",
            segmentoId,
            NuevoSegmento: null,
            Metodo: "FRANCES",
            TasaNominalAnualMillonesimas: 160_001,
            MontoMinimoCentavos: 10_000,
            MontoMaximoCentavos: 100_000,
            PlazoMaxMeses: 12,
            PctEncajeMillonesimas: 0,
            GarantesRequeridos: 0,
            VigenteDesde: FechaHoy,
            ResolucionId: ctx.ResolucionId,
            EvaluacionRiesgo: new EvaluacionRiesgoEntrada("Riesgo tasa", "MEDIO", "Control interno", FechaHoy),
            ActivarAlDefinir: true), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-CRE-TASA-SUPERA-MAXIMA", respuesta.Error.Codigo);

        var count = await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM cmp_producto_financiero WHERE codigo = 'CRE_TASA_ALTA';");
        Assert.Equal(0L, count);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-64/CA-4")]
    [Trait("Criterio", "SCRUM-64/CA-6")]
    public async Task SuspenderYRetirarProductoCredito_ConResolucionDirectivo_CambiaEstadoYCierraVigencia()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var (segmentoId, _) = await SembrarSegmentoConTasaAsync(conexion, "SEG_CICLO", "Segmento ciclo vida", 200_000, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeCredito>();

        var creado = await servicio.DefinirProductoCredito(new DefinirProductoCreditoComando(
            Guid.CreateVersion7(),
            "CRE_CICLO",
            "Crédito ciclo de vida",
            segmentoId,
            NuevoSegmento: null,
            Metodo: "FRANCES",
            TasaNominalAnualMillonesimas: 150_000,
            MontoMinimoCentavos: 10_000,
            MontoMaximoCentavos: 200_000,
            PlazoMaxMeses: 12,
            PctEncajeMillonesimas: 0,
            GarantesRequeridos: 0,
            VigenteDesde: FechaHoy,
            ResolucionId: ctx.ResolucionId,
            EvaluacionRiesgo: new EvaluacionRiesgoEntrada("Riesgo básico", "BAJO", "Seguimiento", FechaHoy),
            ActivarAlDefinir: true), ct);
        Assert.True(creado.Exito, creado.Error?.Mensaje);

        var resSuspension = await SembrarResolucionDirectivoAsync(conexion, "RES-DIR-SUSP-01", "REGLAMENTO", ct);
        var suspendido = await servicio.SuspenderProductoCredito(
            new SuspenderProductoCreditoComando(Guid.CreateVersion7(), creado.Datos!.ProductoId, resSuspension), ct);
        Assert.True(suspendido.Exito, suspendido.Error?.Mensaje);
        Assert.Equal("SUSPENDIDO", suspendido.Datos!.Estado);
        Assert.Equal(resSuspension, suspendido.Datos.ResolucionId);

        var resRetiro = await SembrarResolucionDirectivoAsync(conexion, "RES-DIR-RET-01", "REGLAMENTO", ct);
        var retirado = await servicio.RetirarProductoCredito(
            new RetirarProductoCreditoComando(Guid.CreateVersion7(), creado.Datos.ProductoId, resRetiro, FechaHoy), ct);
        Assert.True(retirado.Exito, retirado.Error?.Mensaje);
        Assert.Equal("RETIRADO", retirado.Datos!.Estado);
        Assert.Equal(FechaHoy, retirado.Datos.VigenteHasta);

        // Verifica disparador de protección de borrado (E-DAT-001) sobre cre_producto_credito
        var traductor = scope.ServiceProvider.GetRequiredService<ITraductorErrores>();
        var ex = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync("DELETE FROM cre_producto_credito WHERE producto_id = @id;", new { id = creado.Datos.ProductoId.ToString("D") }));
        Assert.Equal("E-DAT-001", traductor.Traducir(ex).Codigo);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-64/CA-5")]
    [Trait("Criterio", "SCRUM-64/CA-6")]
    public async Task DefinirProductoCredito_ComandoRepetido_DevuelveResultadoOriginalSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        var (segmentoId, _) = await SembrarSegmentoConTasaAsync(conexion, "SEG_IDEM", "Segmento idempotencia", 210_000, ct);

        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeCredito.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeCredito>();

        var comando = new DefinirProductoCreditoComando(
            Guid.CreateVersion7(),
            "CRE_IDEM_01",
            "Crédito idempotente",
            segmentoId,
            NuevoSegmento: null,
            Metodo: "FRANCES",
            TasaNominalAnualMillonesimas: 170_000,
            MontoMinimoCentavos: 25_000,
            MontoMaximoCentavos: 250_000,
            PlazoMaxMeses: 12,
            PctEncajeMillonesimas: 0,
            GarantesRequeridos: 0,
            VigenteDesde: FechaHoy,
            ResolucionId: ctx.ResolucionId,
            EvaluacionRiesgo: new EvaluacionRiesgoEntrada("Riesgo bajo", "BAJO", "Control estándar", FechaHoy),
            ActivarAlDefinir: true);

        var primero = await servicio.DefinirProductoCredito(comando, ct);
        var segundo = await servicio.DefinirProductoCredito(comando, ct);

        Assert.True(primero.Exito, primero.Error?.Mensaje);
        Assert.True(segundo.Exito, segundo.Error?.Mensaje);
        Assert.Equal(primero.Datos!.ProductoId, segundo.Datos!.ProductoId);

        var total = await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM cmp_producto_financiero WHERE codigo = 'CRE_IDEM_01';");
        Assert.Equal(1L, total);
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

    private sealed record ContextoDirectivo(Guid UsuarioId, Guid SesionId, Guid ResolucionId);

    private async Task<ContextoDirectivo> PrepararRepresentanteLegal(SqliteConnection conexion, CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioDefinirProductoDeCredito.RolPermitido },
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
                permiso = ServicioDefinirProductoDeCredito.PermisoDefinirProductoDeCredito,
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

        var resolucionId = await SembrarResolucionDirectivoAsync(conexion, "RES-DIR-CRE-01", "REGLAMENTO", ct);
        return new ContextoDirectivo(usuarioId, sesionId, resolucionId);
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
            texto: "Aprueba producto de crédito en sesión ordinaria.");

    private static async Task<Guid> ObtenerNormaVigenteAsync(SqliteConnection conexion, CancellationToken ct)
    {
        var normaIdTexto = await conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT norma_id FROM reg_norma ORDER BY vigente_desde ASC LIMIT 1;",
            cancellationToken: ct));
        Assert.NotNull(normaIdTexto);
        return Guid.Parse(normaIdTexto);
    }

    private static async Task<(Guid SegmentoId, Guid TasaMaximaId)> SembrarSegmentoConTasaAsync(
        SqliteConnection conexion,
        string codigo,
        string nombre,
        long tasaMaximaMillonesimas,
        CancellationToken ct)
    {
        var normaId = await ObtenerNormaVigenteAsync(conexion, ct);
        var segmentoId = Guid.CreateVersion7();
        var tasaMaximaId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT INTO cre_segmento_credito (segmento_id, codigo, nombre) VALUES (@segmentoId, @codigo, @nombre);",
            new { segmentoId = segmentoId.ToString("D"), codigo, nombre },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO cre_tasa_maxima (tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, vigente_hasta, registrado_en)
            VALUES (@tasaMaximaId, @segmentoId, @normaId, @tasa, '2026-01-01', NULL, '2026-01-01T00:00:00.000Z');
            """,
            new
            {
                tasaMaximaId = tasaMaximaId.ToString("D"),
                segmentoId = segmentoId.ToString("D"),
                normaId = normaId.ToString("D"),
                tasa = tasaMaximaMillonesimas,
            },
            cancellationToken: ct));

        return (segmentoId, tasaMaximaId);
    }
}
