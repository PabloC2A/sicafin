using System.Globalization;
using Dapper;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;
using Xunit;

namespace SICAFIN.Pruebas.ControlAcceso;

/// <summary>
/// Pruebas reales contra SQLite3MC para certificar la auditoría funcional transversal
/// automática emitida atómicamente desde <see cref="UnidadDeTrabajo"/> en <c>aud_evento_operacion</c>.
/// </summary>
public sealed class AtomicidadHistorialOperacionesPruebas : BaseDePrueba
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 16, 30, 0, TimeSpan.Zero);

    public AtomicidadHistorialOperacionesPruebas()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task ConfirmarComandoFinanciero_SinEventoExplicito_RegistraEventoAutomaticoEnAudEventoOperacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, sesionId) = await CrearUsuarioYSesionAsync("cajero.ola3.auto", ct);
        using var ambito = SesionActual.Establecer(usuarioId, "cajero.ola3.auto", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var uow = CrearUnidadDeTrabajo();
        var comandoId = Guid.CreateVersion7();
        var recursoId = Guid.CreateVersion7().ToString("D");

        await using var tx = await uow.Iniciar(ct);
        var confirmacion = await tx.Confirmar(
            comandoId,
            "D4.RegistrarDeposito",
            "aho_movimiento_ahorro",
            recursoId,
            new { MontoCentavos = 150_00L },
            ct);

        Assert.True(confirmacion.EsExito, confirmacion.EsFallo ? confirmacion.Error.Mensaje : null);

        using var cn = AbrirConexion();
        var eventos = (await cn.QueryAsync<FilaEventoAuditoria>(
            new CommandDefinition(
                """
                SELECT evento_operacion_id AS EventoOperacionId,
                       sesion_usuario_id AS SesionUsuarioId,
                       usuario_id AS UsuarioId,
                       comando_id AS ComandoId,
                       modulo AS Modulo,
                       operacion AS Operacion,
                       entidad AS Entidad,
                       recurso_id AS RecursoId,
                       resultado AS Resultado,
                       comprobante_codigo AS ComprobanteCodigo,
                       detalle_resumen AS DetalleResumen
                FROM aud_evento_operacion
                WHERE comando_id = @comandoId;
                """,
                new { comandoId = comandoId.ToString("D") },
                cancellationToken: ct))).ToList();

        var evento = Assert.Single(eventos);
        Assert.Equal(sesionId.ToString("D"), evento.SesionUsuarioId);
        Assert.Equal(usuarioId.ToString("D"), evento.UsuarioId);
        Assert.Equal("AHORRO", evento.Modulo);
        Assert.Equal("D4.RegistrarDeposito", evento.Operacion);
        Assert.Equal("aho_movimiento_ahorro", evento.Entidad);
        Assert.Equal(recursoId, evento.RecursoId);
        Assert.Equal("EXITO", evento.Resultado);
    }

    [Fact]
    public async Task ConfirmarComando_ConEventoExplicitoPrevio_NoDuplicaYConservaMetadatosEnriquecidos()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, sesionId) = await CrearUsuarioYSesionAsync("operador.ola3.explicito", ct);
        using var ambito = SesionActual.Establecer(usuarioId, "operador.ola3.explicito", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var fabrica = CrearFabricaOperativaConSesionActual();
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErrores(), new RelojPrueba(Instante));
        var repoEventos = new EventoOperacionRepositorio(new ConsultaSql(fabrica));

        var comandoId = Guid.CreateVersion7();
        var recursoId = Guid.CreateVersion7().ToString("D");

        await using var tx = await uow.Iniciar(ct);
        var eventoExplicito = EventoOperacionAuditoria.Crear(
            Guid.CreateVersion7(),
            sesionId,
            usuarioId,
            comandoId,
            Instante,
            "CREDITO",
            "D5.DesembolsarCredito",
            "cre_credito",
            recursoId,
            ResultadoEventoOperacion.Exito,
            motivo: null,
            autorizacionId: null,
            asientoId: null,
            comprobanteCodigo: "COMP-DES-2026-0001",
            detalleResumen: "Desembolso enriquecido con comprobante").Valor;

        await repoEventos.Insertar(tx, eventoExplicito, ct);

        var confirmacion = await tx.Confirmar(
            comandoId,
            "D5.DesembolsarCredito",
            "cre_credito",
            recursoId,
            new { CreditoId = recursoId },
            ct);

        Assert.True(confirmacion.EsExito, confirmacion.EsFallo ? confirmacion.Error.Mensaje : null);

        using var cn = AbrirConexion();
        var eventos = (await cn.QueryAsync<FilaEventoAuditoria>(
            new CommandDefinition(
                """
                SELECT evento_operacion_id AS EventoOperacionId,
                       sesion_usuario_id AS SesionUsuarioId,
                       usuario_id AS UsuarioId,
                       comando_id AS ComandoId,
                       modulo AS Modulo,
                       operacion AS Operacion,
                       entidad AS Entidad,
                       recurso_id AS RecursoId,
                       resultado AS Resultado,
                       comprobante_codigo AS ComprobanteCodigo,
                       detalle_resumen AS DetalleResumen
                FROM aud_evento_operacion
                WHERE comando_id = @comandoId;
                """,
                new { comandoId = comandoId.ToString("D") },
                cancellationToken: ct))).ToList();

        var unico = Assert.Single(eventos);
        Assert.Equal(eventoExplicito.EventoOperacionId.ToString("D"), unico.EventoOperacionId);
        Assert.Equal("COMP-DES-2026-0001", unico.ComprobanteCodigo);
        Assert.Equal("Desembolso enriquecido con comprobante", unico.DetalleResumen);
    }

    [Fact]
    public async Task TransaccionRevertida_NoDejaEventoHuerfanoEnAudEventoOperacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var (usuarioId, sesionId) = await CrearUsuarioYSesionAsync("operador.ola3.rollback", ct);
        using var ambito = SesionActual.Establecer(usuarioId, "operador.ola3.rollback", sesionId, [PermisosSistema.RolOperadorIntegral]);

        var uow = CrearUnidadDeTrabajo();
        var comandoId = Guid.CreateVersion7();

        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Deshacer(ct);
        }

        using var cn = AbrirConexion();
        var cantidad = await cn.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COUNT(*) FROM aud_evento_operacion WHERE comando_id = @comandoId;",
                new { comandoId = comandoId.ToString("D") },
                cancellationToken: ct));

        Assert.Equal(0, cantidad);
    }

    [Fact]
    public async Task ConsultaIdempotenciaAuditoria_UsaIndiceCoveringSinFullTableScan()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var filas = (await cn.QueryAsync<(int Id, int Parent, int NotUsed, string Detail)>(
            new CommandDefinition(
                "EXPLAIN QUERY PLAN SELECT 1 FROM aud_evento_operacion WHERE comando_id = @comandoId;",
                new { comandoId = Guid.CreateVersion7().ToString("D") },
                cancellationToken: ct))).ToList();

        Assert.NotEmpty(filas);
        var plan = string.Join(" | ", filas.Select(f => f.Detail));
        Assert.Contains("idx_aud_evento_operacion_comando_id", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("SCAN aud_evento_operacion", plan, StringComparison.OrdinalIgnoreCase);
    }

    private UnidadDeTrabajo CrearUnidadDeTrabajo() =>
        new(CrearFabricaOperativaConSesionActual(), new TraductorErrores(), new RelojPrueba(Instante));

    private async Task<(Guid UsuarioId, Guid SesionId)> CrearUsuarioYSesionAsync(string nombreUsuario, CancellationToken ct)
    {
        using var cn = AbrirConexion();
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var rolId = await cn.QuerySingleAsync<string>(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = PermisosSistema.RolOperadorIntegral });

        await cn.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Auditor', 'Transversal', NULL,
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @inicio, '127.0.0.1', 'Terminal-Ola3', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion = $"17{Random.Shared.Next(10000000, 99999999)}",
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                inicio = Instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        return (usuarioId, sesionId);
    }

    private sealed class FilaEventoAuditoria
    {
        public string EventoOperacionId { get; init; } = string.Empty;
        public string SesionUsuarioId { get; init; } = string.Empty;
        public string UsuarioId { get; init; } = string.Empty;
        public string? ComandoId { get; init; }
        public string Modulo { get; init; } = string.Empty;
        public string Operacion { get; init; } = string.Empty;
        public string Entidad { get; init; } = string.Empty;
        public string RecursoId { get; init; } = string.Empty;
        public string Resultado { get; init; } = string.Empty;
        public string? ComprobanteCodigo { get; init; }
        public string? DetalleResumen { get; init; }
    }

    private sealed class RelojPrueba(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
