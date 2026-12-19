using Dapper;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.Servicio;

/// <summary>
/// Pruebas reales de borde gRPC (sin mocks de persistencia, contra SQLite3MC) y registro de pantallas
/// de Escritorio para Capacidades Institucionales, Autorizaciones Externas e Historial de Auditoría.
/// </summary>
public sealed class CapacidadesAutorizacionesYAuditoriaGrpcYEscritorioPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 16, 0, 0, TimeSpan.Zero);

    public CapacidadesAutorizacionesYAuditoriaGrpcYEscritorioPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task EndpointsGrpcDeCapacidadesAutorizacionesYHistorialOperanExtremoAExtremoContraSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        var fabrica = CrearFabricaOperativaConSesionActual();
        var traductor = new TraductorErrores();
        var reloj = new RelojPrueba(Instante);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consulta = new ConsultaSql(fabrica);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var sesion = new SesionActual();

        var repoCap = new CapacidadInstitucionalRepositorio(consulta);
        var repoAut = new ReferenciaAutorizacionRepositorio(consulta);
        var repoHist = new EventoOperacionRepositorio(consulta);
        var repoSesiones = new SesionUsuarioRepositorio(consulta);

        var svcCap = new ServicioConfigurarCapacidadesInstitucionales(ejecutor, repoCap, repoSesiones, sesion, reloj);
        var svcAut = new ServicioAutorizacionesExternas(ejecutor, repoAut, repoHist, sesion, reloj);
        var svcHist = new ServicioHistorialAuditoria(uow, repoHist, repoSesiones, sesion, reloj);

        var grpc = new SeguridadYAdministracionGrpc(
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            NullLogger<SeguridadYAdministracionGrpc>.Instance,
            consulta,
            servicioCapacidades: svcCap,
            servicioAutorizacionesExternas: svcAut,
            servicioHistorialAuditoria: svcHist);

        var (actorId, sesionId) = await CrearUsuarioOperadorIntegralAsync("operador.grpc.v14", ct);
        using var ambito = SesionActual.Establecer(actorId, "operador.grpc.v14", sesionId, [PermisosSistema.RolOperadorIntegral]);
        var contexto = new ContextoGrpcPrueba(ct);

        // 1. Listar y actualizar capacidad institucional vía gRPC
        var listaCap = await grpc.ListarCapacidadesInstitucionales(new ListarCapacidadesInstitucionalesSolicitud(), contexto);
        Assert.True(listaCap.Exito, listaCap.Error?.Mensaje);
        Assert.Contains(listaCap.Capacidades, c => c.Codigo == "PRESUPUESTO" && c.Estado == "DESHABILITADA");

        var actCap = await grpc.ActualizarCapacidadInstitucional(
            new ActualizarCapacidadInstitucionalSolicitud
            {
                ComandoId = new ComandoId { Valor = Guid.CreateVersion7().ToString("D") },
                CodigoCapacidad = "PRESUPUESTO",
                NuevoEstado = "SOLO_CONSULTA",
                NuevaModalidad = "INTERNA",
                VigenteDesde = "2026-12-14",
                MotivoCambio = "Activación consultiva vía gRPC",
            },
            contexto);
        Assert.True(actCap.Exito, actCap.Error?.Mensaje);
        Assert.Equal("SOLO_CONSULTA", actCap.Capacidad.Estado);

        // 2. Registrar y listar autorización externa vía gRPC
        var regAut = await grpc.RegistrarAutorizacionExterna(
            new RegistrarAutorizacionExternaSolicitud
            {
                ComandoId = new ComandoId { Valor = Guid.CreateVersion7().ToString("D") },
                Referencia = "Acta N.º 020-2026, punto 3",
                FechaAutorizacion = "2026-12-14",
                EmitidaPor = "Consejo de Administración",
                Observacion = "Respaldo institucional de prueba gRPC",
            },
            contexto);
        Assert.True(regAut.Exito, regAut.Error?.Mensaje);
        Assert.Equal("Acta N.º 020-2026, punto 3", regAut.Autorizacion.Referencia);

        var listAut = await grpc.ListarAutorizacionesExternas(
            new ListarAutorizacionesExternasSolicitud { FiltroReferencia = "020-2026", Limite = 20 },
            contexto);
        Assert.True(listAut.Exito, listAut.Error?.Mensaje);
        Assert.Single(listAut.Autorizaciones);

        // 3. Consultar historial funcional, exportar CSV y verificar integridad vía gRPC
        var hist = await grpc.ConsultarHistorialAuditoria(
            new ConsultarHistorialAuditoriaSolicitud { Modulo = "AUTORIZACIONES", Limite = 50 },
            contexto);
        Assert.True(hist.Exito, hist.Error?.Mensaje);
        Assert.NotEmpty(hist.Entradas);

        var csv = await grpc.ExportarHistorialAuditoriaCsv(
            new ConsultarHistorialAuditoriaSolicitud { Modulo = "AUTORIZACIONES", Limite = 50 },
            contexto);
        Assert.True(csv.Exito, csv.Error?.Mensaje);
        Assert.Contains("Acta N.º 020-2026, punto 3", csv.ContenidoCsv, StringComparison.Ordinal);

        var integridad = await grpc.VerificarIntegridadHistorialAuditoria(
            new VerificarIntegridadHistorialAuditoriaSolicitud(),
            contexto);
        Assert.True(integridad.Exito, integridad.Error?.Mensaje);
        Assert.True(integridad.CadenaIntegra);
        Assert.Equal(0, integridad.RupturasDetectadas);
    }

    [Fact]
    public void RegistroDescriptoresPantallasIncluyeLasTresNuevasPantallasConPermisosEfectivos()
    {
        Assert.True(RegistroDescriptoresPantallas.EstaRegistrada(typeof(PantallaCapacidadesInstitucionalesViewModel)));
        Assert.True(RegistroDescriptoresPantallas.EstaRegistrada(typeof(PantallaHistorialAuditoriaViewModel)));
        Assert.True(RegistroDescriptoresPantallas.EstaRegistrada(typeof(PantallaAutorizacionesExternasViewModel)));

        var descCap = RegistroDescriptoresPantallas.Obtener(typeof(PantallaCapacidadesInstitucionalesViewModel));
        var descHist = RegistroDescriptoresPantallas.Obtener(typeof(PantallaHistorialAuditoriaViewModel));
        var descAut = RegistroDescriptoresPantallas.Obtener(typeof(PantallaAutorizacionesExternasViewModel));

        Assert.NotNull(descCap);
        Assert.NotNull(descHist);
        Assert.NotNull(descAut);

        var sesionOperador = new ContextoSesionCliente(
            new ResultadoInicioSesionCliente(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                "operadora.unica",
                "token-prueba",
                [PermisosSistema.RolOperadorIntegral],
                [
                    CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
                    CatalogoPermisos.AuditoriaConsultar,
                    CatalogoPermisos.InstitucionVer,
                ],
                [
                    CatalogoPermisos.ConfigurarCapacidadesInstitucionales,
                    CatalogoPermisos.AuditoriaConsultar,
                    CatalogoPermisos.InstitucionVer,
                ]));

        Assert.True(descCap.PuedeAcceder(sesionOperador, null!));
        Assert.True(descHist.PuedeAcceder(sesionOperador, null!));
        Assert.True(descAut.PuedeAcceder(sesionOperador, null!));
    }

    private async Task<(Guid UsuarioId, Guid SesionId)> CrearUsuarioOperadorIntegralAsync(string nombreUsuario, CancellationToken ct)
    {
        using var conn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await conn.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = PermisosSistema.RolOperadorIntegral },
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Operadora', 'Grpc', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T15:55:00.000Z', '127.0.0.1', 'Caja-Grpc', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion = $"17{Random.Shared.Next(10000000, 99999999)}",
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return (usuarioId, sesionId);
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed class ContextoGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "test";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore => [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new(string.Empty, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) => throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
