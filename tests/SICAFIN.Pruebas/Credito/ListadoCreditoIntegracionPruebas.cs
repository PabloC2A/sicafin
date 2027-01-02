using Dapper;
using Grpc.Core;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Contratos.Credito;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Credito;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Credito;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Credito;

[Trait("Categoria", "Integracion")]
public sealed class ListadoCreditoIntegracionPruebas : BaseDePrueba
{
    public ListadoCreditoIntegracionPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task Listar_ValidaPermisosFiltrosPaginacionYEnmascaramiento()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = Guid.CreateVersion7();
        var personaActor = Guid.CreateVersion7();
        var persona = Guid.CreateVersion7();
        var socio = Guid.CreateVersion7();
        var solicitud = Guid.CreateVersion7();
        var solicitud2 = Guid.CreateVersion7();
        var credito = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
              fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
              actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@personaActor, 'N', 'C', '1700000001', 'Operador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z'),
              (@persona, 'N', 'C', '1700000002', 'Ana', 'Perez', '1990-01-01', 'F', 'SOLTERO',
              'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@actor, @personaActor, 'listado.prueba', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            """, new { personaActor, persona, actor }, cancellationToken: ct));

        var fabrica = CrearFabricaOperativaConSesionActual();
        var consulta = new ConsultaSql(fabrica);
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var servicio = new ServicioListarCreditoYSolicitudes(uow,
            new ListadoCreditoRepositorio(), new UsuarioRepositorio(consulta), new SesionUsuarioRepositorio(consulta),
            new SesionActual(), traductor);
        var documento = new DocumentoCreditoRepositorio();
        var completar = new ServicioCompletarExpedienteDeCredito(new SICAFIN.Aplicacion.Comun.EjecutorComandoIdempotente(uow, traductor),
            uow, traductor, new SolicitudCreditoRepositorio(), new ExpedienteCreditoRepositorio(documento), documento,
            new ArchivoDigitalRepositorio(), new AlmacenArchivoDigitalLocal(Path.Combine(CarpetaTemporal, "archivos")),
            new UsuarioRepositorio(consulta), new SesionUsuarioRepositorio(consulta), new SesionActual(), TimeProvider.System);
        var grpc = new CreditoGrpc(completar, servicioListado: servicio);
        var contexto = new ContextoLlamadaGrpcPrueba(ct);
        var pedido = new ListarCreditoYSolicitudesSolicitud { Solicitudes = true };
        using var ambito = SesionActual.Establecer(actor, "listado.prueba", sesionId, []);
        var denegada = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.False(denegada.Exito);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", denegada.Error.Codigo);
        Assert.Empty(denegada.Filas);
        pedido.Solicitudes = false;
        var creditosDenegados = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.False(creditosDenegados.Exito);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", creditosDenegados.Error.Codigo);
        Assert.Empty(creditosDenegados.Filas);
        pedido.Solicitudes = true;

        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@actor, '9798af13-7c10-5ba2-8dc0-92c718ff0a8b', '2020-01-01', @sistema);
            """, new { actor, sistema = SesionActual.UsuarioSistemaId }, cancellationToken: ct));
        var vacia = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.True(vacia.Exito, vacia.Error?.Mensaje);
        Assert.Empty(vacia.Filas);

        // Las referencias de producto y manual no intervienen en la proyección; se aíslan en esta copia.
        await cn.ExecuteAsync(new CommandDefinition("PRAGMA foreign_keys = OFF;", cancellationToken: ct));
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socio, @persona, 'SOC-LIST', '2026-01-01', 'ACTIVO', 0);
            INSERT INTO cre_solicitud_credito (solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses,
              destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, estado)
            VALUES (@solicitud, @socio, @referencia, @referencia, 12345, 12, 'Prueba', 10000, 0, 0, 'INGRESADA'),
                   (@solicitud2, @socio, @referencia, @referencia, 23456, 12, 'Prueba', 10000, 0, 0, 'APROBADA');
            INSERT INTO cre_credito (credito_id, numero_operacion, solicitud_id, socio_id, producto_id, monto, numero_cuotas,
              periodicidad_pago, tipo_origen, origen_operacion, tipo_operacion, destino_financiero, actividad_destino,
              parroquia_destino_id, fecha_concesion, fecha_vencimiento, tasa_nominal_anual, tasa_efectiva_anual, estado)
            VALUES (@credito, 'OP-LIST', @solicitud2, @socio, @referencia, 23456, 12, 'MENSUAL', 'NUEVA',
              'NACIONAL', 'CONSUMO', 'CONSUMO', 'COMERCIO', '170150', '2026-01-01', '2027-01-01', 1000, 1000, 'VIGENTE');
            """, new { socio, persona, solicitud, solicitud2, credito, referencia = Guid.CreateVersion7() }, cancellationToken: ct));
        await cn.ExecuteAsync(new CommandDefinition("PRAGMA foreign_keys = ON;", cancellationToken: ct));

        pedido.TamanoPagina = 1;
        var primera = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.Equal(2, primera.TotalRegistros);
        Assert.Equal(1, primera.ConteosPorEstado["INGRESADA"]);
        Assert.Equal("****0002", Assert.Single(primera.Filas).IdentificacionEnmascarada);
        pedido.Pagina = 2;
        Assert.NotEqual(Assert.Single(primera.Filas).SolicitudId,
            Assert.Single((await grpc.ListarCreditoYSolicitudes(pedido, contexto)).Filas).SolicitudId);
        pedido.Pagina = 99;
        var fuera = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.True(fuera.Exito);
        Assert.Equal(2, fuera.TotalRegistros);
        Assert.Single(fuera.Filas);
        pedido.Pagina = 1;
        pedido.Busqueda = "1700000002";
        pedido.Estado = "aprobada";
        var sinAccesoIdentificacion = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.True(sinAccesoIdentificacion.Exito);
        Assert.Empty(sinAccesoIdentificacion.Filas);
        await cn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite)
            VALUES ('9798af13-7c10-5ba2-8dc0-92c718ff0a8b', 'd3.registrar_persona', 0);
            """, cancellationToken: ct));
        var filtrada = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.Equal(solicitud2.ToString("D"), Assert.Single(filtrada.Filas).SolicitudId);
        pedido.Busqueda = "170000000";
        Assert.Empty((await grpc.ListarCreditoYSolicitudes(pedido, contexto)).Filas);
        pedido.Solicitudes = false;
        pedido.Estado = "vigente";
        pedido.Busqueda = "OP-LIST";
        var creditoListado = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
        Assert.True(creditoListado.Exito, creditoListado.Error?.Mensaje);
        Assert.Equal(credito.ToString("D"), Assert.Single(creditoListado.Filas).CreditoId);
        string[] permisosCredito =
        [
            ServicioCastigarCredito.PermisoCastigarCredito,
            ServicioRegistrarGarantia.PermisoRegistrarGarantia,
            ServicioPrecancelarCredito.PermisoPrecancelarCredito,
            ServicioCobrarCuotaDeCredito.PermisoCobrarCuota,
        ];
        for (var i = 0; i < permisosCredito.Length; i++)
        {
            var personaOperadora = Guid.CreateVersion7();
            var usuario = Guid.CreateVersion7();
            var rol = Guid.CreateVersion7();
            var permiso = permisosCredito[i];
            var nombreUsuario = $"operador.credito.{i}";
            await cn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                  fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                  actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
                VALUES (@personaOperadora, 'N', 'C', @identificacion, 'Operador', 'Prueba', '1990-01-01', 'M', 'SOLTERO',
                  'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'COMERCIO', 100000, 0, '2026-01-01T00:00:00.000Z');
                INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
                SELECT @usuario, @personaOperadora, @nombreUsuario, hash_clave, 'ACTIVO', 0, '2026-01-01'
                FROM aud_usuario WHERE usuario_id = @actor;
                INSERT INTO aud_rol (rol_id, nombre) VALUES (@rol, @nombreUsuario);
                INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@usuario, @rol, '2020-01-01', @sistema);
                """, new
            {
                personaOperadora,
                usuario,
                rol,
                permiso,
                nombreUsuario,
                actor,
                identificacion = $"170000001{i}",
                sistema = SesionActual.UsuarioSistemaId
            }, cancellationToken: ct));

            using var sesionLimitada = SesionActual.Establecer(usuario, nombreUsuario, Guid.CreateVersion7(), []);
            pedido.Busqueda = "OP-LIST";
            var consultaLimitada = await grpc.ListarCreditoYSolicitudes(pedido, contexto);
            Assert.True(consultaLimitada.Exito, $"{permiso}: {consultaLimitada.Error?.Codigo}");
            Assert.Equal(credito.ToString("D"), Assert.Single(consultaLimitada.Filas).CreditoId);
            Assert.Equal("****0002", consultaLimitada.Filas[0].IdentificacionEnmascarada);

            pedido.Busqueda = "1700000002";
            Assert.Empty((await grpc.ListarCreditoYSolicitudes(pedido, contexto)).Filas);
            var solicitudesDenegadas = await grpc.ListarCreditoYSolicitudes(
                new ListarCreditoYSolicitudesSolicitud { Solicitudes = true }, contexto);
            Assert.False(solicitudesDenegadas.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", solicitudesDenegadas.Error.Codigo);
        }

        pedido.Estado = "INVALIDO";
        Assert.False((await grpc.ListarCreditoYSolicitudes(pedido, contexto)).Exito);
    }

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.credito.v1.ServicioCredito/ListarCreditoYSolicitudes";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:5001";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new(null, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
