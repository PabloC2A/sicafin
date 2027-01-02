using System.Globalization;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Integracion.Ahorro;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Integracion")]
public sealed class TasasAlivioYRequisitosIntegracionPruebas : BaseDePrueba
{
    private const string RolRepresentanteId = "4c87f77b-deed-55a2-ac01-f70f80e03581";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string NormaBceId = "7b6a1d4e-5230-5f98-9b14-123456782611";
    private const string Instante = "2026-11-26T10:00:00.000Z";
    private static readonly Guid SesionInstalacionId = Guid.Parse("01920000-0000-7000-8000-000000000001");
    private static readonly DateOnly FechaReferencia = new(2026, 11, 15);

    [Fact]
    public async Task Consultar_AutorizaConPermisoValidoYRechazaSinPermiso_PermitiendoAuditorSoloLectura()
    {
        var ct = TestContext.Current.CancellationToken;
        var permitido = PrepararActor(RolRepresentanteId, conPermiso: true);
        var denegado = PrepararActor(RolCajeroId, conPermiso: false);
        var auditor = PrepararActor(RolAuditorId, conPermiso: false);

        var conPermiso = await ConsultarComoAsync(permitido, "REPRESENTANTE_LEGAL", "2026-11-15", soloVigentes: true, ct);
        Assert.True(conPermiso.Exito, conPermiso.Error?.Mensaje);
        Assert.NotEmpty(conPermiso.Datos!.TasasMaximas);

        var rechazo = await ConsultarComoAsync(denegado, "CAJERO", "2026-11-15", soloVigentes: true, ct);
        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error.Codigo);

