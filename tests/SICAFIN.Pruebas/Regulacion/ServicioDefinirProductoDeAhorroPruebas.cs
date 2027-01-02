using System.Collections;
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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
#if !SOLO_BACKEND
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
#endif
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Gobierno;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Historia", "SCRUM-38")]
public sealed class ServicioDefinirProductoDeAhorroPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 11, 26);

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
            CodigoModalidad: "AHORRO_VISTA",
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
        Assert.NotNull(resultado.Valor.Condiciones);
        Assert.Equal(500L, resultado.Valor.Condiciones!.SaldoMinimoCentavos);
        Assert.True(resultado.Valor.Condiciones.Activo);
        Assert.True(resultado.Valor.Condiciones.Retirable);
        Assert.Null(resultado.Valor.Condiciones.Periodicidad);
        Assert.Single(resultado.Valor.Condiciones.Tasas);
        Assert.Equal(25_000L, resultado.Valor.Condiciones.Tasas[0].TasaNominalAnualMillonesimas);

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
            CodigoModalidad: null,
            AportePeriodicoCentavos: null,
            Periodicidad: null,
            TasaNominalAnualMillonesimas: 0,
            FechaHoy,
            ctx.ResolucionId,
            new EvaluacionRiesgoEntrada("Riesgo operativo mínimo", "BAJO", "Revisión periódica", FechaHoy),
            ActivarAlDefinir: true), ct);

        Assert.True(definicion.EsExito);
        Assert.Equal("ACTIVO", definicion.Valor.Estado);
        Assert.Equal(0L, definicion.Valor.Condiciones!.Tasas[0].TasaNominalAnualMillonesimas);

        var resNuevaTasa = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "TASAS",
            numero: "RES-DIR-TAS-02",
            texto: "Aprueba ajuste de tasa pasiva nominal anual del producto de ahorro comunal a la vista.");
        var nuevaTasa = await servicio.FijarTasaAhorro(new FijarTasaAhorroComando(
            Guid.CreateVersion7(),
            definicion.Valor.ProductoId,
            30_000,
            FechaHoy.AddDays(5),
            resNuevaTasa), ct);
        Assert.True(nuevaTasa.EsExito);
        Assert.Equal(30_000L, nuevaTasa.Valor.TasaNominalAnualMillonesimas);
        Assert.Equal(resNuevaTasa, nuevaTasa.Valor.ResolucionId);

        var tasasEnBase = await conexion.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM aho_tasa_ahorro WHERE version_producto_id = @compId;",
            new { compId = definicion.Valor.Condiciones.VersionProductoId.ToString("D") });
        Assert.Equal(2L, tasasEnBase);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task SuspenderYReactivar_ActualizaEstadoProductoYVersion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var resAlta = ctx.ResolucionId;
        var cmdAltaId = Guid.CreateVersion7();
        var creado = await servicio.DefinirProductoAhorro(
            ComandoValido(resAlta, activar: true) with { ComandoId = cmdAltaId },
            ct);
        Assert.True(creado.EsExito);
        Assert.Equal(resAlta, creado.Valor.ResolucionId);

        var resSuspension = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GOB-SUSP-01",
            texto: "Suspende expresamente la comercialización y operación del producto de ahorro a la vista.");
        Assert.NotEqual(resAlta, resSuspension);
        var cmdSuspensionId = Guid.CreateVersion7();
        var suspendido = await servicio.Suspender(
            new SuspenderProductoAhorroComando(cmdSuspensionId, creado.Valor.ProductoId, resSuspension), ct);
        Assert.True(suspendido.EsExito);
        Assert.Equal("SUSPENDIDO", suspendido.Valor.Estado);
        Assert.Equal(resSuspension, suspendido.Valor.ResolucionId);
        Assert.False(suspendido.Valor.Condiciones!.Activo);
        Assert.Equal(resSuspension, suspendido.Valor.Condiciones.ResolucionId);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            creado.Valor.ProductoId,
            cmdSuspensionId,
            "SuspenderProductoAhorro",
            estadoAnterior: "ACTIVO",
            resolucionAnterior: resAlta,
            estadoNuevo: "SUSPENDIDO",
            resolucionNueva: resSuspension,
            vigenteHastaEsperado: null,
            ct);

        var resReactivacion = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-REACT-01",
            texto: "Reactiva el producto de ahorro a la vista manteniendo la evaluación de riesgo vigente.");
        Assert.NotEqual(resAlta, resReactivacion);
        Assert.NotEqual(resSuspension, resReactivacion);
        var reactivarConNuevaEval = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(
                Guid.CreateVersion7(),
                creado.Valor.ProductoId,
                resReactivacion,
                new EvaluacionRiesgoEntrada("Intento de reemplazo", "ALTO", "No debe aceptarse", FechaHoy)),
            ct);
        Assert.True(reactivarConNuevaEval.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-EXISTENTE", reactivarConNuevaEval.Error.Codigo);

        var cmdReactivacionId = Guid.CreateVersion7();
        var reactivado = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(cmdReactivacionId, creado.Valor.ProductoId, resReactivacion), ct);
        Assert.True(reactivado.EsExito);
        Assert.Equal("ACTIVO", reactivado.Valor.Estado);
        Assert.Equal(resReactivacion, reactivado.Valor.ResolucionId);
        Assert.True(reactivado.Valor.Condiciones!.Activo);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            creado.Valor.ProductoId,
            cmdReactivacionId,
            "ActivarProductoAhorro",
            estadoAnterior: "SUSPENDIDO",
            resolucionAnterior: resSuspension,
            estadoNuevo: "ACTIVO",
            resolucionNueva: resReactivacion,
            vigenteHastaEsperado: null,
            ct);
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

        var evalFuturaAlDefinir = await servicio.DefinirProductoAhorro(new DefinirProductoAhorroComando(
            Guid.CreateVersion7(), "AHO_EVAL_FUTURA", "Evaluación futura", 500, 100, true, null, null, null, 10_000,
            FechaHoy, ctx.ResolucionId,
            new EvaluacionRiesgoEntrada("Riesgo futuro", "MEDIO", "Control futuro", FechaHoy.AddDays(1)),
            ActivarAlDefinir: true), ct);
        Assert.True(evalFuturaAlDefinir.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", evalFuturaAlDefinir.Error.Codigo);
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

        var activarEvalFutura = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(
                Guid.CreateVersion7(),
                borrador.Valor.ProductoId,
                ctx.ResolucionId,
                new EvaluacionRiesgoEntrada("Evaluación posterior", "MEDIO", "Control", FechaHoy.AddDays(1))), ct);
        Assert.True(activarEvalFutura.EsFallo);
        Assert.Equal("E-AHO-EVALUACION-RIESGO", activarEvalFutura.Error.Codigo);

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

        var resAlta = ctx.ResolucionId;
        var comandoBase = ComandoValido(resAlta, activar: true) with { VigenteDesde = FechaHoy.AddDays(-5) };
        var creado = await servicio.DefinirProductoAhorro(comandoBase, ct);
        Assert.True(creado.EsExito);

        var resRetiro = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GOB-RET-01",
            texto: "Retira definitivamente el producto de ahorro a la vista de la oferta institucional.");
        Assert.NotEqual(resAlta, resRetiro);

        var retiroRetroactivo = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resRetiro, FechaHoy.AddDays(-1)), ct);
        Assert.True(retiroRetroactivo.EsFallo);
        Assert.Equal("E-AHO-FECHA-INVALIDA", retiroRetroactivo.Error.Codigo);

        var fechaCierre = FechaHoy.AddDays(15);
        var cmdRetiroId = Guid.CreateVersion7();
        var retirado = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(cmdRetiroId, creado.Valor.ProductoId, resRetiro, fechaCierre), ct);
        Assert.True(retirado.EsExito);
        Assert.Equal("RETIRADO", retirado.Valor.Estado);
        Assert.Equal(resRetiro, retirado.Valor.ResolucionId);
        Assert.Equal(fechaCierre, retirado.Valor.VigenteHasta);
        Assert.False(retirado.Valor.Condiciones!.Activo);
        Assert.Equal(resRetiro, retirado.Valor.Condiciones.ResolucionId);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            creado.Valor.ProductoId,
            cmdRetiroId,
            "RetirarProductoAhorro",
            estadoAnterior: "ACTIVO",
            resolucionAnterior: resAlta,
            estadoNuevo: "RETIRADO",
            resolucionNueva: resRetiro,
            vigenteHastaEsperado: fechaCierre,
            ct);

        var resIntentoReactivar = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-REACT-ERR",
            texto: "Solicitud improcedente de reactivación tras retiro definitivo.");
        var reactivar = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resIntentoReactivar), ct);
        Assert.True(reactivar.EsFallo);
        Assert.Equal(CodigosError.Cmp001, reactivar.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task CicloVidaCompleto_TresResolucionesDistintasAltaSuspensionRetiro_TrazaCadaDecisionEnComandosYBitacora()
    {
        // (la persona decide): el servicio valida formalmente los requisitos D4 (órgano competente,
        // sesión no informativa, cuórum estructural, mayoría/voto dirimente y materia REGLAMENTO/TASAS) y
        // registra trazabilidad exacta de cada ResolucionId; la confirmación material de que el texto sustantivo
        // corresponde a este producto y decisión la realiza el Representante Legal al elegir la resolución
        // desde D4 Gobernanza en PantallaNormativa, sin agregar columnas ni analizar texto libre.
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var resAlta = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GOB-AHO-ALTA-01",
            texto: "Aprueba el producto de ahorro a la vista, sus condiciones operativas y su tasa pasiva inicial.");
        var resSuspension = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-AHO-SUSP-02",
            texto: "Resuelve suspender expresamente la comercialización y operación del producto de ahorro a la vista.");
        var resRetiro = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GOB-AHO-RET-03",
            texto: "Resuelve retirar definitivamente el producto de ahorro a la vista de la oferta de la caja.");

        Assert.NotEqual(resAlta, resSuspension);
        Assert.NotEqual(resSuspension, resRetiro);
        Assert.NotEqual(resAlta, resRetiro);

        // Alta y activación con resolución expresa de aprobación.
        var cmdAltaId = Guid.CreateVersion7();
        var alta = await servicio.DefinirProductoAhorro(
            ComandoValido(resAlta, activar: true, codigo: "AHO_CICLO_TRAZA") with { ComandoId = cmdAltaId },
            ct);
        Assert.True(alta.EsExito);
        Assert.Equal("ACTIVO", alta.Valor.Estado);
        Assert.Equal(resAlta, alta.Valor.ResolucionId);
        Assert.Null(alta.Valor.VigenteHasta);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            alta.Valor.ProductoId,
            cmdAltaId,
            "DefinirProductoAhorro",
            estadoAnterior: "EN_EVALUACION",
            resolucionAnterior: resAlta,
            estadoNuevo: "ACTIVO",
            resolucionNueva: resAlta,
            vigenteHastaEsperado: null,
            ct);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

        // Suspensión con resolución distinta y expresa de suspensión.
        var cmdSuspensionId = Guid.CreateVersion7();
        var suspendido = await servicio.Suspender(
            new SuspenderProductoAhorroComando(cmdSuspensionId, alta.Valor.ProductoId, resSuspension),
            ct);
        Assert.True(suspendido.EsExito);
        Assert.Equal("SUSPENDIDO", suspendido.Valor.Estado);
        Assert.Equal(resSuspension, suspendido.Valor.ResolucionId);
        Assert.Null(suspendido.Valor.VigenteHasta);
        Assert.False(suspendido.Valor.Condiciones!.Activo);
        Assert.Equal(resSuspension, suspendido.Valor.Condiciones.ResolucionId);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            alta.Valor.ProductoId,
            cmdSuspensionId,
            "SuspenderProductoAhorro",
            estadoAnterior: "ACTIVO",
            resolucionAnterior: resAlta,
            estadoNuevo: "SUSPENDIDO",
            resolucionNueva: resSuspension,
            vigenteHastaEsperado: null,
            ct);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

        // Retiro definitivo con tercera resolución distinta y cierre de vigencia.
        var fechaRetiro = FechaHoy.AddDays(10);
        var cmdRetiroId = Guid.CreateVersion7();
        var retirado = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(cmdRetiroId, alta.Valor.ProductoId, resRetiro, fechaRetiro),
            ct);
        Assert.True(retirado.EsExito);
        Assert.Equal("RETIRADO", retirado.Valor.Estado);
        Assert.Equal(resRetiro, retirado.Valor.ResolucionId);
        Assert.Equal(fechaRetiro, retirado.Valor.VigenteHasta);
        Assert.False(retirado.Valor.Condiciones!.Activo);
        Assert.Equal(resRetiro, retirado.Valor.Condiciones.ResolucionId);
        await VerificarTrazabilidadDecisionProducto(
            conexion,
            alta.Valor.ProductoId,
            cmdRetiroId,
            "RetirarProductoAhorro",
            estadoAnterior: "SUSPENDIDO",
            resolucionAnterior: resSuspension,
            estadoNuevo: "RETIRADO",
            resolucionNueva: resRetiro,
            vigenteHastaEsperado: fechaRetiro,
            ct);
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
        Assert.Equal("E-AHO-CONDICIONES-INVALIDO", encaje.Error.Codigo);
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
    public async Task PublicarCondiciones_ConservaLaVersionAnteriorYRechazaEdicionesObsoletas()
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

        var original = primero.Valor.Condiciones!;
        var publicar = new PublicarCondicionesAhorroComando(Guid.CreateVersion7(), primero.Valor.ProductoId,
            original.VersionProductoId, ctx.ResolucionId, 1250, true, 2400, "MENSUAL", 32100);
        var resultado = await servicio.PublicarCondiciones(publicar, ct);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
        var nueva = resultado.Valor.Condiciones!;
        Assert.NotEqual(original.VersionProductoId, nueva.VersionProductoId);
        Assert.Equal(1250, nueva.SaldoMinimoCentavos);
        Assert.Equal(32100, Assert.Single(nueva.Tasas).TasaNominalAnualMillonesimas);

        var repetida = await servicio.PublicarCondiciones(publicar, ct);
        Assert.Equal(nueva.VersionProductoId, repetida.Valor.Condiciones!.VersionProductoId);
        var obsoleta = await servicio.PublicarCondiciones(publicar with { ComandoId = Guid.CreateVersion7() }, ct);
        Assert.Equal("E-AHO-VERSION-OBSOLETA", obsoleta.Error.Codigo);
        var conflicto = await servicio.PublicarCondiciones(publicar with { Retirable = false }, ct);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
        var listado = await servicio.ConsultarProductosAhorro(true, ct);
        Assert.Equal(nueva.VersionProductoId, Assert.Single(listado.Valor).Condiciones!.VersionProductoId);
        Assert.Equal(1L, conexion.ExecuteScalar<long>("""
            SELECT COUNT(*) FROM aho_version_producto v JOIN aho_tasa_ahorro t USING (version_producto_id)
            WHERE v.version_producto_id = @id AND v.numero_version = 1 AND v.activo = 0
              AND v.saldo_minimo = @minimo AND t.tasa_nominal_anual = @tasa AND t.vigente_hasta IS NULL;
            """, new
        {
            id = original.VersionProductoId.ToString("D"),
            minimo = original.SaldoMinimoCentavos,
            tasa = Assert.Single(original.Tasas).TasaNominalAnualMillonesimas
        }));
        Assert.Equal(2L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM aho_version_producto;"));
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-9")]
    public async Task PermiteOfertasDistintasYConservaLaIntegridadDeLasVersiones()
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
        Assert.True(segundoActivo.EsExito);
        Assert.NotEqual(primero.Valor.ProductoId, segundoActivo.Valor.ProductoId);

        var traductor = scope.ServiceProvider.GetRequiredService<SICAFIN.Aplicacion.Puertos.ITraductorErrores>();
        var productoBorradorId = Guid.CreateVersion7().ToString("D");
        var evalBorradorId = Guid.CreateVersion7().ToString("D");

        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@prodId, 'AHORRO', 'AHO_SEG', 'Segundo', 'EN_EVALUACION', 0, @resId, '2026-11-26');
            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalId, @prodId, 'Riesgo', 'BAJO', 'Control', @resId, '2026-11-26');
            """, new { prodId = productoBorradorId, evalId = evalBorradorId, resId = ctx.ResolucionId.ToString("D") }, cancellationToken: ct));

        var exUnico = Assert.Throws<SqliteException>(() => conexion.Execute(
            """
            INSERT INTO aho_version_producto(version_producto_id,producto_id,codigo,activo,retirable,numero_version)
            VALUES(@id,@producto,'VISTA',1,1,2);
            """, new { id = Guid.CreateVersion7().ToString("D"), producto = primero.Valor.ProductoId.ToString("D") }));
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

        var compId = primero.Valor.Condiciones!.VersionProductoId.ToString("D");
        var exNoDeleteComp = Assert.Throws<SqliteException>(() => conexion.Execute(
            "DELETE FROM aho_version_producto WHERE version_producto_id = @compId;",
            new { compId }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exNoDeleteComp).Codigo);

        var exNoDelete = Assert.Throws<SqliteException>(() => conexion.Execute(
            "DELETE FROM aho_tasa_ahorro WHERE version_producto_id = @compId;",
            new { compId }));
        Assert.Equal(CodigosError.Dat001, traductor.Traducir(exNoDelete).Codigo);

        var tasaId = primero.Valor.Condiciones.Tasas[0].TasaId.ToString("D");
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
            INSERT INTO aho_tasa_ahorro (tasa_id, version_producto_id, tasa_nominal_anual, vigente_desde, resolucion_id)
            VALUES (@tasaId, @compId, 10000, '2026-11-26', @resId);
            """,
            new { tasaId = Guid.CreateVersion7().ToString("D"), compId, resId = ctx.ResolucionId.ToString("D") }));
        Assert.Equal(CodigosError.Dat006, traductor.Traducir(exSolape).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task DefinirYActivar_ConVigenciaFuturaOSinTasaVigenteEnFechaOperativa_RechazaYNoOfreceEnActivos()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "GOBIERNO", quorum: 1);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        // 1. Alta con activación inmediata pero vigencia futura respecto a la fecha operativa abierta.
        var altaFuturaActiva = await servicio.DefinirProductoAhorro(
            ComandoValido(ctx.ResolucionId, activar: true, codigo: "AHO_FUTURO_1") with { VigenteDesde = FechaHoy.AddDays(3) },
            ct);
        Assert.True(altaFuturaActiva.EsFallo);
        Assert.Equal("E-AHO-VIGENCIA-INVALIDA", altaFuturaActiva.Error.Codigo);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM cmp_producto_financiero;"));

        // 2. Alta en borrador con vigencia futura y activación posterior antes de que inicie la vigencia.
        var borradorFuturo = await servicio.DefinirProductoAhorro(
            ComandoValido(ctx.ResolucionId, activar: false, codigo: "AHO_FUTURO_2") with { VigenteDesde = FechaHoy.AddDays(3) },
            ct);
        Assert.True(borradorFuturo.EsExito);
        Assert.Equal("EN_EVALUACION", borradorFuturo.Valor.Estado);

        var activarAntesDeVigencia = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), borradorFuturo.Valor.ProductoId, ctx.ResolucionId),
            ct);
        Assert.True(activarAntesDeVigencia.EsFallo);
        Assert.Equal("E-AHO-VIGENCIA-INVALIDA", activarAntesDeVigencia.Error.Codigo);

        var activosTrasRechazo = await servicio.ConsultarProductosAhorro(soloActivos: true, ct);
        Assert.True(activosTrasRechazo.EsExito);
        Assert.Empty(activosTrasRechazo.Valor);

        // 3. Producto vigente cuya única tasa cerró antes de la fecha operativa: reactivación rechazada por falta de tasa vigente.
        var vigente = await servicio.DefinirProductoAhorro(
            ComandoValido(ctx.ResolucionId, activar: true, codigo: "AHO_SIN_TASA_VIG") with { VigenteDesde = FechaHoy.AddDays(-10) },
            ct);
        Assert.True(vigente.EsExito);

        var resSuspension = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GOB-SUSP-VIG",
            texto: "Suspende temporalmente el producto de ahorro antes del vencimiento de su tasa.");
        var suspendido = await servicio.Suspender(
            new SuspenderProductoAhorroComando(Guid.CreateVersion7(), vigente.Valor.ProductoId, resSuspension),
            ct);
        Assert.True(suspendido.EsExito);

        var tasaId = vigente.Valor.Condiciones!.Tasas[0].TasaId.ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE aho_tasa_ahorro SET vigente_hasta = @cierre WHERE tasa_id = @tasaId;",
            new { cierre = FechaHoy.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), tasaId },
            cancellationToken: ct));

        var resReactivacion = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-REACT-VIG",
            texto: "Solicita reactivación del producto de ahorro sin tasa vigente.");
        var reactivarSinTasaVigente = await servicio.ActivarProductoAhorro(
            new ActivarProductoAhorroComando(Guid.CreateVersion7(), vigente.Valor.ProductoId, resReactivacion),
            ct);
        Assert.True(reactivarSinTasaVigente.EsFallo);
        Assert.Equal("E-AHO-TASA-NO-VIGENTE", reactivarSinTasaVigente.Error.Codigo);

        var activosFinales = await servicio.ConsultarProductosAhorro(soloActivos: true, ct);
        Assert.True(activosFinales.EsExito);
        Assert.Empty(activosFinales.Valor);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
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
            var resSinQuorum = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 0, ct, materia: "REGLAMENTO");
            var sinQuorum = await servicio.DefinirProductoAhorro(ComandoValido(resSinQuorum, activar: false), ct);
            Assert.True(sinQuorum.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", sinQuorum.Error.Codigo);

            // 4. Resolución en sesión INFORMATIVA (no vinculante, SEPS-2025-0148 Art. 20 c).
            var resInformativa = await SembrarResolucion(conexion, "GOBIERNO", quorum: 1, ct, materia: "REGLAMENTO", claseSesion: "INFORMATIVA");
            var informativa = await servicio.DefinirProductoAhorro(ComandoValido(resInformativa, activar: false), ct);
            Assert.True(informativa.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", informativa.Error.Codigo);

            // 5. Resolución sin mayoría favorable (SEPS-2025-0148 Art. 35).
            var resSinMayoria = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 1, ct, materia: "REGLAMENTO", votosFavor: 4, votosContra: 4);
            var sinMayoria = await servicio.DefinirProductoAhorro(ComandoValido(resSinMayoria, activar: false), ct);
            Assert.True(sinMayoria.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", sinMayoria.Error.Codigo);

            // 6. Resolución válida de otro trámite (CREDITO u OTRA) rechazada en definición, suspensión y retiro.
            var resMateriaCredito = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 1, ct, materia: "CREDITO");
            var materiaCredito = await servicio.DefinirProductoAhorro(ComandoValido(resMateriaCredito, activar: false), ct);
            Assert.True(materiaCredito.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", materiaCredito.Error.Codigo);

            var resMateriaOtra = await SembrarResolucion(conexion, "DIRECTIVO", quorum: 1, ct, materia: "OTRA");
            var materiaOtraDefinir = await servicio.DefinirProductoAhorro(ComandoValido(resMateriaOtra, activar: false), ct);
            Assert.True(materiaOtraDefinir.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", materiaOtraDefinir.Error.Codigo);

            // 7. Tres resoluciones pertinentes y distintas (alta, suspensión y retiro) frente a una resolución válida de otro trámite (OTRA).
            var resAltaReglamento = await SembrarResolucion(
                conexion,
                "DIRECTIVO",
                quorum: 1,
                ct,
                materia: "REGLAMENTO",
                numero: "RES-DIR-ALTA-07",
                texto: "Aprueba el producto de ahorro a la vista y sus condiciones iniciales.");
            var resSuspensionReglamento = await SembrarResolucion(
                conexion,
                "GOBIERNO",
                quorum: 1,
                ct,
                materia: "REGLAMENTO",
                numero: "RES-GOB-SUSP-07",
                texto: "Suspende expresamente la operación y comercialización del producto de ahorro.");
            var resRetiroReglamento = await SembrarResolucion(
                conexion,
                "DIRECTIVO",
                quorum: 1,
                ct,
                materia: "REGLAMENTO",
                numero: "RES-DIR-RET-07",
                texto: "Retira definitivamente el producto de ahorro de la oferta de la caja.");

            var creado = await servicio.DefinirProductoAhorro(ComandoValido(resAltaReglamento, activar: true, codigo: "AHO_RES_VAL"), ct);
            Assert.True(creado.EsExito);
            Assert.Equal(resAltaReglamento, creado.Valor.ResolucionId);

            var suspenderConOtra = await servicio.Suspender(
                new SuspenderProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resMateriaOtra), ct);
            Assert.True(suspenderConOtra.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", suspenderConOtra.Error.Codigo);

            var suspenderValido = await servicio.Suspender(
                new SuspenderProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resSuspensionReglamento), ct);
            Assert.True(suspenderValido.EsExito);
            Assert.Equal("SUSPENDIDO", suspenderValido.Valor.Estado);
            Assert.Equal(resSuspensionReglamento, suspenderValido.Valor.ResolucionId);

            var retirarConOtra = await servicio.RetirarProducto(
                new RetirarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resMateriaOtra), ct);
            Assert.True(retirarConOtra.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", retirarConOtra.Error.Codigo);

            var retirarValido = await servicio.RetirarProducto(
                new RetirarProductoAhorroComando(Guid.CreateVersion7(), creado.Valor.ProductoId, resRetiroReglamento), ct);
            Assert.True(retirarValido.EsExito);
            Assert.Equal("RETIRADO", retirarValido.Valor.Estado);
            Assert.Equal(resRetiroReglamento, retirarValido.Valor.ResolucionId);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task Gobierno_CuorumEstructuralSegundaConvocatoriaYDirectivo_ValidaArts30Y31()
    {
        // Verificación directa del contrato de persistencia SQL/JSON de D4 (PR #63, SEPS-2025-0148 Arts. 30 y 31);
        // el flujo encadenado D4 -> D12 sin sembrado se prueba en IntegracionGobiernoARegulacion_ResolucionesEmitidasPorGobernanza_HabilitanAltaSuspensionYRetiro.
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        // 1. Asamblea (GOBIERNO / SOCIOS) en 2.ª convocatoria con 50 % exacto (5/10), aunque quorum = 1 en fila cruda: RECHAZADA.
        var resSegundaConv50PorCiento = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 4,
            votosContra: 1,
            sociosHabilitados: 10,
            presentes: 5,
            convocatoriaNumero: 2,
            modalidadAsamblea: "SOCIOS",
            numero: "RES-GOB-2C-50",
            texto: "Intento en segunda convocatoria con asistencia exacta del 50 por ciento.");
        var rechazo50 = await servicio.DefinirProductoAhorro(
            ComandoValido(resSegundaConv50PorCiento, activar: false, codigo: "AHO_2C_50"), ct);
        Assert.True(rechazo50.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", rechazo50.Error.Codigo);

        // 2. Asamblea (GOBIERNO / SOCIOS) en 2.ª convocatoria con >50 % (6/10) y mayoría favorable (4 vs 2): ACEPTADA.
        var resSegundaConvValida = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 4,
            votosContra: 2,
            sociosHabilitados: 10,
            presentes: 6,
            convocatoriaNumero: 2,
            modalidadAsamblea: "SOCIOS",
            numero: "RES-GOB-2C-OK",
            texto: "Aprueba producto de ahorro a la vista en segunda convocatoria con mayoría absoluta de asistentes.");
        var altaValida = await servicio.DefinirProductoAhorro(
            ComandoValido(resSegundaConvValida, activar: true, codigo: "AHO_2C_OK"), ct);
        Assert.True(altaValida.EsExito);
        Assert.Equal("ACTIVO", altaValida.Valor.Estado);
        Assert.Equal(resSegundaConvValida, altaValida.Valor.ResolucionId);

        // 3. Órgano DIRECTIVO colegiado con mayoría estructural (3/5 presentes, 2 a favor vs 1 en contra): ACEPTADA para suspender.
        var resDirectivoColegiado = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 2,
            votosContra: 1,
            sociosHabilitados: 5,
            presentes: 3,
            convocatoriaNumero: 1,
            numero: "RES-DIR-COL-SUSP",
            texto: "Suspende el producto de ahorro por decisión mayoritaria del órgano directivo.");
        var suspendido = await servicio.Suspender(
            new SuspenderProductoAhorroComando(Guid.CreateVersion7(), altaValida.Valor.ProductoId, resDirectivoColegiado), ct);
        Assert.True(suspendido.EsExito);
        Assert.Equal("SUSPENDIDO", suspendido.Valor.Estado);
        Assert.Equal(resDirectivoColegiado, suspendido.Valor.ResolucionId);

        // 4. Órgano DIRECTIVO unipersonal mal formado (habilitados = 2, presentes = 1) rechazado; unipersonal válido (1/1) aceptado para retirar.
        var resUnipersonalInvalido = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 1,
            votosContra: 0,
            sociosHabilitados: 2,
            presentes: 1,
            esUnipersonal: 1,
            numero: "RES-DIR-UNI-ERR",
            texto: "Resolución inconsistente de órgano unipersonal con dos habilitados.");
        var rechazoUnipersonal = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(Guid.CreateVersion7(), altaValida.Valor.ProductoId, resUnipersonalInvalido), ct);
        Assert.True(rechazoUnipersonal.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", rechazoUnipersonal.Error.Codigo);

        var resUnipersonalValido = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 1,
            votosContra: 0,
            sociosHabilitados: 1,
            presentes: 1,
            esUnipersonal: 1,
            numero: "RES-DIR-UNI-RET",
            texto: "Retira definitivamente el producto de ahorro por resolución de órgano directivo unipersonal.");
        var retirado = await servicio.RetirarProducto(
            new RetirarProductoAhorroComando(Guid.CreateVersion7(), altaValida.Valor.ProductoId, resUnipersonalValido), ct);
        Assert.True(retirado.EsExito);
        Assert.Equal("RETIRADO", retirado.Valor.Estado);
        Assert.Equal(resUnipersonalValido, retirado.Valor.ResolucionId);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-5")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task Gobierno_EmpateExactoConYSinVotoDirimentePresidente_ValidaEvidenciaArt35()
    {
        // Contrato exacto D4 de PR #63 (SEPS-2025-0148 Art. 35): UnidadDeTrabajo serializa
        // con JsonSerializerDefaults.Web (camelCase), dejando "votoDirimentePresidente":true en
        // aud_comando_procesado para operacion='ADOPTAR_RESOLUCION' y entidad_tabla='gob_resolucion_organo'.
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararRepresentanteLegal(conexion, ct);
        using var sesion = SesionActual.Establecer(ctx.UsuarioId, "rep.legal", ctx.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]);
        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        // 1. Empate exacto (4 vs 4 de 8 presentes) SIN evidencia en aud_comando_procesado: RECHAZADO.
        var resEmpateSinEvidencia = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 4,
            votosContra: 4,
            sociosHabilitados: 10,
            presentes: 8,
            numero: "RES-DIR-EMP-SIN",
            texto: "Empate exacto sin evidencia auditable de voto dirimente presidencial.");
        var sinEvidencia = await servicio.DefinirProductoAhorro(
            ComandoValido(resEmpateSinEvidencia, activar: true, codigo: "AHO_EMP_SIN"), ct);
        Assert.True(sinEvidencia.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", sinEvidencia.Error.Codigo);

        // 2. Empate exacto con evidencia D4 explícita votoDirimentePresidente = false: RECHAZADO.
        var resEmpateFalso = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 4,
            votosContra: 4,
            sociosHabilitados: 10,
            presentes: 8,
            numero: "RES-DIR-EMP-FALSE",
            texto: "Empate exacto sin ejercicio de voto dirimente.");
        await SembrarEvidenciaAdopcionResolucion(conexion, resEmpateFalso, ctx.SesionId, votoDirimentePresidente: false, ct);
        var conDirimenteFalso = await servicio.DefinirProductoAhorro(
            ComandoValido(resEmpateFalso, activar: true, codigo: "AHO_EMP_FALSE"), ct);
        Assert.True(conDirimenteFalso.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", conDirimenteFalso.Error.Codigo);

        // 3. Empate exacto con abstenciones donde ni +1 supera mitad de presentes (3 vs 3 de 8, (3+1)*2 = 8 no > 8): RECHAZADO.
        var resEmpateInsuficiente = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 2,
            sociosHabilitados: 10,
            presentes: 8,
            numero: "RES-DIR-EMP-INSUF",
            texto: "Empate insuficiente por abstenciones respecto a presentes.");
        await SembrarEvidenciaAdopcionResolucion(conexion, resEmpateInsuficiente, ctx.SesionId, votoDirimentePresidente: true, ct);
        var empateInsuficiente = await servicio.DefinirProductoAhorro(
            ComandoValido(resEmpateInsuficiente, activar: true, codigo: "AHO_EMP_INSUF"), ct);
        Assert.True(empateInsuficiente.EsFallo);
        Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", empateInsuficiente.Error.Codigo);

        // 4. Empate exacto (4 vs 4 de 8 presentes, (4+1)*2 = 10 > 8) CON evidencia D4 votoDirimentePresidente = true: ACEPTADO.
        var resEmpateDirimido = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            votosFavor: 4,
            votosContra: 4,
            sociosHabilitados: 10,
            presentes: 8,
            numero: "RES-DIR-EMP-OK",
            texto: "Aprueba producto de ahorro a la vista mediante voto dirimente de la presidencia.");
        await SembrarEvidenciaAdopcionResolucion(conexion, resEmpateDirimido, ctx.SesionId, votoDirimentePresidente: true, ct);
        var aceptado = await servicio.DefinirProductoAhorro(
            ComandoValido(resEmpateDirimido, activar: true, codigo: "AHO_EMP_OK"), ct);
        Assert.True(aceptado.EsExito);
        Assert.Equal("ACTIVO", aceptado.Valor.Estado);
        Assert.Equal(resEmpateDirimido, aceptado.Valor.ResolucionId);

        // También válido para fijar tasa con materia TASAS y voto dirimente presidencial documentado.
        var resTasaEmpateDirimido = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "TASAS",
            votosFavor: 4,
            votosContra: 4,
            sociosHabilitados: 10,
            presentes: 8,
            numero: "RES-GOB-TAS-EMP-OK",
            texto: "Fija nueva tasa pasiva nominal anual mediante voto dirimente presidencial.");
        await SembrarEvidenciaAdopcionResolucion(conexion, resTasaEmpateDirimido, ctx.SesionId, votoDirimentePresidente: true, ct);
        var tasaDirimida = await servicio.FijarTasaAhorro(new FijarTasaAhorroComando(
            Guid.CreateVersion7(),
            aceptado.Valor.ProductoId,
            35_000,
            FechaHoy.AddDays(1),
            resTasaEmpateDirimido), ct);
        Assert.True(tasaDirimida.EsExito);
        Assert.Equal(resTasaEmpateDirimido, tasaDirimida.Valor.ResolucionId);
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-2")]
    [Trait("Criterio", "SCRUM-38/CA-4")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task IntegracionGobiernoARegulacion_ResolucionesEmitidasPorGobernanza_HabilitanAltaSuspensionYRetiro()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctxRep = await PrepararRepresentanteLegal(conexion, ct, tipoOrgano: "GOBIERNO", quorum: 1);
        var (secUsuarioId, secSesionId) = await PrepararSecretarioGobierno(conexion, ct);
        var politicaId = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL' LIMIT 1;",
            cancellationToken: ct)));

        using var proveedor = CrearProveedor();
        using var scope = proveedor.CreateScope();
        var servicioGobierno = scope.ServiceProvider.GetRequiredService<ServicioRegistrarSesionYResoluciones>();
        var servicioRegulacion = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();

        var actaBytes = """
            %PDF-1.4
            ACTA DE ORGANO DE GOBIERNO PARA PRODUCTO DE AHORRO (D4 -> D12)
            Constatación previa de habilitación estatutaria y regularización de mora (Art. 29).
            Listado nominal firmado de asistentes y delegaciones escritas anexas (Arts. 32 y 39 lit. c).
            """u8.ToArray();
        var inicioBase = new DateTimeOffset(2026, 11, 26, 13, 0, 0, TimeSpan.Zero);

        ResolucionAdoptada resAlta;
        ResolucionAdoptada resSuspension;
        ResolucionAdoptada resRetiro;
        ResolucionAdoptada resControlIncompetente;

        using (SesionActual.Establecer(secUsuarioId, "sec.d4", secSesionId, ["SECRETARIO"]))
        {
            var orgGobierno = await servicioGobierno.RegistrarOrgano(
                new RegistrarOrganoComando(Guid.CreateVersion7(), "GOBIERNO", EsUnipersonal: false, "SOCIOS"), ct);
            Assert.True(orgGobierno.EsExito, orgGobierno.EsFallo ? orgGobierno.Error.Mensaje : string.Empty);

            var orgDirectivo = await servicioGobierno.RegistrarOrgano(
                new RegistrarOrganoComando(Guid.CreateVersion7(), "DIRECTIVO", EsUnipersonal: false, "SOCIOS"), ct);
            Assert.True(orgDirectivo.EsExito, orgDirectivo.EsFallo ? orgDirectivo.Error.Mensaje : string.Empty);

            var orgControl = await servicioGobierno.RegistrarOrgano(
                new RegistrarOrganoComando(Guid.CreateVersion7(), "CONTROL", EsUnipersonal: false, "SOCIOS"), ct);
            Assert.True(orgControl.EsExito, orgControl.EsFallo ? orgControl.Error.Mensaje : string.Empty);

            var sesionGobierno = await servicioGobierno.RegistrarSesion(
                new RegistrarSesionComando(
                    Guid.CreateVersion7(),
                    orgGobierno.Valor.OrganoId,
                    "ORDINARIA",
                    "PRESENCIAL",
                    inicioBase,
                    inicioBase.AddHours(1),
                    SociosHabilitados: 10,
                    Presentes: 6,
                    ConvocatoriaNumero: 2),
                ct);
            Assert.True(sesionGobierno.EsExito, sesionGobierno.EsFallo ? sesionGobierno.Error.Mensaje : string.Empty);
            Assert.True(sesionGobierno.Valor.Quorum);

            var sesionDirectivo = await servicioGobierno.RegistrarSesion(
                new RegistrarSesionComando(
                    Guid.CreateVersion7(),
                    orgDirectivo.Valor.OrganoId,
                    "EXTRAORDINARIA",
                    "PRESENCIAL",
                    inicioBase.AddHours(1),
                    inicioBase.AddHours(2),
                    SociosHabilitados: 10,
                    Presentes: 6,
                    ConvocatoriaNumero: 1),
                ct);
            Assert.True(sesionDirectivo.EsExito, sesionDirectivo.EsFallo ? sesionDirectivo.Error.Mensaje : string.Empty);

            var sesionControl = await servicioGobierno.RegistrarSesion(
                new RegistrarSesionComando(
                    Guid.CreateVersion7(),
                    orgControl.Valor.OrganoId,
                    "ORDINARIA",
                    "PRESENCIAL",
                    inicioBase.AddHours(2),
                    inicioBase.AddHours(3),
                    SociosHabilitados: 3,
                    Presentes: 3,
                    ConvocatoriaNumero: 1),
                ct);
            Assert.True(sesionControl.EsExito, sesionControl.EsFallo ? sesionControl.Error.Mensaje : string.Empty);

            var altaGobierno = await servicioGobierno.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesionGobierno.Valor.SesionId,
                    "RES-D4-D12-ALTA-01",
                    "REGLAMENTO",
                    "Aprueba definición y activación del producto de ahorro programado.",
                    VotosFavor: 5,
                    VotosContra: 1,
                    Abstenciones: 0,
                    VotoSecreto: false,
                    new ActaResolucionEntrada("acta-d4-alta.pdf", "INTERNA", actaBytes, politicaId)),
                ct);
            Assert.True(altaGobierno.EsExito, altaGobierno.EsFallo ? altaGobierno.Error.Mensaje : string.Empty);
            resAlta = altaGobierno.Valor;

            // Suspensión emitida por órgano DIRECTIVO mediante empate dirimido explícitamente por presidencia (Art. 35).
            var suspGobierno = await servicioGobierno.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesionDirectivo.Valor.SesionId,
                    "RES-D4-D12-SUSP-02",
                    "REGLAMENTO",
                    "Dispone suspensión operativa del producto de ahorro programado.",
                    VotosFavor: 3,
                    VotosContra: 3,
                    Abstenciones: 0,
                    VotoSecreto: false,
                    new ActaResolucionEntrada("acta-d4-susp.pdf", "INTERNA", actaBytes, politicaId),
                    VotoDirimentePresidente: true),
                ct);
            Assert.True(suspGobierno.EsExito, suspGobierno.EsFallo ? suspGobierno.Error.Mensaje : string.Empty);
            resSuspension = suspGobierno.Valor;

            var retGobierno = await servicioGobierno.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesionGobierno.Valor.SesionId,
                    "RES-D4-D12-RET-03",
                    "REGLAMENTO",
                    "Dispone el retiro definitivo del producto de ahorro programado.",
                    VotosFavor: 6,
                    VotosContra: 0,
                    Abstenciones: 0,
                    VotoSecreto: false,
                    new ActaResolucionEntrada("acta-d4-ret.pdf", "INTERNA", actaBytes, politicaId)),
                ct);
            Assert.True(retGobierno.EsExito, retGobierno.EsFallo ? retGobierno.Error.Mensaje : string.Empty);
            resRetiro = retGobierno.Valor;

            var ctrlGobierno = await servicioGobierno.AdoptarResolucion(
                new AdoptarResolucionComando(
                    Guid.CreateVersion7(),
                    sesionControl.Valor.SesionId,
                    "RES-D4-CTRL-01",
                    "REGLAMENTO",
                    "Resolución de órgano de control sin competencia tarifaria ni de oferta.",
                    VotosFavor: 3,
                    VotosContra: 0,
                    Abstenciones: 0,
                    VotoSecreto: false,
                    new ActaResolucionEntrada("acta-d4-ctrl.pdf", "INTERNA", actaBytes, politicaId)),
                ct);
            Assert.True(ctrlGobierno.EsExito, ctrlGobierno.EsFallo ? ctrlGobierno.Error.Mensaje : string.Empty);
            resControlIncompetente = ctrlGobierno.Valor;
        }

        using (SesionActual.Establecer(ctxRep.UsuarioId, "rep.legal", ctxRep.SesionId, [ServicioDefinirProductoDeAhorro.RolPermitido]))
        {
            var rechazoOrganoControl = await servicioRegulacion.DefinirProductoAhorro(
                ComandoValido(resControlIncompetente.ResolucionId, activar: true, codigo: "AHO_D4_CTRL"), ct);
            Assert.True(rechazoOrganoControl.EsFallo);
            Assert.Equal("E-GOB-RESOLUCION-COMPETENTE", rechazoOrganoControl.Error.Codigo);

            var alta = await servicioRegulacion.DefinirProductoAhorro(
                ComandoValido(resAlta.ResolucionId, activar: true, codigo: "AHO_D4_E2E"), ct);
            Assert.True(alta.EsExito, alta.EsFallo ? alta.Error.Mensaje : string.Empty);
            Assert.Equal("ACTIVO", alta.Valor.Estado);
            Assert.Equal(resAlta.ResolucionId, alta.Valor.ResolucionId);

            var suspension = await servicioRegulacion.Suspender(
                new SuspenderProductoAhorroComando(Guid.CreateVersion7(), alta.Valor.ProductoId, resSuspension.ResolucionId), ct);
            Assert.True(suspension.EsExito, suspension.EsFallo ? suspension.Error.Mensaje : string.Empty);
            Assert.Equal("SUSPENDIDO", suspension.Valor.Estado);
            Assert.Equal(resSuspension.ResolucionId, suspension.Valor.ResolucionId);

            var retiro = await servicioRegulacion.RetirarProducto(
                new RetirarProductoAhorroComando(Guid.CreateVersion7(), alta.Valor.ProductoId, resRetiro.ResolucionId), ct);
            Assert.True(retiro.EsExito, retiro.EsFallo ? retiro.Error.Mensaje : string.Empty);
            Assert.Equal("RETIRADO", retiro.Valor.Estado);
            Assert.Equal(resRetiro.ResolucionId, retiro.Valor.ResolucionId);
        }

        Assert.Equal(
            resRetiro.ResolucionId.ToString("D"),
            await conexion.ExecuteScalarAsync<string>(
                "SELECT resolucion_id FROM cmp_producto_financiero WHERE codigo = 'AHO_D4_E2E';"));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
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

        // Verifica descubrimiento automático vía RegistroServicios.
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

        var solicitudInvalida = CrearContrato("Regulacion.DefinirProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", "no-es-uuid"))),
            ("resolucion_id", ctx.ResolucionId.ToString("D")),
            ("vigente_desde", "2026-11-26"));
        var invalida = await InvocarGrpcAsync(grpc, metodoDefinir, solicitudInvalida, callCtx);
        Assert.Equal("E-AHO-SOLICITUD", LeerCampo<string>(LeerCampo<IMessage>(invalida, "error"), "codigo"));

        var solicitudValida = CrearContrato("Regulacion.DefinirProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("codigo", "AHO_GRPC"),
            ("nombre", "Ahorro gRPC"),
            ("monto_minimo_apertura_centavos", 1500L),
            ("saldo_minimo_centavos", 500L),
            ("retirable", true),
            ("codigo_modalidad", "AHORRO_VISTA"),
            ("tasa_nominal_anual_millonesimas", 40_000L),
            ("vigente_desde", "2026-11-26"),
            ("resolucion_id", ctx.ResolucionId.ToString("D")),
            ("evaluacion_riesgo", CrearContrato("Regulacion.EvaluacionRiesgoProductoDatos",
                ("riesgos_identificados", "Efectivo sin justificación"),
                ("nivel_riesgo", "BAJO"),
                ("controles", "Declaración origen lícito"),
                ("fecha", "2026-11-26"))),
            ("activar_al_definir", true));

        var respuesta = await InvocarGrpcAsync(grpc, metodoDefinir, solicitudValida, callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(respuesta, "error"));
        var productoDto = LeerCampo<IMessage>(respuesta, "producto");
        var productoIdTexto = LeerCampo<string>(productoDto, "producto_id");
        Assert.Equal("ACTIVO", LeerCampo<string>(productoDto, "estado"));
        Assert.Equal(500L, LeerCampo<long>(LeerCampo<IMessage>(productoDto, "condiciones"), "saldo_minimo_centavos"));

        var resTasaId = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "TASAS",
            numero: "RES-GRPC-TAS-01",
            texto: "Aprueba ajuste de tasa pasiva nominal anual del producto de ahorro gRPC.");
        var resTasa = await InvocarGrpcAsync(grpc, metodoFijarTasa, CrearContrato("Regulacion.FijarTasaAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("tasa_nominal_anual_millonesimas", 45_000L),
            ("vigente_desde", "2026-11-27"),
            ("resolucion_id", resTasaId.ToString("D"))), callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(resTasa, "error"));
        Assert.Equal(45_000L, LeerCampo<long>(LeerCampo<IMessage>(resTasa, "tasa"), "tasa_nominal_anual_millonesimas"));
        Assert.Equal(resTasaId.ToString("D"), LeerCampo<string>(LeerCampo<IMessage>(resTasa, "tasa"), "resolucion_id"));

        var resSuspensionId = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GRPC-SUSP-02",
            texto: "Suspende expresamente la comercialización y operación del producto de ahorro gRPC.");
        var resSuspender = await InvocarGrpcAsync(grpc, metodoSuspender, CrearContrato("Regulacion.SuspenderProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", resSuspensionId.ToString("D"))), callCtx);
        Assert.Equal("SUSPENDIDO", LeerCampo<string>(LeerCampo<IMessage>(resSuspender, "producto"), "estado"));
        Assert.Equal(resSuspensionId.ToString("D"), LeerCampo<string>(LeerCampo<IMessage>(resSuspender, "producto"), "resolucion_id"));

        var resReactivacionId = await SembrarResolucion(
            conexion,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GRPC-REACT-03",
            texto: "Reactiva el producto de ahorro gRPC bajo las condiciones vigentes.");
        var resActivar = await InvocarGrpcAsync(grpc, metodoActivar, CrearContrato("Regulacion.ActivarProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", resReactivacionId.ToString("D"))), callCtx);
        Assert.Equal("ACTIVO", LeerCampo<string>(LeerCampo<IMessage>(resActivar, "producto"), "estado"));
        Assert.Equal(resReactivacionId.ToString("D"), LeerCampo<string>(LeerCampo<IMessage>(resActivar, "producto"), "resolucion_id"));

        var listado = await InvocarGrpcAsync(grpc, metodoConsultar,
            CrearContrato("Regulacion.ConsultarProductosAhorroSolicitud", ("solo_activos", true)), callCtx);
        Assert.Null(LeerCampoOpcional<IMessage>(listado, "error"));
        Assert.Single(LeerCampo<IList>(listado, "productos"));

        var resRetiroId = await SembrarResolucion(
            conexion,
            "GOBIERNO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-GRPC-RET-04",
            texto: "Retira definitivamente el producto de ahorro gRPC de la oferta de la caja.");
        var resRetirar = await InvocarGrpcAsync(grpc, metodoRetirar, CrearContrato("Regulacion.RetirarProductoAhorroSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("producto_id", productoIdTexto),
            ("resolucion_id", resRetiroId.ToString("D")),
            ("vigente_hasta", "")), callCtx);
        Assert.Equal("RETIRADO", LeerCampo<string>(LeerCampo<IMessage>(resRetirar, "producto"), "estado"));
        Assert.Equal(resRetiroId.ToString("D"), LeerCampo<string>(LeerCampo<IMessage>(resRetirar, "producto"), "resolucion_id"));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    internal static IMessage CrearContrato(string nombreRelativo, params (string Campo, object Valor)[] valores)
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

    internal static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    internal static T? LeerCampoOpcional<T>(IMessage mensaje, string campo) where T : class =>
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
        new ModuloGobierno().RegistrarServicios(servicios, configuracion);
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
            CodigoModalidad: "AHORRO_VISTA",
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
        var (usuario, sesion) = await PrepararActorConRolAsync(
            conexion,
            cedula: "1710034065",
            nombreUsuario: "rep.legal",
            nombres: "Representante",
            apellidos: "Legal Prueba",
            nombreRol: ServicioDefinirProductoDeAhorro.RolPermitido,
            permiso: ServicioDefinirProductoDeAhorro.PermisoDefinirProductoDeAhorro,
            ct);
        var resolucion = await SembrarResolucion(conexion, tipoOrgano, quorum, ct);
        return (usuario, sesion, resolucion);
    }

    private Task<(Guid UsuarioId, Guid SesionId)> PrepararSecretarioGobierno(
        SqliteConnection conexion,
        CancellationToken ct) =>
        PrepararActorConRolAsync(
            conexion,
            cedula: "1710034066",
            nombreUsuario: "sec.d4",
            nombres: "Secretario",
            apellidos: "Gobierno Prueba",
            nombreRol: "SECRETARIO",
            permiso: ServicioRegistrarSesionYResoluciones.PermisoRegistrarSesionYResoluciones,
            ct);

    private async Task<(Guid UsuarioId, Guid SesionId)> PrepararActorConRolAsync(
        SqliteConnection conexion,
        string cedula,
        string nombreUsuario,
        string nombres,
        string apellidos,
        string nombreRol,
        string permiso,
        CancellationToken ct)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var rolId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = nombreRol },
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@persona, 'N', 'C', @cedula, @nombres, @apellidos, '1988-05-10',
                'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'DIRECTIVO', 'GESTION', 100000, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuario, @persona, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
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
                cedula,
                nombres,
                apellidos,
                usuario = usuario.ToString("D"),
                nombreUsuario,
                sesion = sesion.ToString("D"),
                rolId,
                permiso,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return (usuario, sesion);
    }

    internal static async Task<Guid> SembrarResolucion(
        SqliteConnection conexion,
        string tipoOrgano,
        int quorum,
        CancellationToken ct,
        string materia = "REGLAMENTO",
        string claseSesion = "ORDINARIA",
        int votosFavor = 8,
        int votosContra = 0,
        int abstenciones = 0,
        int sociosHabilitados = 10,
        int presentes = 8,
        int convocatoriaNumero = 1,
        int esUnipersonal = 0,
        string modalidadAsamblea = "SOCIOS",
        string numero = "RES-D12-01",
        string texto = "Aprueba condiciones y tasa inicial del producto de ahorro a la vista.")
    {
        var organo = Guid.CreateVersion7();
        var reunion = Guid.CreateVersion7();
        var acta = Guid.CreateVersion7();
        var resolucion = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, @tipoOrgano, @esUnipersonal, @modalidadAsamblea);
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@reunion, @organo, @claseSesion, 'PRESENCIAL', '2026-11-26T09:00:00.000Z', @sociosHabilitados, @presentes, @quorum, @convocatoriaNumero);
            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_por, politica_retencion_id)
            VALUES (@acta, 'Acta producto ahorro', 'ACTA', 'INTERNA', @huella, 128, @sistema,
                (SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL'));
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id)
            VALUES (@resolucion, @reunion, @numero, @materia, @texto, @votosFavor, @votosContra, @abstenciones, 0, @acta);
            """,
            new
            {
                organo = organo.ToString("D"),
                tipoOrgano,
                esUnipersonal,
                modalidadAsamblea,
                reunion = reunion.ToString("D"),
                claseSesion,
                sociosHabilitados,
                presentes,
                quorum,
                convocatoriaNumero,
                acta = acta.ToString("D"),
                resolucion = resolucion.ToString("D"),
                numero,
                materia,
                texto,
                votosFavor,
                votosContra,
                abstenciones,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return resolucion;
    }

    private static Task<int> SembrarEvidenciaAdopcionResolucion(
        SqliteConnection conexion,
        Guid resolucionId,
        Guid sesionUsuarioId,
        bool votoDirimentePresidente,
        CancellationToken ct)
    {
        var resolucionTexto = resolucionId.ToString("D");
        var valorBooleano = votoDirimentePresidente ? "true" : "false";
        var resultadoJson = $"{{\"resolucionId\":\"{resolucionTexto}\",\"votoDirimentePresidente\":{valorBooleano}}}";

        return conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_comando_procesado (
                comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, procesado_en
            ) VALUES (
                @comandoId, 'ADOPTAR_RESOLUCION', 'gob_resolucion_organo', @registroId, @resultadoJson, @sesionId, '2026-11-26T09:15:00.000Z'
            );
            """,
            new
            {
                comandoId = Guid.CreateVersion7().ToString("D"),
                registroId = resolucionTexto,
                resultadoJson,
                sesionId = sesionUsuarioId.ToString("D"),
            },
            cancellationToken: ct));
    }

    private static async Task VerificarTrazabilidadDecisionProducto(
        SqliteConnection conexion,
        Guid productoId,
        Guid comandoId,
        string operacionEsperada,
        string estadoAnterior,
        Guid resolucionAnterior,
        string estadoNuevo,
        Guid resolucionNueva,
        DateOnly? vigenteHastaEsperado,
        CancellationToken ct)
    {
        var productoIdTexto = productoId.ToString("D");
        var resolucionAnteriorTexto = resolucionAnterior.ToString("D");
        var resolucionNuevaTexto = resolucionNueva.ToString("D");
        var vigenteHastaTexto = vigenteHastaEsperado?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var filaProducto = await conexion.QuerySingleAsync<(string Estado, string? ResolucionId, string? VigenteHasta)>(
            new CommandDefinition(
                """
                SELECT estado, resolucion_id, vigente_hasta
                FROM cmp_producto_financiero
                WHERE producto_id = @productoId;
                """,
                new { productoId = productoIdTexto },
                cancellationToken: ct));
        Assert.Equal(estadoNuevo, filaProducto.Estado);
        Assert.Equal(resolucionNuevaTexto, filaProducto.ResolucionId);
        Assert.Equal(vigenteHastaTexto, filaProducto.VigenteHasta);

        var filaComando = await conexion.QuerySingleAsync<(string Operacion, string EntidadTabla, string RegistroId, string? EstadoJson, string? ResolucionJson, string? VigenteHastaJson)>(
            new CommandDefinition(
                """
                SELECT operacion,
                       entidad_tabla,
                       registro_id,
                       json_extract(resultado_json, '$.respuesta.estado'),
                       json_extract(resultado_json, '$.respuesta.resolucionId'),
                       json_extract(resultado_json, '$.respuesta.vigenteHasta')
                FROM aud_comando_procesado
                WHERE comando_id = @comandoId;
                """,
                new { comandoId = comandoId.ToString("D") },
                cancellationToken: ct));
        Assert.Equal(operacionEsperada, filaComando.Operacion);
        Assert.Equal("cmp_producto_financiero", filaComando.EntidadTabla);
        Assert.Equal(productoIdTexto, filaComando.RegistroId);
        Assert.Equal(estadoNuevo, filaComando.EstadoJson);
        Assert.Equal(resolucionNuevaTexto, filaComando.ResolucionJson);
        Assert.Equal(vigenteHastaTexto, filaComando.VigenteHastaJson);

        var filaBitacora = await conexion.QuerySingleAsync<(string? EstadoAnt, string? ResolucionAnt, string? EstadoNue, string? ResolucionNue, string? VigenteHastaNue)>(
            new CommandDefinition(
                """
                SELECT json_extract(valor_anterior, '$.estado'),
                       json_extract(valor_anterior, '$.resolucion_id'),
                       json_extract(valor_nuevo, '$.estado'),
                       json_extract(valor_nuevo, '$.resolucion_id'),
                       json_extract(valor_nuevo, '$.vigente_hasta')
                FROM aud_bitacora_auditoria
                WHERE tabla = 'cmp_producto_financiero'
                  AND registro_id = @productoId
                  AND accion = 'UPDATE'
                ORDER BY evento_id DESC
                LIMIT 1;
                """,
                new { productoId = productoIdTexto },
                cancellationToken: ct));
        Assert.Equal(estadoAnterior, filaBitacora.EstadoAnt);
        Assert.Equal(resolucionAnteriorTexto, filaBitacora.ResolucionAnt);
        Assert.Equal(estadoNuevo, filaBitacora.EstadoNue);
        Assert.Equal(resolucionNuevaTexto, filaBitacora.ResolucionNue);
        Assert.Equal(vigenteHastaTexto, filaBitacora.VigenteHastaNue);
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.regulacion.v1.ServicioNormasYParametros/Prueba";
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

#if !SOLO_BACKEND
[Collection(Socios.ColeccionAccesoEscritorioConServidor.Nombre)]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-38")]
public sealed class NormasYParametrosTlsPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-38/CA-1")]
    [Trait("Criterio", "SCRUM-38/CA-8")]
    public async Task ServidorTlsYPinningSpki_DefinirYConsultarAhorroConSesionReal_FuncionaYRechazaSinSesionOPinInvalido()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var ct = TestContext.Current.CancellationToken;
        const string clave = "Clave!Ahorro#2026";
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaBase = CrearBaseCifradaConRepresentante(
            "normas-tls.db",
            claveBase,
            "rep.legal.tls",
            new DerivadorClaves().Derivar(clave),
            "1710034065");

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        Guid resolucionId;
        using (var cn = fabrica.Abrir())
        {
            resolucionId = await ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(cn, "DIRECTIVO", quorum: 1, ct);
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "normas-tls.pfx");
        const string clavePfx = "pfx-normas-tls";
        await File.WriteAllBytesAsync(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx), ct);

        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development",
            "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
            $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ServidorGrpc.ProtegerContraseniaCertificado(clavePfx)}",
            $"--Datos:RutaBase={rutaBase}",
            $"--Datos:ClaveBase={claveBase}",
            "--Datos:Proteccion=Ninguna",
        ]);
        await aplicacion.StartAsync(ct);

        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();

            var contratos = Assembly.Load("SICAFIN.Contratos");
            var tipoCliente = contratos.GetType("SICAFIN.Contratos.Regulacion.ServicioNormasYParametros+ServicioNormasYParametrosClient", throwOnError: true)!;
            var metodoCliente = typeof(CanalServicio).GetMethod(nameof(CanalServicio.Cliente))!.MakeGenericMethod(tipoCliente);

            using var canalPinInvalido = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = new string('0', 64),
            });
            var clientePinInvalido = metodoCliente.Invoke(canalPinInvalido, null)!;
            var metodoConsultarPin = tipoCliente.GetMethod(
                "ConsultarProductosAhorroAsync",
                [contratos.GetType("SICAFIN.Contratos.Regulacion.ConsultarProductosAhorroSolicitud", throwOnError: true)!, typeof(Metadata), typeof(DateTime?), typeof(CancellationToken)])!;
            await Assert.ThrowsAsync<RpcException>(async () =>
            {
                dynamic llamada = metodoConsultarPin.Invoke(
                    clientePinInvalido,
                    [ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Regulacion.ConsultarProductosAhorroSolicitud", ("solo_activos", true)), null, DateTime.UtcNow.AddSeconds(15), ct])!;
                await llamada.ResponseAsync;
            });

            using var canal = new CanalServicio(new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            var cliente = metodoCliente.Invoke(canal, null)!;

            var sinSesionEx = await Assert.ThrowsAsync<RpcException>(async () =>
            {
                dynamic llamada = metodoConsultarPin.Invoke(
                    cliente,
                    [ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Regulacion.ConsultarProductosAhorroSolicitud", ("solo_activos", true)), null, DateTime.UtcNow.AddSeconds(15), ct])!;
                await llamada.ResponseAsync;
            });
            Assert.Equal(StatusCode.Unauthenticated, sinSesionEx.StatusCode);
            Assert.Equal("E-SEG-SESION", sinSesionEx.Trailers.GetValue("codigo-error"));

            var login = new PantallaAdministracionViewModel(canal)
            {
                NombreUsuario = "rep.legal.tls",
                Contrasenia = clave,
            };
            ResultadoInicioSesionCliente? sesionIniciada = null;
            login.SesionIniciada += s => sesionIniciada = s;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesionIniciada);
            canal.EstablecerSesion(sesionIniciada.TokenSesion);

            var reqDefinir = ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                "Regulacion.DefinirProductoAhorroSolicitud",
                ("comando_id", ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("codigo", "AHO_TLS"),
                ("nombre", "Ahorro TLS real"),
                ("monto_minimo_apertura_centavos", 1000L),
                ("saldo_minimo_centavos", 250L),
                ("retirable", true),
                ("codigo_modalidad", "AHORRO_VISTA"),
                ("tasa_nominal_anual_millonesimas", 30_000L),
                ("vigente_desde", "2026-11-26"),
                ("resolucion_id", resolucionId.ToString("D")),
                ("evaluacion_riesgo", ServicioDefinirProductoDeAhorroPruebas.CrearContrato(
                    "Regulacion.EvaluacionRiesgoProductoDatos",
                    ("riesgos_identificados", "Depositos fraccionados"),
                    ("nivel_riesgo", "BAJO"),
                    ("controles", "Monitoreo operativo"),
                    ("fecha", "2026-11-26"))),
                ("activar_al_definir", true));

            var metodoDefinir = tipoCliente.GetMethod(
                "DefinirProductoAhorroAsync",
                [reqDefinir.GetType(), typeof(Metadata), typeof(DateTime?), typeof(CancellationToken)])!;
            dynamic callDefinir = metodoDefinir.Invoke(cliente, [reqDefinir, null, DateTime.UtcNow.AddSeconds(15), ct])!;
            var respDefinir = (IMessage)await callDefinir.ResponseAsync;
            Assert.Null(ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(respDefinir, "error"));
            var producto = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<IMessage>(respDefinir, "producto");
            Assert.Equal("ACTIVO", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(producto, "estado"));

            dynamic callConsultar = metodoConsultarPin.Invoke(
                cliente,
                [ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Regulacion.ConsultarProductosAhorroSolicitud", ("solo_activos", true)), null, DateTime.UtcNow.AddSeconds(15), ct])!;
            var respConsultar = (IMessage)await callConsultar.ResponseAsync;
            Assert.Null(ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(respConsultar, "error"));
            var productosList = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<IList>(respConsultar, "productos");
            var unico = Assert.Single(productosList.Cast<IMessage>());
            Assert.Equal("AHO_TLS", ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(unico, "codigo"));
        }
        finally
        {
            await aplicacion.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA D12 Prueba", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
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

    private string CrearBaseCifradaConRepresentante(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        File.Move(RutaBase, destino);
        using (var copia = new SqliteConnection(FabricaConexiones.CadenaConexion(destino, clave: null, cifrada: false)))
        {
            copia.Open();
            EjecutarSqlDirecto(copia, "PRAGMA journal_mode = DELETE;");
            EjecutarSqlDirecto(copia, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            var claveSql = claveCifrado.Replace("'", "''", StringComparison.Ordinal);
            EjecutarSqlDirecto(copia, $"PRAGMA rekey = '{claveSql}';");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        using var tx = cn.BeginTransaction(deferred: false);
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var rolId = cn.QuerySingle<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = ServicioDefinirProductoDeAhorro.RolPermitido },
            tx);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Representante', 'Tls',
                '1988-05-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'DIRECTIVO', 'GESTION', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES (@rolId, @permiso, 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId,
                permiso = ServicioDefinirProductoDeAhorro.PermisoDefinirProductoDeAhorro,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        tx.Commit();
        return destino;
    }

    private static void EjecutarSqlDirecto(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}

#endif
