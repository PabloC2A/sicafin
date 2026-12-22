using System.Security.Cryptography;
using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Aprobaciones;

[Trait("Historia", "SCRUM-50")]
public sealed class ServicioAprobarOperacionConDobleFirmaPruebas : BaseDePrueba
{
    private readonly Guid _supervisor = Guid.CreateVersion7();
    private readonly Guid _sesionSupervisor = Guid.CreateVersion7();
    private readonly Guid _solicitante = Guid.CreateVersion7();
    private readonly Guid _sesionSolicitante = Guid.CreateVersion7();
    private readonly Guid _solicitud = Guid.CreateVersion7();
    private readonly Guid _intencion = Guid.CreateVersion7();
    private const string RolSupervisor = "6a31bf94-9685-5d93-bf99-96592be6a4ce";

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    [Trait("Criterio", "SCRUM-50/CA-4")]
    [Trait("Criterio", "SCRUM-50/CA-7")]
    public async Task Aprobar_ResuelveSinCrearEfectosFinancierosYLiberaEscritura()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var servicio = CrearServicio();
        var vista = await servicio.ConsultarSolicitud(_solicitud, TestContext.Current.CancellationToken);
        Assert.True(vista.EsExito);
        Assert.Equal(150000, vista.Valor.MontoCentavos);
        var resultado = await servicio.Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Codigo : null);
        Assert.Equal("APROBADA", resultado.Valor.Estado);
        Assert.Equal(_supervisor, resultado.Valor.ResueltaPor);
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        Assert.Equal("APROBADA", cn.ExecuteScalar<string>("SELECT estado FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@id", new { id = _solicitud }, tx));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion", transaction: tx));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable", transaction: tx));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota", transaction: tx));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-2")]
    [Trait("Criterio", "SCRUM-50/CA-6")]
    [Trait("Criterio", "SCRUM-50/CA-7")]
    public async Task Rechazar_ConservaMotivoTrasNuevaInstanciaYReintentoSinDuplicar()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var servicio = CrearServicio();
        var comando = Guid.CreateVersion7();
        var primero = await servicio.Rechazar(comando, _solicitud, "  Documento incompleto.  ", TestContext.Current.CancellationToken);
        Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Codigo : null);
        Assert.Equal("RECHAZADA", primero.Valor.Estado);
        var repetido = await CrearServicio().Rechazar(comando, _solicitud, "Documento incompleto.", TestContext.Current.CancellationToken);
        Assert.True(repetido.EsExito);
        Assert.Equal(primero.Valor, repetido.Valor);
        var vista = await CrearServicio().ConsultarSolicitud(_solicitud, TestContext.Current.CancellationToken);
        Assert.True(vista.EsExito);
        Assert.Equal("Documento incompleto.", vista.Valor.MotivoRechazo);
        Assert.Equal("RECHAZADA", vista.Valor.Estado);
        var conflicto = await servicio.Aprobar(comando, _solicitud, TestContext.Current.CancellationToken);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
        var otraResolucion = await servicio.Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken);
        Assert.Equal("E-AUD-011", otraResolucion.Error.Codigo);
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE registro_id=@id", new { id = _solicitud }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-2")]
    public async Task Rechazar_SinMotivoNoCambiaSolicitudNiConfirmaComando()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var comando = Guid.CreateVersion7();
        var resultado = await CrearServicio().Rechazar(comando, _solicitud, " ", TestContext.Current.CancellationToken);
        Assert.Equal("E-AUD-MOTIVO", resultado.Error.Codigo);
        using var cn = AbrirConexion();
        Assert.Equal("PENDIENTE", cn.ExecuteScalar<string>("SELECT estado FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@id", new { id = _solicitud }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id=@comando", new { comando }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    public async Task PermisoSeRevalidaAntesDeConsultarYReintentar()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var servicio = CrearServicio();
        var comando = Guid.CreateVersion7();
        Assert.True((await servicio.Aprobar(comando, _solicitud, TestContext.Current.CancellationToken)).EsExito);
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute("UPDATE aud_usuario_rol SET hasta='2026-01-02' WHERE usuario_id=@usuario", new { usuario = _supervisor });
        }

        Assert.Equal("E-SEG-PERMISO", (await servicio.Aprobar(comando, _solicitud, TestContext.Current.CancellationToken)).Error.Codigo);
        Assert.Equal("E-SEG-PERMISO", (await servicio.ConsultarSolicitud(_solicitud, TestContext.Current.CancellationToken)).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    public async Task AutoaprobacionConPermiso_SeRechazaSinEfectos()
    {
        Sembrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute("INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@r,'2026-01-01',@a)",
                new { u = _solicitante, r = RolSupervisor, a = SesionActual.UsuarioSistemaId });
        }

        using var sesion = SesionActual.Establecer(_solicitante, "solicitante", _sesionSolicitante, ["SUPERVISOR"]);
        Assert.Equal("E-AUD-AUTOAPROBACION", (await CrearServicio().Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken)).Error.Codigo);
        using var cn2 = AbrirConexion();
        Assert.Equal("PENDIENTE", cn2.ExecuteScalar<string>("SELECT estado FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@id", new { id = _solicitud }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    public void DisparadorReal_SoloPermiteResolverPendienteConActorYFecha()
    {
        Sembrar();
        SesionDePrueba = _sesionSupervisor;
        using var cn = AbrirConexion();
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aud_solicitud_aprobacion SET estado='APROBADA' WHERE solicitud_aprobacion_id=@id", new { id = _solicitud }));
        var error = new TraductorErrores().Traducir(ex);
        Assert.Equal("E-AUD-011", error.Codigo);
        Assert.DoesNotContain("UPDATE", error.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-4")]
    [Trait("Criterio", "SCRUM-50/CA-6")]
    public async Task DecisionesConcurrentes_SoloUnaSeConfirma()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var resultados = await Task.WhenAll(
            Task.Run(() => CrearServicio().Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken), TestContext.Current.CancellationToken),
            Task.Run(() => CrearServicio().Rechazar(Guid.CreateVersion7(), _solicitud, "No se autoriza.", TestContext.Current.CancellationToken), TestContext.Current.CancellationToken));
        Assert.Single(resultados, r => r.EsExito);
        Assert.Equal("E-AUD-011", Assert.Single(resultados, r => r.EsFallo).Error.Codigo);
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE registro_id=@id", new { id = _solicitud }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-5")]
    [Trait("Criterio", "SCRUM-50/CA-7")]
    public async Task Resolucion_SeConsumeUnaSolaVezPorContabilizarSinAlterarse()
    {
        var (original, operacion) = await ConfirmarOrdenAprobada();
        using var sesion = SesionActual.Establecer(_solicitante, "solicitante", _sesionSolicitante, ["CAJERO"]);
        var tipo = Guid.Parse("2ad3fbf2-a982-51b0-8e8a-5756c50519c3");
        var servicio = CrearContabilizar();
        var solicitud = new SolicitudContabilizacion(tipo, Dinero.DeCentavos(150000), "Orden aprobada", SolicitudAprobacionId: _solicitud);
        var repeticion = await servicio.Ejecutar(new ComandoContabilizacion(Guid.CreateVersion7(), "PRUEBA_ORDEN_PAGO", solicitud), TestContext.Current.CancellationToken);
        Assert.Equal("E-TES-013", repeticion.Error.Codigo);
        using var consulta = AbrirConexion();
        Assert.Equal(1, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion WHERE solicitud_aprobacion_id=@id AND aprobado_por=@supervisor", new { id = _solicitud, supervisor = _supervisor }));
        Assert.Equal(1, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable WHERE estado='APROBADO'"));
        Assert.Equal(0, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
        using var supervisor = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var vista = await CrearServicio().ConsultarSolicitud(_solicitud, TestContext.Current.CancellationToken);
        Assert.True(vista.EsExito);
        Assert.Equal(original.Estado, vista.Valor.Estado);
        Assert.Equal(original.FechaResolucionUtc, vista.Valor.FechaResolucion);
        Assert.Equal(original.ResueltaPor, vista.Valor.AprobadorId);
        Assert.Equal(1, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla='aud_solicitud_aprobacion' AND registro_id=@id AND accion='INSERT' AND sesion_usuario_id=@sesion", new { id = _solicitud, sesion = _sesionSolicitante }));
        Assert.Equal(1, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla='aud_solicitud_aprobacion' AND registro_id=@id AND accion='UPDATE' AND sesion_usuario_id=@sesion", new { id = _solicitud, sesion = _sesionSupervisor }));
        Assert.Equal(1, consulta.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla='tes_transaccion' AND registro_id=@id AND accion='INSERT' AND sesion_usuario_id=@sesion", new { id = operacion.TransaccionId, sesion = _sesionSolicitante }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    public async Task Servicio_ConservaRechazoExplicito()
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var respuesta = await CrearServicio().ResolverParaServicio(
            new ResolverSolicitudComando(Guid.CreateVersion7(), _solicitud, false, "Documento incompleto."),
            TestContext.Current.CancellationToken);
        Assert.NotNull(respuesta.Datos);
        Assert.Equal("RECHAZADA", respuesta.Datos.Estado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [Trait("Criterio", "SCRUM-50/CA-6")]
    public async Task Aprobacion_ReintentoConMotivoAusenteEquivalenteRecuperaComprobante(string? motivo)
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var comando = Guid.CreateVersion7();
        var original = await CrearServicio().Aprobar(comando, _solicitud, TestContext.Current.CancellationToken);
        Assert.True(original.EsExito);
        var repetido = await CrearServicio().ResolverParaServicio(
            new ResolverSolicitudComando(comando, _solicitud, true, motivo ?? string.Empty),
            TestContext.Current.CancellationToken);
        Assert.NotNull(repetido.Datos);
        Assert.Equal(original.Valor.Estado, repetido.Datos.Estado);
        Assert.Equal(original.Valor.ResueltaPor, repetido.Datos.ResueltaPor);
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE registro_id=@id", new { id = _solicitud }));
    }

    [Theory]
    [InlineData("2ad3fbf2-a982-51b0-8e8a-5756c50519c3", "E-TES-005")]
    [InlineData("da908d70-8fa5-51f7-9fdf-9f71096a3038", "E-TES-010")]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    public void SegundoCandadoFinanciero_TraduceRechazoSinEscrituras(string tipo, string codigo)
    {
        Sembrar();
        SesionDePrueba = _sesionSolicitante;
        using var cn = AbrirConexion();
        var anterior = CapturarEstado(cn);
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,fecha_contable,fecha_hora_real,
                valor,registrado_por,asiento_id,hash_registro)
            VALUES(@id,'RECHAZO-PRUEBA',@tipo,'2026-11-26','2026-11-26T17:00:00.000Z',150000,@actor,@asiento,@huella);
            """, new { id = Guid.CreateVersion7(), tipo, actor = _solicitante, asiento = Guid.CreateVersion7(), huella = new string('a', 64) }));
        VerificarErrorTraducido(ex, codigo);
        Assert.Equal(anterior, CapturarEstado(cn));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
    }

    [Theory]
    [InlineData("UPDATE tes_transaccion SET comprobante=comprobante WHERE transaccion_id=@id", "E-DAT-002")]
    [InlineData("DELETE FROM tes_transaccion WHERE transaccion_id=@id", "E-DAT-001")]
    [InlineData("UPDATE aud_solicitud_aprobacion SET operacion=operacion WHERE solicitud_aprobacion_id=@solicitud", "E-DAT-002")]
    [InlineData("DELETE FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@solicitud", "E-DAT-001")]
    [InlineData("UPDATE aud_solicitud_aprobacion SET estado='RECHAZADA' WHERE solicitud_aprobacion_id=@solicitud", "E-AUD-011")]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    [Trait("Criterio", "SCRUM-50/CA-7")]
    public async Task RegistrosConfirmados_RechazanMutacionYBorradoSinCambiarEvidencia(string sql, string codigo)
    {
        var (_, operacion) = await ConfirmarOrdenAprobada();
        SesionDePrueba = _sesionSupervisor;
        using var cn = AbrirConexion();
        var anterior = CapturarEstado(cn);
        var ex = Assert.Throws<SqliteException>(() => cn.Execute(sql, new { id = operacion.TransaccionId, solicitud = _solicitud }));
        VerificarErrorTraducido(ex, codigo);
        Assert.Equal(anterior, CapturarEstado(cn));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    public async Task Servicio_SegundaResolucionDevuelveCodigoFuncionalSinTextoSql()
    {
        await ConfirmarOrdenAprobada();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        using var cn = AbrirConexion();
        var anterior = CapturarEstado(cn);
        var respuesta = await CrearServicio().ResolverParaServicio(
            new ResolverSolicitudComando(Guid.CreateVersion7(), _solicitud, false, "Otra decisión."),
            TestContext.Current.CancellationToken);
        Assert.Null(respuesta.Datos);
        Assert.Equal("E-AUD-011", respuesta.CodigoError);
        Assert.False(respuesta.EsErrorTecnico);
        Assert.DoesNotContain("SQL", respuesta.MensajeError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(anterior, CapturarEstado(cn));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    public async Task Contabilizar_TipoNoPermitidoDevuelveRechazoFuncionalSinEscrituras()
    {
        Sembrar("PAGO_NOMINA");
        var tipo = Guid.Parse("da908d70-8fa5-51f7-9fdf-9f71096a3038");
        PrepararContabilidad(tipo);
        using (SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]))
        {
            Assert.True((await CrearServicio().Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken)).EsExito);
        }

        using var sesion = SesionActual.Establecer(_solicitante, "solicitante", _sesionSolicitante, ["CAJERO"]);
        using var cn = AbrirConexion();
        var anterior = CapturarEstado(cn);
        var solicitud = new SolicitudContabilizacion(tipo, Dinero.DeCentavos(150000), "Tipo no permitido", SolicitudAprobacionId: _solicitud);
        var resultado = await CrearContabilizar().Ejecutar(new ComandoContabilizacion(Guid.CreateVersion7(), "PRUEBA_TIPO_PROHIBIDO", solicitud), TestContext.Current.CancellationToken);
        Assert.Equal("E-TES-010", resultado.Error.Codigo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.DoesNotContain("SQL", resultado.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(anterior, CapturarEstado(cn));
    }

    [Theory]
    [InlineData("ASIENTO", "E-TES-005")]
    [InlineData("TIPO", "E-TES-010")]
    [InlineData("MUTAR_TRANSACCION", "E-DAT-002")]
    [InlineData("BORRAR_TRANSACCION", "E-DAT-001")]
    [InlineData("MUTAR_SOLICITUD", "E-DAT-002")]
    [InlineData("BORRAR_SOLICITUD", "E-DAT-001")]
    [InlineData("RESOLVER", "E-AUD-011")]
    [Trait("Criterio", "SCRUM-50/CA-3")]
    public async Task Grpc_RechazoFisicoInyectadoSeTraduceYRevierte(string caso, string codigo)
    {
        var (_, operacion) = await ConfirmarOrdenAprobada();
        var pendiente = Guid.CreateVersion7();
        SesionDePrueba = _sesionSolicitante;
        using var cn = AbrirConexion();
        cn.Execute(
            """
            INSERT INTO aud_intencion_financiera SELECT @intencion,version,tipo_operacion,cuenta_id,version_producto_id,
                monto_centavos,turno_id,fecha_operativa,solicitante_id,payload_canonico_json,huella_intencion,creada_en
                FROM aud_intencion_financiera WHERE intencion_financiera_id=@anterior;
            INSERT INTO aud_solicitud_aprobacion SELECT @pendiente,operacion,tabla,registro_id,solicitante_id,
                NULL,'PENDIENTE',fecha_solicitud,NULL,@intencion FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@solicitud;
            """, new { intencion = Guid.CreateVersion7(), anterior = _intencion, pendiente, solicitud = _solicitud });
        var sql = caso switch
        {
            "MUTAR_TRANSACCION" => "UPDATE tes_transaccion SET comprobante=comprobante WHERE transaccion_id=@id",
            "BORRAR_TRANSACCION" => "DELETE FROM tes_transaccion WHERE transaccion_id=@id",
            "MUTAR_SOLICITUD" => "UPDATE aud_solicitud_aprobacion SET operacion=operacion WHERE solicitud_aprobacion_id=@solicitud",
            "BORRAR_SOLICITUD" => "DELETE FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@solicitud",
            "RESOLVER" => "UPDATE aud_solicitud_aprobacion SET estado='RECHAZADA' WHERE solicitud_aprobacion_id=@solicitud",
            _ => """
                INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,fecha_contable,fecha_hora_real,valor,registrado_por,asiento_id,hash_registro)
                VALUES(@nuevo,'RECHAZO-INYECTADO',@tipo,'2026-11-26','2026-11-26T17:00:00.000Z',150000,@actor,@asiento,@huella)
                """,
        };
        var parametros = new
        {
            id = operacion.TransaccionId,
            solicitud = _solicitud,
            nuevo = Guid.CreateVersion7(),
            actor = _supervisor,
            tipo = caso == "TIPO" ? "da908d70-8fa5-51f7-9fdf-9f71096a3038" : "2ad3fbf2-a982-51b0-8e8a-5756c50519c3",
            asiento = Guid.CreateVersion7(),
            huella = new string('a', 64)
        };
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var anterior = CapturarEstado(cn);
        var servicio = CrearServicio(new RepositorioConRechazoFisico(sql, parametros));
        var respuesta = await servicio.ResolverParaServicio(
            new ResolverSolicitudComando(Guid.CreateVersion7(), pendiente, true, null),
            TestContext.Current.CancellationToken);
        Assert.Null(respuesta.Datos);
        Assert.Equal(codigo, respuesta.CodigoError);
        Assert.False(respuesta.EsErrorTecnico);
        Assert.DoesNotContain("SQL", respuesta.MensajeError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tes_transaccion", respuesta.MensajeError ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("aud_solicitud_aprobacion", respuesta.MensajeError ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(anterior, CapturarEstado(cn));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota"));
    }

    // Inyección de fallo de persistencia: lectura, permisos y reglas reales; la escritura provoca
    // un rechazo del esquema entregado para verificar toda la ruta aplicación → traductor → gRPC.
    private sealed class RepositorioConRechazoFisico(string sql, object parametros) : ISolicitudAprobacionRepositorio
    {
        private readonly SolicitudAprobacionRepositorio _real = new();
        public Task<SolicitudAprobacionDto?> Obtener(ITransaccionUnidadDeTrabajo tx, Guid solicitudId, CancellationToken ct) => _real.Obtener(tx, solicitudId, ct);
        public async Task<bool> Resolver(ITransaccionUnidadDeTrabajo tx, SolicitudAprobacion solicitud, CancellationToken ct)
        {
            await tx.Conexion.ExecuteAsync(new CommandDefinition(sql, parametros, tx.Transaccion, cancellationToken: ct));
            Assert.Fail("El disparador real debe rechazar la escritura inyectada.");
            return false;
        }
    }

    private static void VerificarErrorTraducido(SqliteException ex, string codigo)
    {
        Assert.Contains(codigo, ex.Message, StringComparison.Ordinal);
        var error = new TraductorErrores().Traducir(ex);
        Assert.Equal(codigo, error.Codigo);
        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.DoesNotContain("SQLite", error.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tes_transaccion", error.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain("aud_solicitud_aprobacion", error.Mensaje, StringComparison.Ordinal);
    }

    private static string CapturarEstado(SqliteConnection cn) => JsonSerializer.Serialize(new
    {
        Solicitudes = cn.Query("SELECT * FROM aud_solicitud_aprobacion ORDER BY solicitud_aprobacion_id").Select(f => (IDictionary<string, object>)f).ToArray(),
        Transacciones = cn.Query("SELECT * FROM tes_transaccion ORDER BY transaccion_id").Select(f => (IDictionary<string, object>)f).ToArray(),
        Asientos = cn.Query("SELECT * FROM con_asiento_contable ORDER BY asiento_id").Select(f => (IDictionary<string, object>)f).ToArray(),
        Comandos = cn.Query("SELECT * FROM aud_comando_procesado ORDER BY comando_id").Select(f => (IDictionary<string, object>)f).ToArray(),
        Bitacora = cn.Query("SELECT * FROM aud_bitacora_auditoria ORDER BY evento_id").Select(f => (IDictionary<string, object>)f).ToArray(),
    });

    private async Task<(ResolucionSolicitudDto Resolucion, ResultadoContabilizacion Operacion)> ConfirmarOrdenAprobada()
    {
        Sembrar("ORDEN_PAGO");
        var tipo = Guid.Parse("2ad3fbf2-a982-51b0-8e8a-5756c50519c3");
        PrepararContabilidad(tipo);

        ResolucionSolicitudDto original;
        using (SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]))
        {
            var aprobacion = await CrearServicio().Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken);
            Assert.True(aprobacion.EsExito, aprobacion.EsFallo ? aprobacion.Error.Codigo : null);
            original = aprobacion.Valor;
        }

        using var sesion = SesionActual.Establecer(_solicitante, "solicitante", _sesionSolicitante, ["CAJERO"]);
        var solicitud = new SolicitudContabilizacion(tipo, Dinero.DeCentavos(150000), "Orden aprobada", SolicitudAprobacionId: _solicitud);
        var resultado = await CrearContabilizar().Ejecutar(new ComandoContabilizacion(Guid.CreateVersion7(), "PRUEBA_ORDEN_PAGO", solicitud), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Codigo + ": " + resultado.Error.Mensaje : null);
        return (original, resultado.Valor);
    }

    private void PrepararContabilidad(Guid tipo)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES(@ejercicio,2026,'ABIERTO');
                INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES(@periodo,@ejercicio,11,'ABIERTO');
                INSERT INTO con_matriz_contable(matriz_id,tipo_id,cuenta_debe_id,cuenta_haber_id,vigente_desde)
                VALUES(@matriz,@tipo,'e8cbb0d6-5969-5ede-9fee-e2cac0bee255','27b70578-b359-529a-ba71-b7841e92c041','2026-01-01');
                """, new { ejercicio = Guid.CreateVersion7(), periodo = Guid.CreateVersion7(), matriz = Guid.CreateVersion7(), tipo });
        }

    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-2")]
    public async Task CajeroSolicitante_ConsultaRechazoYMotivoSinPermisoDeResolver_TerceroEsRechazado()
    {
        var ct = TestContext.Current.CancellationToken;
        Sembrar();
        var servicio = CrearServicio();

        using (SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]))
        {
            var rechazo = await servicio.Rechazar(Guid.CreateVersion7(), _solicitud, "Monto excede respaldo físico.", ct);
            Assert.True(rechazo.EsExito);
        }

        // El cajero dueño de la solicitud puede consultar el rechazo y su motivo sin permiso de resolución.
        using (SesionActual.Establecer(_solicitante, "cajero", _sesionSolicitante, ["CAJERO"]))
        {
            var consulta = await servicio.ConsultarSolicitud(_solicitud, ct);
            Assert.True(consulta.EsExito);
            Assert.Equal("RECHAZADA", consulta.Valor.Estado);
            Assert.Equal("Monto excede respaldo físico.", consulta.Valor.MotivoRechazo);

            var intentoAprobar = await servicio.Aprobar(Guid.CreateVersion7(), _solicitud, ct);
            Assert.True(intentoAprobar.EsFallo);
            Assert.Equal("E-SEG-PERMISO", intentoAprobar.Error.Codigo);

            var intentoRechazar = await servicio.Rechazar(Guid.CreateVersion7(), _solicitud, "Intento no autorizado", ct);
            Assert.True(intentoRechazar.EsFallo);
            Assert.Equal("E-SEG-PERMISO", intentoRechazar.Error.Codigo);
        }

        // Un tercero distinto del solicitante y sin permiso de supervisor no puede consultar la solicitud.
        var terceroId = Guid.CreateVersion7();
        var sesionTercero = Guid.CreateVersion7();
        using (SesionActual.Establecer(terceroId, "tercero", sesionTercero, ["CAJERO"]))
        {
            var consultaTercero = await servicio.ConsultarSolicitud(_solicitud, ct);
            Assert.True(consultaTercero.EsFallo);
            Assert.Equal("E-SEG-PERMISO", consultaTercero.Error.Codigo);
        }
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-2")]
    public async Task SupervisorAprovisionadoPorControlAcceso_ConPermisoDobleFirma_ResuelveSinSqlManual()
    {
        var ct = TestContext.Current.CancellationToken;
        Sembrar(insertarPermisoManualSql: false);

        // Aprovisiona el permiso de doble firma vía D13 (CrearRol + AsignarRol), sin INSERT SQL manual en aud_rol_permiso.
        var adminId = Guid.CreateVersion7();
        var sesionAdmin = Guid.CreateVersion7();
        var rolAdmin = Guid.Parse("a07564e0-6d4c-5561-9aa2-8530b9132c29");
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@persona,'N','C','1710000099','Admin','D13','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',120000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@admin,@persona,'admin.d13','$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por)
                VALUES(@admin,@rolAdmin,'2026-01-01',@sistema);
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@sesionAdmin,@admin,'2026-11-26T10:00:00.000Z','127.0.0.1','Admin-1','EXITO',@huella);
                """,
                new
                {
                    persona = Guid.CreateVersion7(),
                    admin = adminId,
                    rolAdmin,
                    sistema = SesionActual.UsuarioSistemaId,
                    sesionAdmin,
                    huella = Convert.ToHexStringLower(SHA256.HashData(sesionAdmin.ToByteArray())),
                });
        }

        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var sesionActual = new SesionActual();
        var consultasSql = new ConsultaSql(fabrica);
        var d13 = new ServicioAdministrarUsuariosYRoles(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new UsuarioRepositorio(consultasSql),
            new RolRepositorio(),
            new SuplenciaRolRepositorio(),
            new SesionUsuarioRepositorio(),
            new ParametrosVigentes(consultasSql),
            new DerivadorClaves(),
            sesionActual,
            reloj,
            traductor);

        using (SesionActual.Establecer(adminId, "admin.d13", sesionAdmin, ["ADMINISTRADOR_SISTEMA"]))
        {
            var rolCreado = await d13.CrearRol(new CrearRolComando(
                Guid.CreateVersion7(),
                "APROBADOR_DOBLE_FIRMA",
                [new PermisoRolSolicitado(ServicioAprobarOperacionConDobleFirma.Permiso, 999_999_999L)],
                []), ct);
            Assert.True(rolCreado.EsExito, rolCreado.EsFallo ? rolCreado.Error.Mensaje : null);

            var asignado = await d13.AsignarRol(new AsignarRolComando(
                Guid.CreateVersion7(),
                _supervisor,
                rolCreado.Valor.RolId,
                new DateOnly(2026, 11, 26),
                null), ct);
            Assert.True(asignado.EsExito, asignado.EsFallo ? asignado.Error.Mensaje : null);
        }

        var servicio = CrearServicio();
        using (SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR", "APROBADOR_DOBLE_FIRMA"]))
        {
            var aprobado = await servicio.Aprobar(Guid.CreateVersion7(), _solicitud, ct);
            Assert.True(aprobado.EsExito, aprobado.EsFallo ? aprobado.Error.Mensaje : null);
            Assert.Equal("APROBADA", aprobado.Valor.Estado);
        }
    }

    private Contabilizar CrearContabilizar()
    {
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 17, 0, 0, TimeSpan.Zero));
        return new Contabilizar(new UnidadDeTrabajo(fabrica, traductor, reloj), new SesionActual(), traductor,
            reloj, new AsientoContableRepositorio(), new TransaccionRepositorio());
    }

    private ServicioAprobarOperacionConDobleFirma CrearServicio(ISolicitudAprobacionRepositorio? solicitudes = null)
    {
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var traductor = new TraductorErrores();
        return new(new UnidadDeTrabajo(fabrica, traductor, reloj), solicitudes ?? new SolicitudAprobacionRepositorio(),
            new SesionUsuarioRepositorio(), new SesionActual(), traductor, reloj);
    }

    private void Sembrar(string tipoOperacion = "CAPITALIZACION", bool insertarPermisoManualSql = true)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        for (var i = 0; i < 2; i++)
        {
            var usuario = i == 0 ? _solicitante : _supervisor;
            var sesion = i == 0 ? _sesionSolicitante : _sesionSupervisor;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@persona,'N','C',@identificacion,'Ana','Prueba','1990-01-01','F','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',90000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@usuario,@persona,@nombre,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@sesion,@usuario,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-1','EXITO',@huella);
                """, new { persona = Guid.CreateVersion7(), usuario, sesion, identificacion = $"171000000{i + 1}", nombre = $"usuario{i}", huella = Convert.ToHexStringLower(SHA256.HashData(sesion.ToByteArray())) });
        }

        cn.Execute(
            "INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@usuario,@rol,'2026-01-01',@actor);",
            new { usuario = _supervisor, rol = RolSupervisor, actor = SesionActual.UsuarioSistemaId });
        if (insertarPermisoManualSql)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite) VALUES(@rol,@permiso,999999999999999);",
                new { rol = RolSupervisor, permiso = ServicioAprobarOperacionConDobleFirma.Permiso });
        }
        SesionDePrueba = _sesionSolicitante;
        cn.Execute(
            """
            INSERT INTO aud_intencion_financiera(intencion_financiera_id,tipo_operacion,monto_centavos,fecha_operativa,
                solicitante_id,payload_canonico_json,huella_intencion,creada_en)
            VALUES(@intencion,@tipoOperacion,150000,'2026-11-26',@solicitante,'{}',@huella,'2026-11-26T10:00:00.000Z');
            INSERT INTO aud_solicitud_aprobacion(solicitud_aprobacion_id,operacion,tabla,registro_id,solicitante_id,fecha_solicitud,intencion_financiera_id)
            VALUES(@solicitud,@tipoOperacion,'aho_cuenta_ahorro',@registro,@solicitante,'2026-11-26T10:00:00.000Z',@intencion);
            """, new { tipoOperacion, intencion = _intencion, solicitante = _solicitante, solicitud = _solicitud, registro = Guid.CreateVersion7().ToString("D"), huella = new string('a', 64) });
    }
}
