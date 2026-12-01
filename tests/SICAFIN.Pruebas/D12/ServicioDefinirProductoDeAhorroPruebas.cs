using System.Collections;
using System.Reflection;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.D12;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.D12;
using SICAFIN.Servicio.Modulos.D13;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D12;

[Trait("Historia", "SCRUM-38")]
public sealed class ServicioDefinirProductoDeAhorroPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 28);

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task DefinirProductoAhorro_ConResolucionAsambleaYEvaluacion_ActivaYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "GOBIERNO", quorum: 1);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var resultado = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(),
            "AHO_VISTA",
            "Ahorro a la vista",
            MontoMinimoAperturaCentavos: 1000,
            SaldoMinimoCentavos: 500,
            Retirable: true,
            CodigoComponente: "AHORRO_VISTA",
            AportePeriodicoCentavos: null,
            Periodicidad: null,
            TasaNominalAnualMillonesimas: 25_000,
            FechaHoy,
            ctx.ResolucionId,
            new EvaluacionRiesgoEntrada(
                "Fraccionamiento de depósitos",
                "BAJO",
                "Límites y alerta temprana UAFE",
                FechaHoy),
            ActivarAlDefinir: true), ct);

        Assert.True(resultado.EsExito);
        Assert.Equal("ACTIVO", resultado.Valor.Estado);
        Assert.Equal(1000L, resultado.Valor.MontoMinimoAperturaCentavos);
        Assert.NotNull(resultado.Valor.Componente);
        Assert.Equal(500L, resultado.Valor.Componente!.SaldoMinimoCentavos);
        Assert.True(resultado.Valor.Componente.Activo);
        Assert.True(resultado.Valor.Componente.Retirable);
        Assert.Null(resultado.Valor.Componente.Periodicidad);
        Assert.Single(resultado.Valor.Componente.Tasas);
        Assert.Equal(25_000L, resultado.Valor.Componente.Tasas[0].TasaNominalAnualMillonesimas);

        var listado = await servicio.ConsultarProductosAhorro(soloActivos: true, ct);
        Assert.True(listado.EsExito);
        var unico = Assert.Single(listado.Valor);
        Assert.Equal(resultado.Valor.ProductoId, unico.ProductoId);

        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task DefinirProductoAhorro_ConOrganoDirectivoYTasaCero_EsAceptado()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "DIRECTIVO", quorum: 1);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var definicion = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(),
            "AHO_DIRECTIVO",
            "Ahorro comunal a la vista",
            MontoMinimoAperturaCentavos: 2000,
            SaldoMinimoCentavos: 0,
            Retirable: true,
            CodigoComponente: null,
            AportePeriodicoCentavos: null,
            Periodicidad: null,
            TasaNominalAnualMillonesimas: 0,
            FechaHoy,
            ctx.ResolucionId,
            new EvaluacionRiesgoEntrada("Riesgo operativo mínimo", "BAJO", "Revisión periódica", FechaHoy),
            ActivarAlDefinir: true), ct);

        Assert.True(definicion.EsExito);
        Assert.Equal("ACTIVO", definicion.Valor.Estado);
        Assert.Equal(0L, definicion.Valor.Componente!.Tasas[0].TasaNominalAnualMillonesimas);

        var nuevaTasa = await servicio.FijarTasaAhorro(new FijarTasaAhorroComando(
            Guid.CreateVersion7(),
            definicion.Valor.ProductoId,
            30_000,
            FechaHoy.AddDays(5),
            ctx.ResolucionId), ct);
        Assert.True(nuevaTasa.EsExito);
        Assert.Equal(30_000L, nuevaTasa.Valor.TasaNominalAnualMillonesimas);

        var tasasEnBase = await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM aho_tasa_ahorro WHERE componente_id = @compId;",
            new { compId = definicion.Valor.Componente.ComponenteId.ToString("D") });
        Assert.Equal(2L, tasasEnBase);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task SuspenderYReactivar_ActualizaEstadoProductoYComponente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var creado = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: true), ct);
        Assert.True(creado.EsExito);

        var resSuspension = await SembrarResolucion(conexion, "GOBIERNO", quorum: 1, ct);
        var suspendido = await servicio.Suspender(
            new SuspenderProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resSuspension), ct);
        Assert.True(suspendido.EsExito);
        Assert.Equal("SUSPENDIDO", suspendido.Valor.Estado);
        Assert.False(suspendido.Valor.Componente!.Activo);

        var resReactivacion = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 1, ct);
        var reactivado = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resReactivacion), ct);
        Assert.True(reactivado.EsExito);
        Assert.Equal("ACTIVO", reactivado.Valor.Estado);
        Assert.True(reactivado.Valor.Componente!.Activo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-3")]
    public async Task DefinirOActivar_SinEvaluacionDeRiesgo_NoActivaProducto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var intentoDirecto = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(), "AHO_SIN_EVAL", "Sin evaluación", 500, 100, true, null, null, null, 10_000,
            FechaHoy, ctx.ResolucionId, null, ActivarAlDefinir: true), ct);
        Assert.True(intentoDirecto.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", intentoDirecto.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM cmp_producto_financiero;"));

        var borrador = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(), "AHO_EVAL", "En evaluación", 500, 100, true, null, null, null, 10_000,
            FechaHoy, ctx.ResolucionId, null, ActivarAlDefinir: false), ct);
        Assert.True(borrador.EsExito);
        Assert.Equal("EN_EVALUACION", borrador.Valor.Estado);

        var activarSinEval = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), borrador.Valor.ProductoId, ctx.ResolucionId, null), ct);
        Assert.True(activarSinEval.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", activarSinEval.Error.Codigo);

        var activarConEval = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(
                Guid.CreateVersion7(),
                borrador.Valor.ProductoId,
                ctx.ResolucionId,
                new EvaluacionRiesgoEntrada("Uso como cuenta puente", "MEDIO", "Monitoreo mensual", FechaHoy)), ct);
        Assert.True(activarConEval.EsExito);
        Assert.Equal("ACTIVO", activarConEval.Valor.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task RetirarProducto_CierraVigenciaEImpideReactivacion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var creado = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: true), ct);
        Assert.True(creado.EsExito);

        var fechaCierre = FechaHoy.AddDays(15);
        var retirado = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, ctx.ResolucionId, fechaCierre), ct);
        Assert.True(retirado.EsExito);
        Assert.Equal("RETIRADO", retirado.Valor.Estado);
        Assert.Equal(fechaCierre, retirado.Valor.VigenteHasta);
        Assert.False(retirado.Valor.Componente!.Activo);

        var reactivar = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, ctx.ResolucionId), ct);
        Assert.True(reactivar.EsFallo);
        Assert.Equal(CodigosError.Cmp001, reactivar.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-6")]
    public async Task DefinirProductoAhorro_FondoSolidarioOEncaje_RechazaSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var fondo = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(), "AHO_VISTA", "Fondo", 0, 0, false, "FONDO_SOLIDARIO", null, null, 0,
            FechaHoy, ctx.ResolucionId, null, ActivarAlDefinir: false), ct);
        Assert.True(fondo.EsFallo);
        Assert.Equal("E-AHO-FUERA-ALCANCE", fondo.Error.Codigo);

        var encaje = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(), "AHO_VISTA", "Encaje", 0, 0, false, "ENCAJE", null, null, 0,
            FechaHoy, ctx.ResolucionId, null, ActivarAlDefinir: false), ct);
        Assert.True(encaje.EsFallo);
        Assert.Equal("E-AHO-COMPONENTE-INVALIDO", encaje.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM cmp_producto_financiero;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-7")]
    public async Task DefinirProductoAhorro_ComandoRepetido_DevuelveOriginalYRechazaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var comando = ComandoValido(ctx.ResolucionId, activar: true);
        var primero = await servicio.DefinirProductoAhorro(comando, ct);
        var repetido = await servicio.DefinirProductoAhorro(comando, ct);

        Assert.True(primero.EsExito);
        Assert.True(repetido.EsExito);
        Assert.Equal(primero.Valor.ProductoId, repetido.Valor.ProductoId);
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM cmp_producto_financiero;"));

        var conflicto = await servicio.DefinirProductoAhorro(comando with { Nombre = "Nombre distinto" }, ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-9")]
    public async Task ActivarSegundoProductoAhorro_YSegundoCandadoDisparadoresSqlite_Rechazan()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var primero = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: true, codigo: "AHO_1"), ct);
        Assert.True(primero.EsExito);

        var segundoActivo = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: true, codigo: "AHO_2"), ct);
        Assert.True(segundoActivo.EsFallo);
        Assert.Equal("E-AHO-UNICO-ACTIVO", segundoActivo.Error.Codigo);

        // Verificar también segundo candado físico en SQLite (índice único parcial y triggers ES-14 / versionado / cierre / solape / no_delete).
        var traductor = scope.ServiceProvider.GetRequiredService<SICAFIN.Aplicacion.Puertos.ITraductorErrores>();
        var productoBorradorId = Guid.CreateVersion7().ToString("D");
        var evalBorradorId = Guid.CreateVersion7().ToString("D");

        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'AHORRO', 'AHO_SEG', 'Segundo', 'EN_EVALUACION', 0, @resId, '2026-11-28');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo', 'BAJO', 'Control', @resId, '2026-11-28');
            """, new { prodId = productoBorradorId, evalId = evalBorradorId, resId = ctx.ResolucionId.ToString("D") }, cancellationToken: ct));

        var exUnico = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = @evalId WHERE producto_id = @prodId;",
            new { prodId = productoBorradorId, evalId = evalBorradorId }));
        Assert.Equal(CodigosError.PersistenciaDuplicado, traductor.Traducir(exUnico).Codigo);

        var exEstado = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE cmp_producto_financiero SET estado = 'RETIRADO' WHERE producto_id = @prodId;",
            new { prodId = productoBorradorId }));
        Assert.Equal(CodigosError.Cmp001, traductor.Traducir(exEstado).Codigo);

        var exVersionado = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE cmp_producto_financiero SET nombre = 'Modificado' WHERE producto_id = @prodId;",
            new { prodId = productoBorradorId }));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exVersionado).Codigo);

        var exNoDeleteProd = Assert.Throws<SqliteException>(() => conexion.Execute(
            "DELETE FROM cmp_producto_financiero WHERE producto_id = @prodId;",
            new { prodId = productoBorradorId }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exNoDeleteProd).Codigo);

        var exSoloInsercionEval = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE pla_evaluacion_riesgo_producto SET controles = 'Otro' WHERE evaluacion_riesgo_id = @evalId;",
            new { evalId = evalBorradorId }));
        Assert.Equal(CodigosError.Dat002, traductor.Traducir(exSoloInsercionEval).Codigo);

        var compId = primero.Valor.Componente!.ComponenteId.ToString("D");
        var exNoDeleteComp = Assert.Throws<SqliteException>(() => conexion.Execute(
            "DELETE FROM aho_componente_ahorro WHERE componente_id = @compId;",
            new { compId }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exNoDeleteComp).Codigo);

        var exNoDelete = Assert.Throws<SqliteException>(() => conexion.Execute(
            "DELETE FROM aho_tasa_ahorro WHERE componente_id = @compId;",
            new { compId }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exNoDelete).Codigo);

        var tasaId = primero.Valor.Componente.Tasas[0].TasaId.ToString("D");
        var exVersionadoTasa = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE aho_tasa_ahorro SET tasa_nominal_anual = 99000 WHERE tasa_id = @tasaId;",
            new { tasaId }));
        Assert.Equal(CodigosError.Dat003, traductor.Traducir(exVersionadoTasa).Codigo);

        // E-DAT-004: cierre_vigencia en tasa y producto tras primer cierre.
        conexion.Execute("UPDATE aho_tasa_ahorro SET vigente_hasta = '2026-12-01' WHERE tasa_id = @tasaId;", new { tasaId });
        var exCierreTasa = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE aho_tasa_ahorro SET vigente_hasta = '2026-12-05' WHERE tasa_id = @tasaId;", new { tasaId }));
        Assert.Equal(CodigosError.Dat004, traductor.Traducir(exCierreTasa).Codigo);

        var prodActivoId = primero.Valor.ProductoId.ToString("D");
        conexion.Execute("UPDATE cmp_producto_financiero SET estado = 'RETIRADO', vigente_hasta = '2026-12-01' WHERE producto_id = @prodId;", new { prodId = prodActivoId });
        var exCierreProd = Assert.Throws<SqliteException>(() => conexion.Execute(
            "UPDATE cmp_producto_financiero SET vigente_hasta = '2026-12-05' WHERE producto_id = @prodId;", new { prodId = prodActivoId }));
        Assert.Equal(CodigosError.Dat004, traductor.Traducir(exCierreProd).Codigo);

        var exSolape = Assert.Throws<SqliteException>(() => conexion.Execute(
            """
            INSERT INTO aho_tasa_ahorro (tasa_id, componente_id, tasa_nominal_anual, vigente_desde, resolucion_id)
            VALUES (@tasaId, @compId, 10000, '2026-11-28', @resId);
            """,
            new { tasaId = Guid.CreateVersion7().ToString("D"), compId, resId = ctx.ResolucionId.ToString("D") }));
        Assert.Equal(CodigosError.Dat006, traductor.Traducir(exSolape).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    public async Task AutorizacionYOrganoCompetente_RechazaPermisoFaltanteYOrganoNoCompetente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "CONTROL", quorum: 1);
        using var proveedor = CrearProveedor();

        // 1. Sesión sin autenticación.
        using (var scope = proveedor.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();
            var sinSesion = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: false), ct);
            Assert.True(sinSesion.EsFallo);
            Assert.Equal("E-SEG-PERMISO", sinSesion.Error.Codigo);
        }

        // 2. Resolución de órgano de CONTROL (no competente).
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using (var scope = proveedor.CreateScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();
            var resControl = await servicio.DefinirProductoAhorro(ComandoValido(ctx.ResolucionId, activar: false), ct);
            Assert.True(resControl.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", resControl.Error.Codigo);

            // 3. Resolución sin cuórum en órgano DIRECTIVO.
            var resSinQuorum = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 0, ct);
            var sinQuorum = await servicio.DefinirProductoAhorro(ComandoValido(resSinQuorum, activar: false), ct);
            Assert.True(sinQuorum.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", sinQuorum.Error.Codigo);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task GrpcYModulo_TraducenComandosYConsultasCorrectamente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "DIRECTIVO", quorum: 1);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);

        // Verifica descubrimiento automático vía RegistroServicios (U-01 CA-11).
        var serviciosDi = new ServiceCollection();
        serviciosDi.AddLogging();
        using var configDi = new ConfigurationManager();
        var modulos = RegistroServicios.Registrar(serviciosDi, configDi);
        Assert.Contains(modulos, m => m is ModuloNormasYParametros);

        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var grpc = new NormasYParametrosGrpc(scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>());
        var callCtx = new ContextoGrpcPrueba(ct);

        var metodoDefinir = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.DefinirProductoAhorro))!;
        var metodoActivar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.ActivarProductoAhorro))!;
        var metodoSuspender = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.SuspenderProductoAhorro))!;
        var metodoRetirar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.RetirarProductoAhorro))!;
        var metodoFijarTasa = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.FijarTasaAhorro))!;
        var metodoConsultar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.ConsultarProductosAhorro))!;

        var solicitudInvalida = CrearContrato("D12.DefinirProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", "no-es-uuid"))),
            ("resolucion_id", ctx.ResolucionId.ToString("D")),
            ("vigente_desde", "2026-11-28"));
        var invalida = await InvocarGrpcAsync(grpc, metodoDefinir, solicitudInvalida, callCtx);
        Assert.Equal("E-AHO-SOLICITUD", LeerCampo<string>(LeerCampo<IMessage>(invalida, "error"), "codigo"));

        var solicitudValida = CrearContrato("D12.DefinirProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("codigo", "AHO_GRPC"),
            ("nombre", "Ahorro gRPC"),
            ("monto_minimo_apertura_centavos", 1500L),
            ("saldo_minimo_centavos", 500L),
            ("retirable", true),
            ("codigo_componente", "AHORRO_VISTA"),
            ("tasa_nominal_anual_millonesimas", 40_000L),
            ("vigente_desde", "2026-11-28"),
            ("resolucion_id", ctx.ResolucionId.ToString("D")),
            ("evaluacion_riesgo", CrearContrato("D12.EvaluacionRiesgoProductoDatos",
                ("riesgos_identificados", "Efectivo sin justificación"),
                ("nivel_riesgo", "BAJO"),
                ("controles", "Declaración origen lícito"),
                ("fecha", "2026-11-28"))),
            ("activar_al_definir", true));

        var respuesta = await InvocarGrpcAsync(grpc, metodoDefinir, solicitudValida, callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(respuesta, "error"));
        var productoDto = LeerCampo<IMessage>(respuesta, "producto");
        var productoIdTexto = LeerCampo<string>(productoDto, "producto_id");
        Assert.Equal("ACTIVO", LeerCampo<string>(productoDto, "estado"));
        Assert.Equal(500L, LeerCampo<long>(LeerCampo<IMessage>(productoDto, "componente"), "saldo_minimo_centavos"));

        var resTasa = await InvocarGrpcAsync(grpc, metodoFijarTasa, CrearContrato("D12.FijarTasaAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("tasa_nominal_anual_millonesimas", 45_000L),
            ("vigente_desde", "2026-11-29"),
            ("resolucion_id", ctx.ResolucionId.ToString("D"))), callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(resTasa, "error"));
        Assert.Equal(45_000L, LeerCampo<long>(LeerCampo<IMessage>(resTasa, "tasa"), "tasa_nominal_anual_millonesimas"));

        var resSuspender = await InvocarGrpcAsync(grpc, metodoSuspender, CrearContrato("D12.SuspenderProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", ctx.ResolucionId.ToString("D"))), callCtx);
        Assert.Equal("SUSPENDIDO", LeerCampo<string>(LeerCampo<IMessage>(resSuspender, "producto"), "estado"));

        var resActivar = await InvocarGrpcAsync(grpc, metodoActivar, CrearContrato("D12.ActivarProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", ctx.ResolucionId.ToString("D"))), callCtx);
        Assert.Equal("ACTIVO", LeerCampo<string>(LeerCampo<IMessage>(resActivar, "producto"), "estado"));

        var listado = await InvocarGrpcAsync(grpc, metodoConsultar,
            CrearContrato("D12.ConsultarProductosAhorroSolicitud", ("solo_activos", true)), callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(listado, "error"));
        Assert.Single(LeerCampo<IList>(listado, "productos"));

        var resRetirar = await InvocarGrpcAsync(grpc, metodoRetirar, CrearContrato("D12.RetirarProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", ctx.ResolucionId.ToString("D")),
            ("vigente_hasta", "")), callCtx);
        Assert.Equal("RETIRADO", LeerCampo<string>(LeerCampo<IMessage>(resRetirar, "producto"), "estado"));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static IMessage CrearContrato(string nombreRelativo, params (string Campo, object Valor)[] valores)
    {
        var contratos = Assembly.Load("SICAFIN.Contratos");
        var tipo = contratos.GetType($"SICAFIN.Contratos.{nombreRelativo}", throwOnError: true)!;
        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in valores)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static T? LeerCampoOpcional<T>(IMessage mensaje, string campo) where T : class =>
        mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje) as T;

    private static async Task<IMessage> InvocarGrpcAsync(
        NormasYParametrosGrpc grpc,
        MethodInfo metodo,
        IMessage solicitud,
        ServerCallContext callCtx)
    {
        dynamic tarea = metodo.Invoke(grpc, [solicitud, callCtx])!;
        return (IMessage)await tarea;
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

    private static DefinirProductoAhorroComando ComandoValido(
        Guid resolucionId,
        bool activar,
        string codigo = "AHO_VISTA") => new(
            Guid.CreateVersion7(),
            codigo,
            "Ahorro a la vista",
            MontoMinimoAperturaCentavos: 1000,
            SaldoMinimoCentavos: 500,
            Retirable: true,
            CodigoComponente: "AHORRO_VISTA",
            AportePeriodicoCentavos: null,
            Periodicidad: null,
            TasaNominalAnualMillonesimas: 25_000,
            FechaHoy,
            resolucionId,
            new EvaluacionRiesgoEntrada("Operaciones en efectivo", "BAJO", "Umbral y seguimiento", FechaHoy),
            activar);

    private async Task<(Guid UsuarioId, Guid SesionId, Guid ResolucionId)> PrepararRepresentanteLegal(
        SqliteConnection conexion,
        CancellationToken ct,
        string tipoOrgano = "GOBIERNO",
        int quorum = 1)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioDefinirProductoDeAhorro.RolPermitido },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition("""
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
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                persona = persona.ToString("D"),
                usuario = usuario.ToString("D"),
                sesion = sesion.ToString("D"),
                rolId,
                permiso = ServicioDefinirProductoDeAhorro.PermisoDefinirProductoDeAhorro,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        var resolucion = await SembrarResolucion(conexion, tipoOrgano, quorum, ct);
        return (usuario, sesion, resolucion);
    }

    private static async Task<Guid> SembrarResolucion(
        SqliteConnection conexion,
        string tipoOrgano,
        int quorum,
        CancellationToken ct)
    {
        var organo = Guid.CreateVersion7();
        var reunion = Guid.CreateVersion7();
        var acta = Guid.CreateVersion7();
        var resolucion = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, @tipoOrgano, 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@reunion, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-11-28T09:00:00.000Z', 10, 8, @quorum, 1);
            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_por, politica_retencion_id)
            VALUES (@acta, 'Acta producto ahorro', 'ACTA', 'INTERNA', @huella, 128, @sistema,
                (SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL'));
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id)
            VALUES (@resolucion, @reunion, 'RES-D12-01', 'OTRA', 'Aprueba condiciones del producto de ahorro.', 8, 0, 0, 0, @acta);
            """,
            new
            {
                organo = organo.ToString("D"),
                tipoOrgano,
                reunion = reunion.ToString("D"),
                quorum,
                acta = acta.ToString("D"),
                resolucion = resolucion.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return resolucion;
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.d12.v1.ServicioNormasYParametros/Prueba";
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
