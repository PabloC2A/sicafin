using System.Collections;
using System.Reflection;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-65")]
public sealed class ServicioConfigurarCanalesDePagoPruebas : BaseDePrueba
{
    private const string RolRepresentanteId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string SegmentoConsumoId = "bbfb78f8-c75f-59c3-9964-80402e2768a4";
    private const string PoliticaContableDigitalId = "fb769658-1589-5c5f-bd83-02cc332c02f8";
    private const string FechaNegocio = "2026-11-26";
    private const string Instante = "2026-11-26T10:00:00.000Z";

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    [Trait("Criterio", "SCRUM-65/CA-4")]
    public async Task ConfigurarCanal_CanalNuevoYSembradoConResolucionDirectivo_PersisteYPublicaParaSocios()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();

        using (Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido))
        {
            var altaNuevo = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
                Guid.CreateVersion7(),
                "rol_pagos",
                escenario.ProductoCreditoId,
                [
                    new PosicionImputacionEntrada("MORA", 0),
                    new PosicionImputacionEntrada("INTERES", 1),
                    new PosicionImputacionEntrada("CAPITAL", 2),
                ],
                escenario.ResolucionDirectivoId), ct);

            Assert.True(altaNuevo.Exito, altaNuevo.Error?.Mensaje);
            var dtoNuevo = Assert.IsType<CanalPagoDto>(altaNuevo.Datos);
            Assert.Equal("ROL_PAGOS", dtoNuevo.Codigo);
            Assert.Equal(7, dtoNuevo.CanalId.Version);
            Assert.Equal(["MORA", "INTERES", "CAPITAL"], dtoNuevo.OrdenImputacion.Select(static p => p.Componente));

            var actualizacionSembrado = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
                Guid.CreateVersion7(),
                "VENTANILLA",
                escenario.ProductoCreditoId,
                [
                    new PosicionImputacionEntrada("INTERES", 0),
                    new PosicionImputacionEntrada("MORA", 1),
                    new PosicionImputacionEntrada("CAPITAL", 2),
                ],
                escenario.ResolucionDirectivoId), ct);

            Assert.True(actualizacionSembrado.Exito, actualizacionSembrado.Error?.Mensaje);
            Assert.Equal(
                Guid.Parse("ba6ae6d7-a69c-5b18-931e-e5b99bc1f2e3"),
                actualizacionSembrado.Datos!.CanalId);

            var reordenSembrado = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
                Guid.CreateVersion7(),
                "VENTANILLA",
                escenario.ProductoCreditoId,
                [
                    new PosicionImputacionEntrada("MORA", 0),
                    new PosicionImputacionEntrada("INTERES", 1),
                    new PosicionImputacionEntrada("CAPITAL", 2),
                ],
                escenario.ResolucionDirectivoId), ct);

            Assert.True(reordenSembrado.Exito, reordenSembrado.Error?.Mensaje);
        }

        // Paso 3 del flujo: cualquier usuario autenticado (p. ej. socio/cajero sin permiso D12) ve el orden vigente.
        using (Establecer(escenario.SocioUsuario, "CAJERO"))
        {
            var consulta = await servicio.ConsultarCanalesPago(escenario.ProductoCreditoId, ct);
            Assert.True(consulta.Exito, consulta.Error?.Mensaje);
            Assert.Equal(2, consulta.Datos!.Count);

            var ventanilla = Assert.Single(consulta.Datos, static c => c.Codigo == "VENTANILLA");
            Assert.Equal(["MORA", "INTERES", "CAPITAL"], ventanilla.OrdenImputacion.Select(static p => p.Componente));

            var rolPagos = Assert.Single(consulta.Datos, static c => c.Codigo == "ROL_PAGOS");
            Assert.Equal(["MORA", "INTERES", "CAPITAL"], rolPagos.OrdenImputacion.Select(static p => p.Componente));
        }

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
        Assert.True(cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_orden_imputacion' AND accion = 'INSERT';") >= 6);
        Assert.Equal(2L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_orden_imputacion' AND accion = 'UPDATE';"));
    }

    [Theory]
    [InlineData("CONTROL", 1, "REGLAMENTO")]
    [InlineData("DIRECTIVO", 0, "REGLAMENTO")]
    [InlineData("DIRECTIVO", 1, "EXCEDENTES")]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public async Task ConfigurarCanal_ResolucionInvalidaOIncompetente_RechazaYNoPersiste(
        string tipoOrgano,
        int quorum,
        string materia)
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        Guid resolucionInvalida;
        using (var cn = AbrirConexion())
        {
            resolucionInvalida = await ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
                cn,
                tipoOrgano,
                quorum,
                ct,
                materia: materia,
                numero: "RES-DIR-INV",
                texto: "Resolución fuera de competencia o sin cuórum.");
        }

        var comando = new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "TRANSFERENCIA_INTERBANCARIA",
            escenario.ProductoCreditoId,
            OrdenPorDefecto(),
            resolucionInvalida);

        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);
        var respuesta = await CrearServicio().ConfigurarCanal(comando, ct);

        VerificarRechazo(respuesta, "E-GOB-RESOLUCION-COMPETENTE");
        using var verificacion = AbrirConexion();
        Assert.Equal(3L, verificacion.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_canal_pago;"));
        Assert.Equal(0L, verificacion.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public async Task ConfigurarCanal_OrdenInvalidoOProductoInexistente_Rechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);

        var capitalPrimero = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "VENTANILLA",
            escenario.ProductoCreditoId,
            [
                new PosicionImputacionEntrada("CAPITAL", 0),
                new PosicionImputacionEntrada("MORA", 1),
                new PosicionImputacionEntrada("INTERES", 2),
            ],
            escenario.ResolucionDirectivoId), ct);
        VerificarRechazo(capitalPrimero, "E-CRE-IMPUTACION-PRELACION");

        var incompleto = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "VENTANILLA",
            escenario.ProductoCreditoId,
            [
                new PosicionImputacionEntrada("MORA", 0),
                new PosicionImputacionEntrada("CAPITAL", 1),
            ],
            escenario.ResolucionDirectivoId), ct);
        VerificarRechazo(incompleto, "E-CRE-IMPUTACION-INVALIDA");

        var productoInexistente = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "VENTANILLA",
            Guid.CreateVersion7(),
            OrdenPorDefecto(),
            escenario.ResolucionDirectivoId), ct);
        VerificarRechazo(productoInexistente, "E-CRE-PRODUCTO-NO-ENCONTRADO");
    }

    [Theory]
    [InlineData(false, true, "E-SEG-SESION")]
    [InlineData(true, false, "E-SEG-PERMISO-DENEGADO")]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public async Task ConfigurarCanal_SinSesionOPermiso_RechazaYNoPersiste(
        bool autenticada,
        bool conPermiso,
        string codigoEsperado)
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar(conPermiso);
        var comando = new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "CORRESPONSAL",
            escenario.ProductoCreditoId,
            OrdenPorDefecto(),
            escenario.ResolucionDirectivoId);

        using var sesion = autenticada
            ? Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido)
            : null;
        var respuesta = await CrearServicio().ConfigurarCanal(comando, ct);

        VerificarRechazo(respuesta, codigoEsperado);
        using var cn = AbrirConexion();
        Assert.Equal(3L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_canal_pago;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-2")]
    [Trait("Criterio", "SCRUM-65/CA-4")]
    public async Task ValidarDescuentoRolPagos_ConAutorizacionEscritaYDentroDelTopeVigente_AceptaYEncadena()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);

        await ConfigurarRolPagosAsync(servicio, escenario, ct);

        // Remuneración USD 1,000.00 -> 25 % = USD 250.00 (25,000 centavos).
        var dentroTope = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.AutorizacionArchivoId,
            RemuneracionInformadaCentavos: 100_000,
            DescuentoSolicitadoCentavos: 25_000), ct);

        Assert.True(dentroTope.Exito, dentroTope.Error?.Mensaje);
        var datos = Assert.IsType<ValidacionDescuentoRolPagosDto>(dentroTope.Datos);
        Assert.Equal(25_000L, datos.DescuentoMaximoPermitidoCentavos);
        Assert.Equal(250_000L, datos.PorcentajeMaximoMillonesimas);
        Assert.Equal(escenario.AutorizacionArchivoId, datos.AutorizacionEscritaArchivoId);

        // Redondeo AwayFromZero: remuneración 1002 centavos * 25% = 250.5 -> 251 centavos permitidos.
        var redondeo = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.AutorizacionArchivoId,
            RemuneracionInformadaCentavos: 1_002,
            DescuentoSolicitadoCentavos: 251), ct);
        Assert.True(redondeo.Exito, redondeo.Error?.Mensaje);
        Assert.Equal(251L, redondeo.Datos!.DescuentoMaximoPermitidoCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-2")]
    public async Task ValidarDescuentoRolPagos_SinAutorizacionOExcediendoParametroVigente_Rechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);

        await ConfigurarRolPagosAsync(servicio, escenario, ct);

        var sinAutorizacion = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            AutorizacionEscritaArchivoId: null,
            RemuneracionInformadaCentavos: 100_000,
            DescuentoSolicitadoCentavos: 10_000), ct);
        VerificarRechazo(sinAutorizacion, "E-CRE-ROL-AUTORIZACION-REQUERIDA");

        var archivoInexistente = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            AutorizacionEscritaArchivoId: Guid.CreateVersion7(),
            RemuneracionInformadaCentavos: 100_000,
            DescuentoSolicitadoCentavos: 10_000), ct);
        VerificarRechazo(archivoInexistente, "E-CRE-ROL-AUTORIZACION-REQUERIDA");

        var excede25 = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.AutorizacionArchivoId,
            RemuneracionInformadaCentavos: 100_000,
            DescuentoSolicitadoCentavos: 25_001), ct);
        VerificarRechazo(excede25, "E-CRE-ROL-TOPE-DESCUENTO");

        // Cierra la versión anterior del parámetro vigente y crea una nueva versión con tope 20 % (2000 centésimas).
        using (var cn = AbrirConexion())
        {
            var articuloId = cn.QuerySingle<string>(
                "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'PCT_MAX_DESCUENTO_ROL' LIMIT 1;");
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'PCT_MAX_DESCUENTO_ROL' AND vigente_hasta IS NULL;
                INSERT INTO reg_parametro_normativo (
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en
                ) VALUES (
                    @parametroId, @articuloId, 'PCT_MAX_DESCUENTO_ROL', 2000, 'PORCENTAJE_CENTESIMAS',
                    '2026-11-26', '2026-11-26T00:00:00.000Z'
                );
                """,
                new { parametroId = Guid.CreateVersion7().ToString("D"), articuloId });
        }

        var excedeNuevoTope = await servicio.ValidarDescuentoRolPagos(new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.AutorizacionArchivoId,
            RemuneracionInformadaCentavos: 100_000,
            DescuentoSolicitadoCentavos: 25_000), ct);
        VerificarRechazo(excedeNuevoTope, "E-CRE-ROL-TOPE-DESCUENTO");
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-3")]
    public async Task ConfigurarYValidarRol_MismoComando_EsIdempotenteYDetectaConflictosORevocacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);

        var comando = new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            "ROL_PAGOS",
            escenario.ProductoCreditoId,
            OrdenPorDefecto(),
            escenario.ResolucionDirectivoId);

        var primera = await servicio.ConfigurarCanal(comando, ct);
        var repetida = await servicio.ConfigurarCanal(comando, ct);
        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(repetida.Exito, repetida.Error?.Mensaje);
        Assert.Equal(primera.Datos!.CanalId, repetida.Datos!.CanalId);
        Assert.Equal(primera.Datos.Codigo, repetida.Datos.Codigo);

        var conflicto = await servicio.ConfigurarCanal(
            comando with { CodigoCanal = "VENTANILLA" },
            ct);
        VerificarRechazo(conflicto, "E-COM-IDEMPOTENCIA-CONFLICTO");

        var cmdValidacion = new ValidarDescuentoRolPagosComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.AutorizacionArchivoId,
            100_000,
            20_000);
        var valPrimera = await servicio.ValidarDescuentoRolPagos(cmdValidacion, ct);
        var valRepetida = await servicio.ValidarDescuentoRolPagos(cmdValidacion, ct);
        Assert.True(valPrimera.Exito, valPrimera.Error?.Mensaje);
        Assert.True(valRepetida.Exito, valRepetida.Error?.Mensaje);
        Assert.Equal(valPrimera.Datos, valRepetida.Datos);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(4L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_canal_pago;"));
            Assert.Equal(1L, cn.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
                new { id = comando.ComandoId.ToString("D") }));

            // Revoca el permiso y comprueba que el replay ya no devuelve el resultado original.
            cn.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'd12.consultar_fixture' WHERE rol_id = @rol AND permiso = @permiso;",
                new
                {
                    rol = RolRepresentanteId,
                    permiso = ServicioConfigurarCanalesDePago.PermisoConfigurarCanales,
                });
        }

        var trasRevocacion = await servicio.ConfigurarCanal(comando, ct);
        VerificarRechazo(trasRevocacion, "E-SEG-PERMISO-DENEGADO");
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    [Trait("Criterio", "SCRUM-65/CA-2")]
    public async Task AdaptadorGrpcYRegistroHost_ConfiguraValidaYConsultaSinUsarContratosDirectamente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration.Sources.Clear();
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabricaOperativaConSesionActual());
        await using var aplicacion = builder.Build();
        RegistroServicios.Mapear(aplicacion, modulos);

        Assert.Contains(modulos, static modulo => modulo is ModuloNormasYParametros);
        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(static fuente => fuente.Endpoints);
        Assert.Single(rutas.OfType<RouteEndpoint>(), static r => r.RoutePattern.RawText == "/sicafin.regulacion.v1.ServicioNormasYParametros/ConfigurarCanalPago");
        Assert.Single(rutas.OfType<RouteEndpoint>(), static r => r.RoutePattern.RawText == "/sicafin.regulacion.v1.ServicioNormasYParametros/ValidarDescuentoRolPagos");
        Assert.Single(rutas.OfType<RouteEndpoint>(), static r => r.RoutePattern.RawText == "/sicafin.regulacion.v1.ServicioNormasYParametros/ConsultarCanalesPago");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        var grpc = ActivatorUtilities.CreateInstance<NormasYParametrosGrpc>(ambito.ServiceProvider);
        var contexto = new ContextoGrpc(ct);

        using (Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido))
        {
            var reqConfigurar = CrearContrato(
                "Regulacion.ConfigurarCanalPagoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("codigo_canal", "ROL_PAGOS"),
                ("producto_id", escenario.ProductoCreditoId.ToString("D")),
                ("resolucion_id", escenario.ResolucionDirectivoId.ToString("D")));
            var listaOrden = LeerCampo<IList>(reqConfigurar, "orden_imputacion");
            listaOrden.Add(CrearContrato("Regulacion.PosicionImputacionDatos", ("componente", "MORA"), ("orden", 0)));
            listaOrden.Add(CrearContrato("Regulacion.PosicionImputacionDatos", ("componente", "INTERES"), ("orden", 1)));
            listaOrden.Add(CrearContrato("Regulacion.PosicionImputacionDatos", ("componente", "CAPITAL"), ("orden", 2)));

            var metodoConfigurar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.ConfigurarCanalPago))!;
            dynamic tareaConfigurar = metodoConfigurar.Invoke(grpc, [reqConfigurar, contexto])!;
            var respConfigurar = (IMessage)await tareaConfigurar;
            Assert.True(LeerCampo<bool>(respConfigurar, "exito"));
            var canalProto = LeerCampo<IMessage>(respConfigurar, "canal");
            Assert.Equal("ROL_PAGOS", LeerCampo<string>(canalProto, "codigo"));

            var reqValidar = CrearContrato(
                "Regulacion.ValidarDescuentoRolPagosSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
                ("socio_id", escenario.SocioId.ToString("D")),
                ("autorizacion_escrita_archivo_id", escenario.AutorizacionArchivoId.ToString("D")),
                ("remuneracion_informada_centavos", 120_000L),
                ("descuento_solicitado_centavos", 30_000L));
            var metodoValidar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.ValidarDescuentoRolPagos))!;
            dynamic tareaValidar = metodoValidar.Invoke(grpc, [reqValidar, contexto])!;
            var respValidar = (IMessage)await tareaValidar;
            Assert.True(LeerCampo<bool>(respValidar, "exito"));
            var validacionProto = LeerCampo<IMessage>(respValidar, "validacion");
            Assert.Equal(30_000L, LeerCampo<long>(validacionProto, "descuento_maximo_permitido_centavos"));
        }

        using (Establecer(escenario.SocioUsuario, "CAJERO"))
        {
            var reqConsultar = CrearContrato(
                "Regulacion.ConsultarCanalesPagoSolicitud",
                ("producto_id", escenario.ProductoCreditoId.ToString("D")));
            var metodoConsultar = typeof(NormasYParametrosGrpc).GetMethod(nameof(NormasYParametrosGrpc.ConsultarCanalesPago))!;
            dynamic tareaConsultar = metodoConsultar.Invoke(grpc, [reqConsultar, contexto])!;
            var respConsultar = (IMessage)await tareaConsultar;
            Assert.True(LeerCampo<bool>(respConsultar, "exito"));
            var canalesProto = LeerCampo<IList>(respConsultar, "canales");
            var unico = Assert.Single(canalesProto.Cast<IMessage>());
            Assert.Equal("ROL_PAGOS", LeerCampo<string>(unico, "codigo"));
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    [Trait("Criterio", "SCRUM-65/CA-4")]
    public async Task DisparadoresNoDelete_RechazanEliminacionDeCanalYOrdenConCodigoEDat001()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = Preparar();
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.Representante, ServicioConfigurarCanalesDePago.RolPermitido);

        var configurado = await ConfigurarRolPagosAsync(servicio, escenario, ct);

        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);

        var rechazoOrden = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Regulacion.PruebaCandadoOrden",
            "cre_orden_imputacion",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "DELETE FROM cre_orden_imputacion WHERE producto_id = @prod AND canal_id = @canal;",
                    new { prod = escenario.ProductoCreditoId, canal = configurado.CanalId },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<Guid>(configurado.CanalId.ToString("D"), configurado.CanalId);
            },
            ct: ct);

        Assert.True(rechazoOrden.EsFallo);
        Assert.False(rechazoOrden.Error.EsTecnico);
        Assert.Equal(CodigosError.Dat001, rechazoOrden.Error.Codigo);
        Assert.DoesNotContain("cre_orden_imputacion", rechazoOrden.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        var rechazoCanal = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Regulacion.PruebaCandadoCanal",
            "cre_canal_pago",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "DELETE FROM cre_canal_pago WHERE canal_id = @canal;",
                    new { canal = configurado.CanalId },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<Guid>(configurado.CanalId.ToString("D"), configurado.CanalId);
            },
            ct: ct);

        Assert.True(rechazoCanal.EsFallo);
        Assert.False(rechazoCanal.Error.EsTecnico);
        Assert.Equal(CodigosError.Dat001, rechazoCanal.Error.Codigo);
        Assert.DoesNotContain("cre_canal_pago", rechazoCanal.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static async Task<CanalPagoDto> ConfigurarRolPagosAsync(
        ServicioConfigurarCanalesDePago servicio,
        Escenario escenario,
        CancellationToken ct)
    {
        var respuesta = await servicio.ConfigurarCanal(new ConfigurarCanalPagoComando(
            Guid.CreateVersion7(),
            ServicioConfigurarCanalesDePago.CodigoCanalRolPagos,
            escenario.ProductoCreditoId,
            OrdenPorDefecto(),
            escenario.ResolucionDirectivoId), ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        return respuesta.Datos!;
    }

    private static IReadOnlyList<PosicionImputacionEntrada> OrdenPorDefecto() =>
    [
        new PosicionImputacionEntrada("MORA", 0),
        new PosicionImputacionEntrada("INTERES", 1),
        new PosicionImputacionEntrada("CAPITAL", 2),
    ];

    private ServicioConfigurarCanalesDePago CrearServicio()
    {
        var fabrica = CrearFabricaOperativaConSesionActual();
        var consultas = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System), traductor);

        return new ServicioConfigurarCanalesDePago(
            ejecutor,
            new CanalPagoRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultas),
            traductor,
            new SesionActual());
    }

    private Escenario Preparar(bool conPermiso = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var resolucionId = ServicioDefinirProductoDeAhorroPruebas.SembrarResolucion(
            cn,
            "DIRECTIVO",
            quorum: 1,
            ct,
            materia: "REGLAMENTO",
            numero: "RES-DIR-CANALES-01",
            texto: "Aprueba canales de pago y orden de imputación de créditos.").GetAwaiter().GetResult();

        using var tx = cn.BeginTransaction(deferred: false);

        var rep = SembrarUsuario(cn, tx, "rep.canales", "1710000101", RolRepresentanteId);
        var socioUsuario = SembrarUsuario(cn, tx, "socio.consulta", "1710000102", RolCajeroId);

        if (conPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
                new { rol = RolRepresentanteId, permiso = ServicioConfigurarCanalesDePago.PermisoConfigurarCanales },
                tx);
        }
        else
        {
            cn.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'd12.configurar_canales.revocado_prueba' WHERE rol_id = @rol AND permiso = @permiso;",
                new { rol = RolRepresentanteId, permiso = ServicioConfigurarCanalesDePago.PermisoConfigurarCanales },
                tx);
        }

        var productoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde
            ) VALUES (
                @productoId, 'CREDITO', 'CRE_CONSUMO', 'Crédito consumo ordinario', 'EN_EVALUACION', 0, @resolucionId, @fecha
            );
            INSERT INTO cre_producto_credito (
                producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses,
                pct_encaje, garantes_requeridos, resolucion_id
            ) VALUES (
                @productoId, @segmentoId, 'Crédito consumo ordinario', 'FRANCES', 150000, 1000000, 24, 0, 1, @resolucionId
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                segmentoId = SegmentoConsumoId,
                resolucionId = resolucionId.ToString("D"),
                fecha = FechaNegocio,
            },
            tx);

        var socioId = Guid.CreateVersion7();
        var archivoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, 'SOC-001', '2026-01-15', 'ACTIVO', 0);
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_por, politica_retencion_id
            ) VALUES (
                @archivoId, 'Autorizacion_descuento_rol.pdf', 'FORMULARIO', 'CONFIDENCIAL', @huella, 2048, @sistema, @politica
            );
            """,
            new
            {
                socioId = socioId.ToString("D"),
                personaId = socioUsuario.PersonaId.ToString("D"),
                archivoId = archivoId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken("autorizacion-rol-pdf"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                politica = PoliticaContableDigitalId,
            },
            tx);

        tx.Commit();
        return new Escenario(rep, socioUsuario, productoId, resolucionId, socioId, archivoId);
    }

    private static ActorPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombreUsuario,
        string cedula,
        string rolId)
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
                @personaId, 'N', 'C', @cedula, 'Persona', 'Canal',
                '1990-02-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA Canales', 'EXITO', @huella);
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

        return new ActorPrueba(usuarioId, sesionId, personaId, nombreUsuario);
    }

    private static IDisposable Establecer(ActorPrueba actor, string rol) =>
        SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, [rol]);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Null(respuesta.Datos);
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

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

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId, Guid PersonaId, string NombreUsuario);

    private sealed record Escenario(
        ActorPrueba Representante,
        ActorPrueba SocioUsuario,
        Guid ProductoCreditoId,
        Guid ResolucionDirectivoId,
        Guid SocioId,
        Guid AutorizacionArchivoId);
}