        var lecturaAuditor = await ConsultarComoAsync(auditor, "AUDITOR", "2026-11-15", soloVigentes: true, ct);
        Assert.True(lecturaAuditor.Exito, lecturaAuditor.Error?.Mensaje);
        Assert.NotEmpty(lecturaAuditor.Datos!.TasasMaximas);
    }

    [Fact]
    public async Task Grpc_RechazaSesionAusenteUsuarioInactivoYServicioNoDisponible()
    {
        var ct = TestContext.Current.CancellationToken;
        var solicitud = new ConsultarTasasAlivioYRequisitosSolicitud { FechaReferencia = "2026-11-15", SoloVigentes = true };
        var contexto = new ContextoGrpcConsulta(ct);
        var actor = PrepararActor(RolRepresentanteId, conPermiso: true);
        using var proveedor = CrearProveedor(null);
        using var scope = proveedor.CreateScope();
        var productoAhorro = scope.ServiceProvider.GetRequiredService<ServicioDefinirProductoDeAhorro>();
        var sinServicio = new NormasYParametrosGrpc(productoAhorro);
        var noDisponible = await sinServicio.ConsultarTasasAlivioYRequisitos(solicitud, contexto);
        Assert.False(noDisponible.Exito);
        Assert.Equal("E-REG-TASAS-SERVICIO", noDisponible.Error.Codigo);
        Assert.Equal("Consulta de tasas, alivio y requisitos no disponible.", noDisponible.Error.Mensaje);
        Assert.Equal(TipoError.Tecnico, noDisponible.Error.Tipo);

        var servicio = scope.ServiceProvider.GetRequiredService<ServicioConsultarTasasAlivioYRequisitos>();
        var grpc = new NormasYParametrosGrpc(productoAhorro, consultaTasasAlivioYRequisitos: servicio);
        var anonima = await grpc.ConsultarTasasAlivioYRequisitos(solicitud, contexto);
        Assert.False(anonima.Exito);
        Assert.Equal("E-SEG-SESION", anonima.Error.Codigo);

        using var sesion = SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, ["REPRESENTANTE_LEGAL"]);
        var autorizada = await grpc.ConsultarTasasAlivioYRequisitos(solicitud, contexto);
        Assert.True(autorizada.Exito);
        using var cn = AbrirConexion();
        await cn.ExecuteAsync(new CommandDefinition(
            "UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = @UsuarioId;",
            new { actor.UsuarioId }, cancellationToken: ct));
        var inactiva = await grpc.ConsultarTasasAlivioYRequisitos(solicitud, contexto);
        Assert.False(inactiva.Exito);
        Assert.Equal("E-SEG-SESION", inactiva.Error.Codigo);
    }

    [Fact]
    public async Task Consultar_FiltraSoloVigentesPorFechaDeReferenciaYUsaRelojPorDefecto()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor(RolRepresentanteId, conPermiso: true);
        var medidaVigenteId = Guid.CreateVersion7();
        var medidaFuturaId = Guid.CreateVersion7();

        SesionDePrueba ??= SesionInstalacionId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT INTO cre_medida_alivio (medida_id, norma_id, codigo_reporte, aplicable_desde, aplicable_hasta, reportar_hasta)
                VALUES (@medidaId, @normaId, @codigo, @desde, NULL, NULL);
                """,
                new object[]
                {
                    new { medidaId = medidaVigenteId.ToString("D"), normaId = NormaBceId, codigo = "ALIVIO-VIGENTE", desde = "2026-11-01" },
                    new { medidaId = medidaFuturaId.ToString("D"), normaId = NormaBceId, codigo = "ALIVIO-FUTURA", desde = "2027-01-01" },
                });
        }

        var vigentes = await ConsultarComoAsync(actor, "REPRESENTANTE_LEGAL", "2026-11-15", soloVigentes: true, ct);
        Assert.True(vigentes.Exito, vigentes.Error?.Mensaje);
        Assert.Contains(vigentes.Datos!.MedidasAlivio, m => m.MedidaId == medidaVigenteId);
        Assert.DoesNotContain(vigentes.Datos.MedidasAlivio, m => m.MedidaId == medidaFuturaId);

        var todas = await ConsultarComoAsync(actor, "REPRESENTANTE_LEGAL", "2026-11-15", soloVigentes: false, ct);
        Assert.True(todas.Exito, todas.Error?.Mensaje);
        Assert.Contains(todas.Datos!.MedidasAlivio, m => m.MedidaId == medidaVigenteId);
        Assert.Contains(todas.Datos.MedidasAlivio, m => m.MedidaId == medidaFuturaId);

        var pasadas = await ConsultarComoAsync(actor, "REPRESENTANTE_LEGAL", "2020-01-01", soloVigentes: true, ct);
        Assert.True(pasadas.Exito, pasadas.Error?.Mensaje);
        Assert.Empty(pasadas.Datos!.TasasMaximas);
        Assert.Empty(pasadas.Datos.MedidasAlivio);
        Assert.Empty(pasadas.Datos.RequisitosCargo);

        var fechaInvalida = await ConsultarComoAsync(actor, "REPRESENTANTE_LEGAL", "15/11/2026", soloVigentes: true, ct);
        Assert.True(fechaInvalida.EsFallo);
        Assert.Equal("E-REG-FECHA", fechaInvalida.Error.Codigo);

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 15, 8, 0, 0, TimeSpan.Zero));
        var porDefecto = await ConsultarComoConRelojAsync(actor, "REPRESENTANTE_LEGAL", null, soloVigentes: true, reloj, ct);
        Assert.True(porDefecto.Exito, porDefecto.Error?.Mensaje);
        Assert.Equal(
            vigentes.Datos.TasasMaximas.Select(t => t.TasaMaximaId).Order(),
            porDefecto.Datos!.TasasMaximas.Select(t => t.TasaMaximaId).Order());
    }

    [Fact]
    public async Task Consultar_DevuelveDatosAlmacenadosConEtiquetasHumanasYResumenDeTerritorios()
    {
        var ct = TestContext.Current.CancellationToken;
        var actor = PrepararActor(RolRepresentanteId, conPermiso: true);
        var medidaId = Guid.CreateVersion7();

        SesionDePrueba ??= SesionInstalacionId;
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha'), ('01', 'Azuay');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                INSERT INTO cre_medida_alivio (medida_id, norma_id, codigo_reporte, aplicable_desde, aplicable_hasta, reportar_hasta)
                VALUES (@medidaId, @normaId, 'ALIVIO-TERRITORIO', '2026-11-01', '2026-12-31', '2027-01-15');
                INSERT INTO cre_medida_alivio_territorio (medida_id, provincia_id, canton_id, parroquia_id)
                VALUES (@medidaId, '17', NULL, NULL), (@medidaId, '17', '1701', NULL), (@medidaId, '01', NULL, NULL);
                """,
                new { medidaId = medidaId.ToString("D"), normaId = NormaBceId });
        }

        var respuesta = await ConsultarComoAsync(actor, "REPRESENTANTE_LEGAL", "2026-11-15", soloVigentes: true, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);

        var tasa = respuesta.Datos!.TasasMaximas.First(t => t.CodigoSegmento == "CONSUMO");
        Assert.False(string.IsNullOrWhiteSpace(tasa.NombreSegmento));
        Assert.False(string.IsNullOrWhiteSpace(tasa.NumeroNorma));
        Assert.False(string.IsNullOrWhiteSpace(tasa.TituloNorma));
        Assert.True(tasa.TasaEfectivaMaximaMillonesimas > 0);
        Assert.Equal(new DateOnly(2026, 11, 1), tasa.VigenteDesde);

        var medida = Assert.Single(respuesta.Datos.MedidasAlivio, m => m.MedidaId == medidaId);
        Assert.Equal("ALIVIO-TERRITORIO", medida.CodigoReporte);
        Assert.Equal("2026-11-01", medida.AplicableDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Assert.Equal(new DateOnly(2026, 12, 31), medida.AplicableHasta);
        Assert.Equal(new DateOnly(2027, 1, 15), medida.ReportarHasta);
        Assert.Equal(3, medida.CantidadTerritorios);
        Assert.Equal("Azuay, Pichincha", medida.TerritoriosResumen);
        Assert.False(string.IsNullOrWhiteSpace(medida.NumeroNorma));

        var requisito = respuesta.Datos.RequisitosCargo[0];
        Assert.True(requisito.CodigoGrupo is "G1" or "G2" or "G3");
        Assert.False(string.IsNullOrWhiteSpace(requisito.Cargo));
        Assert.False(string.IsNullOrWhiteSpace(requisito.Requisito));
        Assert.False(string.IsNullOrWhiteSpace(requisito.NumeroArticulo));
        Assert.False(string.IsNullOrWhiteSpace(requisito.NumeroNorma));
        Assert.False(string.IsNullOrWhiteSpace(requisito.TituloNorma));
    }

    private async Task<RespuestaAplicacion<TasasAlivioYRequisitosConsulta>> ConsultarComoAsync(
        ActorPrueba actor, string rol, string? fecha, bool soloVigentes, CancellationToken ct) =>
        await ConsultarComoConRelojAsync(actor, rol, fecha, soloVigentes, null, ct);

    private async Task<RespuestaAplicacion<TasasAlivioYRequisitosConsulta>> ConsultarComoConRelojAsync(
        ActorPrueba actor, string rol, string? fecha, bool soloVigentes, TimeProvider? reloj, CancellationToken ct)
    {
        using var sesion = SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, [rol]);
        using var proveedor = CrearProveedor(reloj);
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioConsultarTasasAlivioYRequisitos>();
        return await servicio.Consultar(fecha, soloVigentes, ct: ct);
    }

    private ServiceProvider CrearProveedor(TimeProvider? reloj)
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
        if (reloj is not null)
        {
            servicios.AddSingleton(reloj);
        }

        new ModuloNormasYParametros().RegistrarServicios(servicios, configuracion);
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        return servicios.BuildServiceProvider();
    }

    private ActorPrueba PrepararActor(string rolId, bool conPermiso)
    {
        SesionDePrueba ??= SesionInstalacionId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var cedula = Random.Shared.NextInt64(1700000000, 1799999999).ToString(CultureInfo.InvariantCulture);
        var nombreUsuario = $"consulta.tasas.{personaId:N}";

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Usuario', 'Consulta',
                '1988-05-12', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, @instante
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @instante, '127.0.0.1', 'QA Tasas', 'EXITO', @huella);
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

        if (conPermiso)
        {
            cn.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new { rolId, permiso = "d12.versionar_parametro_normativo" },
                tx);
        }

        tx.Commit();
        return new ActorPrueba(usuarioId, sesionId, nombreUsuario);
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId, string NombreUsuario);
}
