using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Infraestructura.Datos.Repositorios.OriginacionDeCredito;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.D5;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D5;

[Trait("Historia", "SCRUM-67")]
public sealed class ServicioRecibirSolicitudDeCreditoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficialCredito = Guid.Parse("9798af13-7c10-5ba2-8dc0-92c718ff0a8b");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdSegmentoConsumo = Guid.Parse("bbfb78f8-c75f-59c3-9964-80402e2768a4");
    private static readonly Guid IdCuentaActivo = Guid.Parse("a5059515-9d9b-5a35-8445-67e76b4581fa");
    private static readonly Guid IdSenalRechazoTopeResu = Guid.Parse("3e6b0757-3cdf-510b-ba37-6aa3b94b1f0a");
    private static readonly Guid IdArticuloPctCredSocio = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-1")]
    [Trait("Criterio", "SCRUM-67/CA-7")]
    public async Task FlujoPrincipal_SocioActivo_CreaSolicitudIngresadaExpedienteIncompletoYListaDocumentos()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 1, socioEsDignatario: true);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var comando = new PresentarSolicitudComando(
            Guid.CreateVersion7(),
            escenario.SocioId,
            escenario.ProductoActivoId,
            300_000L,
            12,
            "Capital de trabajo para comercio local",
            45_000L,
            "Archivador D5.1 - Gaveta B",
            CantidadGarantes: 1);

        var resp = await servicio.PresentarSolicitudParaServicio(comando, ct);
        Assert.True(resp.Exito, resp.Error?.Mensaje);
        var dto = Assert.IsType<SolicitudCreditoRecibidaDto>(resp.Datos);
        Assert.Equal(7, dto.SolicitudId.Version);
        Assert.Equal(7, dto.ExpedienteCreditoId.Version);
        Assert.Equal("INGRESADA", dto.EstadoSolicitud);
        Assert.Equal("INCOMPLETO", dto.EstadoExpediente);
        Assert.Equal("Archivador D5.1 - Gaveta B", dto.UbicacionFisicaExpediente);
        Assert.Equal(escenario.VersionManualId, dto.VersionManualId);
        Assert.Equal(30_000L, dto.PctSobreActivosMillonesimas);
        Assert.True(dto.SocioEsDignatario);
        Assert.False(dto.AlertaConcentracionNoventaPorCiento);
        Assert.Equal(3, dto.DocumentosPorEntregar.Count);
        Assert.Contains(dto.DocumentosPorEntregar, r => r.RequisitoDocumentalId == escenario.ReqGaranteId);

        using var cn = AbrirConexion();
        Assert.Equal("INGRESADA", cn.QuerySingle<string>(
            "SELECT estado FROM cre_solicitud_credito WHERE solicitud_id = @id;",
            new { id = dto.SolicitudId.ToString("D") }));
        Assert.Equal("INCOMPLETO", cn.QuerySingle<string>(
            "SELECT estado FROM cre_expediente_credito WHERE expediente_credito_id = @id;",
            new { id = dto.ExpedienteCreditoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_solicitud_credito' AND registro_id = @id;",
            new { id = dto.SolicitudId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'cre_expediente_credito' AND registro_id = @id;",
            new { id = dto.ExpedienteCreditoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-2")]
    public async Task Flujo2a_ProductoNoAdmiteOSocioInactivo_RechazaConMotivoYSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 1);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Producto no activo
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioId, escenario.ProductoInactivoId, 100_000L, 12, cantidadGarantes: 1),
                ct),
            "E-CRE-PRODUCTO-NO-ACTIVO");

        // Monto fuera de rango (mínimo 50_000, máximo 1_000_000)
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioId, escenario.ProductoActivoId, 10_000L, 12, cantidadGarantes: 1),
                ct),
            "E-CRE-MONTO-FUERA-RANGO");

        // Plazo excedido (máximo 24 meses)
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioId, escenario.ProductoActivoId, 100_000L, 36, cantidadGarantes: 1),
                ct),
            "E-CRE-PLAZO-FUERA-RANGO");

        // Garantes insuficientes (requiere 1)
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioId, escenario.ProductoActivoId, 100_000L, 12, cantidadGarantes: 0),
                ct),
            "E-CRE-GARANTES-INSUFICIENTES");

        // Socio cuyo ingreso no cumple perfil de sujeto (ingreso mínimo 50_000)
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioIngresoBajoId, escenario.ProductoActivoId, 100_000L, 12, cantidadGarantes: 1),
                ct),
            "E-CRE-PERFIL-NO-ADMITIDO");

        // Socio inactivo
        VerificarRechazo(
            await servicio.PresentarSolicitudParaServicio(
                CrearComando(escenario.SocioInactivoId, escenario.ProductoActivoId, 100_000L, 12, cantidadGarantes: 1),
                ct),
            "E-CRE-SOCIO-INACTIVO");

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_solicitud_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_expediente_credito;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-3")]
    public async Task Flujo3a_SaldoVigenteMasMontoSuperaPctCredSocio_NoCreaSolicitud()
    {
        var ct = TestContext.Current.CancellationToken;
        // Activos = USD 100,000 (10_000_000 centavos); PCT_CRED_SOCIO semilla = 5% -> tope USD 5,000 (500_000 centavos)
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);
        SembrarCreditoVigente(escenario, saldoCapitalCentavos: 350_000L, numeroOperacion: "OP-CA3-001");

        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // 350_000 + 200_000 = 550_000 > 500_000 (5 % de 10_000_000)
        var rechazo = await servicio.PresentarSolicitudParaServicio(
            CrearComando(escenario.SocioId, escenario.ProductoActivoId, 200_000L, 12),
            ct);
        VerificarRechazo(rechazo, ValidadorLimites.CodigoErrorLimiteCreditoSocio);

        using var cn = AbrirConexion();
        // Solo existe la solicitud semilla que respalda al crédito vigente previo
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_solicitud_credito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_expediente_credito;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-4")]
    public async Task AntiguedadMinimaYMaximoCreditosSimultaneos_RechazaConMotivo()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // Socio con menos de 3 meses de antigüedad (ingresó 2026-10-15 frente a fecha operativa 2026-11-26)
        var rechazoAntiguedad = await servicio.PresentarSolicitudParaServicio(
            CrearComando(escenario.SocioRecienteId, escenario.ProductoActivoId, 100_000L, 12),
            ct);
        VerificarRechazo(rechazoAntiguedad, "E-CRE-ANTIGUEDAD-INSUFICIENTE");

        // Socio con 2 créditos vigentes ya alcanza el máximo de 2 créditos simultáneos (HU011)
        SembrarCreditoVigente(escenario, saldoCapitalCentavos: 100_000L, numeroOperacion: "OP-CA4-001");
        SembrarCreditoVigente(escenario, saldoCapitalCentavos: 100_000L, numeroOperacion: "OP-CA4-002");

        var rechazoSimultaneos = await servicio.PresentarSolicitudParaServicio(
            CrearComando(escenario.SocioId, escenario.ProductoActivoId, 100_000L, 12),
            ct);
        VerificarRechazo(rechazoSimultaneos, "E-CRE-MAX-CREDITOS-SIMULTANEOS");
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-5")]
    [Trait("Criterio", "SCRUM-67/CA-7")]
    public async Task DisparadoresBase_OficialVigenteInmutableYSinBorrado_SeTraducenSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        var resp = await servicio.PresentarSolicitud(
            CrearComando(escenario.SocioId, escenario.ProductoActivoId, 150_000L, 12),
            ct);
        Assert.True(resp.EsExito, resp.EsFallo ? resp.Error.Mensaje : string.Empty);
        var solicitudId = resp.Valor.SolicitudId;

        var traductor = new TraductorErrores();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        // 1. E-DAT-002: cre_solicitud_credito es inmutable en sus campos principales
        var exUpdate = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "UPDATE cre_solicitud_credito SET monto = 999999 WHERE solicitud_id = @id;",
                new { id = solicitudId.ToString("D") }));
        var errUpdate = traductor.Traducir(exUpdate);
        Assert.Equal("E-DAT-002", errUpdate.Codigo);
        Assert.DoesNotContain("cre_solicitud_credito", errUpdate.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2. E-DAT-001: cre_solicitud_credito no permite DELETE físico
        var exDelete = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                "DELETE FROM cre_solicitud_credito WHERE solicitud_id = @id;",
                new { id = solicitudId.ToString("D") }));
        var errDelete = traductor.Traducir(exDelete);
        Assert.Equal("E-DAT-001", errDelete.Codigo);
        Assert.DoesNotContain("cre_solicitud_credito", errDelete.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 3. E-PLA-001: trg_pla_alerta_lavado__oficial_vigente rechaza oficial separado
        var contraparteId = Guid.CreateVersion7();
        var oficialSeparadoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO pla_contraparte (
                contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                frecuencia_actualizacion_meses, ultima_actualizacion, desde
            ) VALUES (
                @contraparteId, @personaId, 'EMPLEADO', 'BAJO', 12, '2026-01-05', '2026-01-05'
            );
            INSERT INTO pla_oficial_cumplimiento (
                oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                numero_calificacion_seps, fecha_calificacion, codigo_uafe, horas_capacitacion_pla, fecha_separacion
            ) VALUES (
                @oficialId, @contraparteId, 'INTERNO', 'TITULAR', @resolucionId,
                'SEPS-OC-001', '2025-01-10', 'UAFE-001', 40, '2026-06-30'
            );
            """,
            new
            {
                contraparteId = contraparteId.ToString("D"),
                personaId = escenario.PersonaSocioId.ToString("D"),
                oficialId = oficialSeparadoId.ToString("D"),
                resolucionId = escenario.ResolucionId.ToString("D"),
            });

        var exOficial = Assert.Throws<SqliteException>(() =>
            cn.Execute(
                """
                INSERT INTO pla_alerta_lavado (
                    alerta_lavado_id, contraparte_id, senal_id, fecha, monto, motivo, estado, oficial_id
                ) VALUES (
                    @alertaId, @contraparteId, @senalId, '2026-11-26', 150000, 'Prueba oficial separado', 'PENDIENTE', @oficialId
                );
                """,
                new
                {
                    alertaId = Guid.CreateVersion7().ToString("D"),
                    contraparteId = contraparteId.ToString("D"),
                    senalId = IdSenalRechazoTopeResu.ToString("D"),
                    oficialId = oficialSeparadoId.ToString("D"),
                }));
        var errOficial = traductor.Traducir(exOficial);
        Assert.Equal("E-PLA-001", errOficial.Codigo);
        Assert.DoesNotContain("pla_alerta_lavado", errOficial.Mensaje, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-6")]
    [Trait("Criterio", "SCRUM-67/CA-7")]
    public async Task ComandoRepetidoYAutorizacion_IdempotenteSinDuplicarYRechazaSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);
        var servicio = CrearServicio();
        var comando = CrearComando(escenario.SocioId, escenario.ProductoActivoId, 200_000L, 12);

        // Sin sesión, auditor y cajero rechazados antes de persistir
        VerificarRechazo(await servicio.PresentarSolicitudParaServicio(comando, ct), "E-SEG-SESION");

        using (Establecer(escenario.Auditor))
        {
            VerificarRechazo(await servicio.PresentarSolicitudParaServicio(comando, ct), "E-SEG-AUDITOR-SOLO-LECTURA");
        }

        using (Establecer(escenario.Cajero))
        {
            VerificarRechazo(await servicio.PresentarSolicitudParaServicio(comando, ct), "E-SEG-PERMISO-DENEGADO");
        }

        using (Establecer(escenario.OficialCredito))
        {
            var primera = await servicio.PresentarSolicitudParaServicio(comando, ct);
            var repeticion = await servicio.PresentarSolicitudParaServicio(comando, ct);

            Assert.True(primera.Exito, primera.Error?.Mensaje);
            Assert.True(repeticion.Exito, repeticion.Error?.Mensaje);
            Assert.Equal(primera.Datos!.SolicitudId, repeticion.Datos!.SolicitudId);
            Assert.Equal(primera.Datos.ExpedienteCreditoId, repeticion.Datos.ExpedienteCreditoId);

            var conflicto = comando with { MontoCentavos = 250_000L };
            VerificarRechazo(await servicio.PresentarSolicitudParaServicio(conflicto, ct), "E-COM-IDEMPOTENCIA-CONFLICTO");
        }

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_solicitud_credito;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cre_expediente_credito;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-67/CA-8")]
    public async Task CambiarPctCredSocioVigente_ModificaMontoMaximoSinTocarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        // Activos = USD 100,000 (10_000_000 centavos). Con 5% semilla el tope es USD 5,000 (500_000 centavos).
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);
        var servicio = CrearServicio();
        using var sesion = Establecer(escenario.OficialCredito);

        // USD 7,000 (700_000 centavos) se rechaza con el 5% semilla
        var rechazoCon5 = await servicio.PresentarSolicitudParaServicio(
            CrearComando(escenario.SocioId, escenario.ProductoActivoId, 700_000L, 12),
            ct);
        VerificarRechazo(rechazoCon5, ValidadorLimites.CodigoErrorLimiteCreditoSocio);

        // Insertar nueva vigencia de PCT_CRED_SOCIO = 10% (1000 centésimas de porcentaje) desde 2026-11-26
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'PCT_CRED_SOCIO' AND vigente_hasta IS NULL;

                INSERT INTO reg_parametro_normativo (
                    parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en
                ) VALUES (
                    @parametroId, @articuloId, 'PCT_CRED_SOCIO', 1000, 'PORCENTAJE_CENTESIMAS',
                    '2026-11-26', '2026-11-26T00:00:00.000Z'
                );
                """,
                new
                {
                    parametroId = Guid.CreateVersion7().ToString("D"),
                    articuloId = IdArticuloPctCredSocio.ToString("D"),
                });
        }

        // Ahora USD 7,000 (700_000 centavos <= 1_000_000 centavos) es aceptado sin cambiar código
        var aceptadaCon10 = await servicio.PresentarSolicitudParaServicio(
            CrearComando(escenario.SocioId, escenario.ProductoActivoId, 700_000L, 12),
            ct);
        Assert.True(aceptadaCon10.Exito, aceptadaCon10.Error?.Mensaje);
        Assert.Equal("INGRESADA", aceptadaCon10.Datos!.EstadoSolicitud);
        Assert.Equal(70_000L, aceptadaCon10.Datos.PctSobreActivosMillonesimas);
    }

    [Fact]
    [Trait("Categoria", "Servicio")]
    [Trait("Criterio", "SCRUM-67/CA-1")]
    [Trait("Criterio", "SCRUM-67/CA-6")]
    public async Task CreditoGrpc_YModuloCredito_ResuelvenDependenciasYEjecutanPresentarSolicitud()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario(activosCentavos: 10_000_000L, garantesRequeridos: 0);

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        builder.Services.AddSingleton(fabrica);
        Assert.Contains(modulos, m => m is ModuloCredito);

        await using var app = builder.Build();
        RegistroServicios.Mapear(app, modulos);

        var rutas = ((IEndpointRouteBuilder)app).DataSources.SelectMany(f => f.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.d5.v1.ServicioCredito/PresentarSolicitudCredito");

        using var alcance = app.Services.CreateScope();
        var grpc = ActivatorUtilities.CreateInstance<CreditoGrpc>(alcance.ServiceProvider);
        var contexto = new ContextoGrpc(ct);
        using var sesion = Establecer(escenario.OficialCredito);

        var comandoId = Guid.CreateVersion7();
        var solicitud = CrearContrato(
            "D5.PresentarSolicitudCreditoSolicitud",
            ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
            ("socio_id", escenario.SocioId.ToString("D")),
            ("producto_id", escenario.ProductoActivoId.ToString("D")),
            ("monto_centavos", 250_000L),
            ("plazo_meses", 12),
            ("destino", "Compra de mercadería"),
            ("capacidad_pago_centavos", 40_000L),
            ("ubicacion_fisica_expediente", "Archivador gRPC 01"),
            ("cantidad_garantes", 0));

        var resp = await InvocarGrpcAsync(grpc, nameof(CreditoGrpc.PresentarSolicitudCredito), solicitud, contexto);
        Assert.True(LeerCampo<bool>(resp, "exito"));
        var msg = LeerCampo<IMessage>(resp, "solicitud");
        Assert.Equal("EstadoSolicitudCreditoIngresada", LeerCampo<object>(msg, "estado_solicitud").ToString());
        Assert.Equal("EstadoExpedienteCreditoIncompleto", LeerCampo<object>(msg, "estado_expediente").ToString());
        Assert.Equal(2, ((IList)msg.Descriptor.FindFieldByName("documentos_por_entregar").Accessor.GetValue(msg)).Count);

        // Replay idempotente por gRPC
        var respReplay = await InvocarGrpcAsync(grpc, nameof(CreditoGrpc.PresentarSolicitudCredito), solicitud, contexto);
        Assert.True(LeerCampo<bool>(respReplay, "exito"));
        Assert.Equal(
            LeerCampo<string>(msg, "solicitud_id"),
            LeerCampo<string>(LeerCampo<IMessage>(respReplay, "solicitud"), "solicitud_id"));
    }

    private ServicioRecibirSolicitudDeCredito CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var consultas = new ConsultaSql(fabrica);
        var docRepo = new DocumentoCreditoRepositorio();

        return new ServicioRecibirSolicitudDeCredito(
            ejecutor,
            new SolicitudCreditoRepositorio(),
            new ExpedienteCreditoRepositorio(docRepo),
            new ProductoCreditoRepositorio(),
            new ParametrosVigentes(consultas),
            new UsuarioRepositorio(consultas),
            new SesionUsuarioRepositorio(),
            new SesionActual());
    }

    private EscenarioD51 PrepararEscenario(
        long activosCentavos,
        int garantesRequeridos,
        bool socioEsDignatario = false)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var oficial = SembrarUsuario(cn, tx, "oficial.d51", "1741000001", IdRolOficialCredito, "OFICIAL_CREDITO");
        var auditor = SembrarUsuario(cn, tx, "auditor.d51", "1741000002", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, "cajero.d51", "1741000003", IdRolCajero, "CAJERO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new
            {
                rol = IdRolOficialCredito.ToString("D"),
                permiso = ServicioRecibirSolicitudDeCredito.PermisoRecibirSolicitudDeCredito,
            },
            tx);

        var organoId = Guid.CreateVersion7();
        var sesionGobId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var versionManualId = Guid.CreateVersion7();
        var productoActivoId = Guid.CreateVersion7();
        var productoInactivoId = Guid.CreateVersion7();
        var evalRiesgoId = Guid.CreateVersion7();
        var perfilId = Guid.CreateVersion7();
        var reqSolicitudId = Guid.CreateVersion7();
        var reqPagareId = Guid.CreateVersion7();
        var reqGaranteId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var personaRecienteId = Guid.CreateVersion7();
        var socioRecienteId = Guid.CreateVersion7();
        var personaIngresoBajoId = Guid.CreateVersion7();
        var socioIngresoBajoId = Guid.CreateVersion7();
        var personaInactivoId = Guid.CreateVersion7();
        var socioInactivoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organoId, 'DIRECTIVO', 0, 'SOCIOS');

            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@sesionGobId, @organoId, 'ORDINARIA', 'PRESENCIAL', '2026-01-05T10:00:00.000Z', 5, 5, 1, 1);

            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resolucionId, @sesionGobId, 'RES-D51-001', 'CREDITO', 'Aprueba manual y producto de crédito', 5, 0, 0, 0);

            INSERT INTO pla_manual_interno (manual_id, tipo)
            VALUES (@manualId, 'CREDITO');

            INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde)
            VALUES (@versionManualId, @manualId, 1, @resolucionId, '2026-01-05');

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoActivoId, 'CREDITO', 'CRED-D51-ACT', 'Crédito Consumo Activo', 'EN_EVALUACION', 50000, @resolucionId, '2026-01-05');

            INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, resolucion_id, fecha)
            VALUES (@evalRiesgoId, @productoActivoId, 'Riesgo de crédito ordinario', 'BAJO', 'Verificación de capacidad de pago', @resolucionId, '2026-01-05');

            UPDATE cmp_producto_financiero
            SET evaluacion_riesgo_id = @evalRiesgoId,
                estado = 'ACTIVO'
            WHERE producto_id = @productoActivoId;

            INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, resolucion_id, vigente_desde)
            VALUES (@productoInactivoId, 'CREDITO', 'CRED-D51-EVAL', 'Crédito en Evaluación', 'EN_EVALUACION', 50000, @resolucionId, '2026-01-05');

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoActivoId, @segmentoId, 'Crédito Consumo Activo', 'FRANCES', 15000000, 1000000, 24, 0, @garantesRequeridos, @resolucionId);

            INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos, resolucion_id)
            VALUES (@productoInactivoId, @segmentoId, 'Crédito en Evaluación', 'FRANCES', 15000000, 1000000, 24, 0, @garantesRequeridos, @resolucionId);

            INSERT INTO cre_perfil_sujeto_credito (perfil_sujeto_id, producto_id, edad_min, edad_max, actividades, genero, ingreso_minimo)
            VALUES (@perfilId, @productoActivoId, 18, 70, 'COMERCIO,SERVICIOS', 'TODOS', 50000);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqSolicitudId, @productoActivoId, 'Solicitud firmada', 1, 0);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqPagareId, @productoActivoId, 'Pagaré suscrito', 1, 0);

            INSERT INTO cre_requisito_documental (requisito_documental_id, producto_id, documento, obligatorio, aplica_garante)
            VALUES (@reqGaranteId, @productoActivoId, 'Cédula y respaldo de garante', 1, 1);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaSocioId, 'N', 'C', '1751000001', 'Ana', 'Mendoza',
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 120000, 0, '2025-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaSocioId, 'SOC-D51-001', '2025-01-15', 'ACTIVO', 0);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaRecienteId, 'N', 'C', '1751000002', 'Luis', 'Paredes',
                '1992-07-20', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 120000, 0, '2026-10-15T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioRecienteId, @personaRecienteId, 'SOC-D51-002', '2026-10-15', 'ACTIVO', 0);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaIngresoBajoId, 'N', 'C', '1751000003', 'Rosa', 'Tobar',
                '1991-04-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SECUNDARIA',
                'INDEPENDIENTE', 'COMERCIO', 20000, 0, '2025-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioIngresoBajoId, @personaIngresoBajoId, 'SOC-D51-003', '2025-02-01', 'ACTIVO', 0);

            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaInactivoId, 'N', 'C', '1751000004', 'Pedro', 'Lema',
                '1988-08-08', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2024-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, fecha_salida, motivo_salida, estado, es_fundador)
            VALUES (@socioInactivoId, @personaInactivoId, 'SOC-D51-004', '2024-01-10', '2026-05-01', 'VOLUNTARIO', 'RETIRADO', 0);

            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');

            INSERT INTO con_saldo_contable (cuenta_contable_id, periodo_contable_id, saldo_inicial, debitos, creditos, saldo_final)
            VALUES (@cuentaActivoId, @periodoId, @activosCentavos, 0, 0, @activosCentavos);

            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Quito', 'URBANA');
            """,
            new
            {
                organoId = organoId.ToString("D"),
                sesionGobId = sesionGobId.ToString("D"),
                resolucionId = resolucionId.ToString("D"),
                manualId = manualId.ToString("D"),
                versionManualId = versionManualId.ToString("D"),
                productoActivoId = productoActivoId.ToString("D"),
                productoInactivoId = productoInactivoId.ToString("D"),
                evalRiesgoId = evalRiesgoId.ToString("D"),
                perfilId = perfilId.ToString("D"),
                segmentoId = IdSegmentoConsumo.ToString("D"),
                garantesRequeridos,
                reqSolicitudId = reqSolicitudId.ToString("D"),
                reqPagareId = reqPagareId.ToString("D"),
                reqGaranteId = reqGaranteId.ToString("D"),
                personaSocioId = personaSocioId.ToString("D"),
                socioId = socioId.ToString("D"),
                personaRecienteId = personaRecienteId.ToString("D"),
                socioRecienteId = socioRecienteId.ToString("D"),
                personaIngresoBajoId = personaIngresoBajoId.ToString("D"),
                socioIngresoBajoId = socioIngresoBajoId.ToString("D"),
                personaInactivoId = personaInactivoId.ToString("D"),
                socioInactivoId = socioInactivoId.ToString("D"),
                ejercicioId = ejercicioId.ToString("D"),
                periodoId = periodoId.ToString("D"),
                cuentaActivoId = IdCuentaActivo.ToString("D"),
                activosCentavos,
            },
            tx);

        if (socioEsDignatario)
        {
            cn.Execute(
                """
                INSERT INTO gob_dignatario (dignatario_id, organo_id, socio_id, cargo, calidad, posesion)
                VALUES (@dignatarioId, @organoId, @socioId, 'VOCAL', 'PRINCIPAL', '2026-01-10');
                """,
                new
                {
                    dignatarioId = Guid.CreateVersion7().ToString("D"),
                    organoId = organoId.ToString("D"),
                    socioId = socioId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return new EscenarioD51(
            oficial,
            auditor,
            cajero,
            resolucionId,
            versionManualId,
            productoActivoId,
            productoInactivoId,
            reqSolicitudId,
            reqPagareId,
            reqGaranteId,
            personaSocioId,
            socioId,
            socioRecienteId,
            socioIngresoBajoId,
            socioInactivoId);
    }

    private void SembrarCreditoVigente(EscenarioD51 escenario, long saldoCapitalCentavos, string numeroOperacion)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var solicitudPreviaId = Guid.CreateVersion7();
        var creditoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
                destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado
            ) VALUES (
                @solicitudId, @socioId, @productoId, @versionManualId, @monto, 12,
                'Crédito vigente previo', 30000, 10000, 0, 'APROBADA'
            );

            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id,
                monto, numero_cuotas, periodicidad_pago, tipo_origen, origen_operacion,
                tipo_operacion, destino_financiero, actividad_destino, parroquia_destino_id,
                fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual,
                saldo_capital, estado_cartera, estado
            ) VALUES (
                @creditoId, @numeroOperacion, @solicitudId, @socioId, @productoId,
                @monto, 12, 'MENSUAL', 'NUEVA', 'PROPIA',
                'CONSUMO', 'CONSUMO', 'COMERCIO', '170150',
                '2026-05-01', '2027-05-01', 150000, 160755,
                @monto, 'POR_VENCER', 'VIGENTE'
            );
            """,
            new
            {
                solicitudId = solicitudPreviaId.ToString("D"),
                creditoId = creditoId.ToString("D"),
                numeroOperacion,
                socioId = escenario.SocioId.ToString("D"),
                productoId = escenario.ProductoActivoId.ToString("D"),
                versionManualId = escenario.VersionManualId.ToString("D"),
                monto = saldoCapitalCentavos,
            },
            tx);

        tx.Commit();
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Usuario',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D5.1', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static PresentarSolicitudComando CrearComando(
        Guid socioId,
        Guid productoId,
        long montoCentavos,
        int plazoMeses,
        int cantidadGarantes = 0) =>
        new(
            Guid.CreateVersion7(),
            socioId,
            productoId,
            montoCentavos,
            plazoMeses,
            "Capital de trabajo",
            35_000L,
            "Archivador D5.1",
            cantidadGarantes);

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Equal(default, respuesta.Datos);
        Assert.False(respuesta.Error!.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private static IMessage CrearContrato(string nombreRelativo, params (string Campo, object Valor)[] campos)
    {
        var tipo = typeof(CreditoGrpc).Assembly
            .GetReferencedAssemblies()
            .Select(System.Reflection.Assembly.Load)
            .Select(a => a.GetType($"SICAFIN.Contratos.{nombreRelativo}"))
            .First(t => t is not null)!;

        var instancia = (IMessage)Activator.CreateInstance(tipo)!;
        foreach (var (campo, valor) in campos)
        {
            instancia.Descriptor.FindFieldByName(campo).Accessor.SetValue(instancia, valor);
        }

        return instancia;
    }

    private static T LeerCampo<T>(IMessage mensaje, string campo) =>
        (T)mensaje.Descriptor.FindFieldByName(campo).Accessor.GetValue(mensaje);

    private static async Task<IMessage> InvocarGrpcAsync(
        object grpc,
        string nombreMetodo,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = grpc.GetType().GetMethod(nombreMetodo, [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.d5.v1.ServicioCredito/PresentarSolicitudCredito";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => token;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new(string.Empty, []);
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD51(
        UsuarioPrueba OficialCredito,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid ResolucionId,
        Guid VersionManualId,
        Guid ProductoActivoId,
        Guid ProductoInactivoId,
        Guid ReqSolicitudId,
        Guid ReqPagareId,
        Guid ReqGaranteId,
        Guid PersonaSocioId,
        Guid SocioId,
        Guid SocioRecienteId,
        Guid SocioIngresoBajoId,
        Guid SocioInactivoId);
}
