using System.Security.Cryptography;
using Grpc.Core;
using Google.Protobuf;
using SICAFIN.Contratos.D2;
using SICAFIN.Servicio.Modulos.D2;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.D2;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D2;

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
        Sembrar("ORDEN_PAGO");
        var tipo = Guid.Parse("2ad3fbf2-a982-51b0-8e8a-5756c50519c3");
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

        ResolucionSolicitudDto original;
        using (SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]))
        {
            var aprobacion = await CrearServicio().Aprobar(Guid.CreateVersion7(), _solicitud, TestContext.Current.CancellationToken);
            Assert.True(aprobacion.EsExito, aprobacion.EsFallo ? aprobacion.Error.Codigo : null);
            original = aprobacion.Valor;
        }

        using var sesion = SesionActual.Establecer(_solicitante, "solicitante", _sesionSolicitante, ["CAJERO"]);
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 17, 0, 0, TimeSpan.Zero));
        var servicio = new Contabilizar(new UnidadDeTrabajo(fabrica, traductor, reloj), new SesionActual(), traductor,
            reloj, new AsientoContableRepositorio(), new TransaccionRepositorio());
        var solicitud = new SolicitudContabilizacion(tipo, Dinero.DeCentavos(150000), "Orden aprobada", SolicitudAprobacionId: _solicitud);
        var resultado = await servicio.Ejecutar(new ComandoContabilizacion(Guid.CreateVersion7(), "PRUEBA_ORDEN_PAGO", solicitud), TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Codigo + ": " + resultado.Error.Mensaje : null);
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
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    public async Task Grpc_ExigeDecisionYConservaRechazoExplicito(bool decisionPresente)
    {
        Sembrar();
        using var sesion = SesionActual.Establecer(_supervisor, "supervisor", _sesionSupervisor, ["SUPERVISOR"]);
        var solicitud = new ResolverSolicitudAprobacionSolicitud { ComandoId = new() { Valor = Guid.CreateVersion7().ToString("D") }, SolicitudId = _solicitud.ToString("D"), MotivoRechazo = "Documento incompleto." };
        if (decisionPresente)
        {
            solicitud.Aprobar = false;
        }

        var respuesta = await new SupervisionDeCajaGrpc(CrearServicio()).ResolverSolicitud(ResolverSolicitudAprobacionSolicitud.Parser.ParseFrom(solicitud.ToByteArray()), new ContextoGrpc());
        if (decisionPresente)
        {
            Assert.Null(respuesta.Error);
            Assert.Equal("RECHAZADA", respuesta.Estado);
            return;
        }

        Assert.NotNull(respuesta.Error);
        Assert.Equal("E-AUD-DECISION", respuesta.Error.Codigo);
        using var cn = AbrirConexion();
        Assert.Equal("PENDIENTE", cn.ExecuteScalar<string>("SELECT estado FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id=@id", new { id = _solicitud }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE registro_id=@id", new { id = _solicitud }));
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
        var solicitud = new ResolverSolicitudAprobacionSolicitud { ComandoId = new() { Valor = comando.ToString("D") }, SolicitudId = _solicitud.ToString("D"), Aprobar = true, MotivoRechazo = motivo ?? string.Empty };
        var repetido = await new SupervisionDeCajaGrpc(CrearServicio()).ResolverSolicitud(ResolverSolicitudAprobacionSolicitud.Parser.ParseFrom(solicitud.ToByteArray()), new ContextoGrpc());
        Assert.Null(repetido.Error);
        Assert.Equal(original.Valor.Estado, repetido.Estado);
        Assert.Equal(original.Valor.ResueltaPor.ToString("D"), repetido.ResueltaPor);
        using var cn = AbrirConexion();
        Assert.Equal(1, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE registro_id=@id", new { id = _solicitud }));
    }

    private sealed class ContextoGrpc : ServerCallContext
    {
        protected override string MethodCore => "ResolverSolicitud";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "prueba";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = new();
        protected override CancellationToken CancellationTokenCore => TestContext.Current.CancellationToken;
        protected override Metadata ResponseTrailersCore { get; } = new();
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new(null, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) => throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private ServicioAprobarOperacionConDobleFirma CrearServicio()
    {
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var traductor = new TraductorErrores();
        return new(new UnidadDeTrabajo(fabrica, traductor, reloj), new SolicitudAprobacionRepositorio(),
            new SesionUsuarioRepositorio(), new SesionActual(), traductor, reloj);
    }

    private void Sembrar(string tipoOperacion = "CAPITALIZACION")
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
            """
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@usuario,@rol,'2026-01-01',@actor);
            INSERT INTO aud_rol_permiso(rol_id,permiso,monto_limite) VALUES(@rol,@permiso,999999999999999);
            """, new { usuario = _supervisor, rol = RolSupervisor, actor = SesionActual.UsuarioSistemaId, permiso = ServicioAprobarOperacionConDobleFirma.Permiso });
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
