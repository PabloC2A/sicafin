using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Aplicacion.RiesgoCrediticio;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "OLA2-T1")]
public sealed class RemediacionOla2RbacYCatalogosPruebas : BaseDePrueba
{
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";
    private const string RolContadorId = "8478405f-5c9c-57f9-a00f-b3926dd687fd";
    private const string RolAuditorId = "52eb93ee-18da-5c06-bc11-6359f09e6550";
    private const string HashClave = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private static readonly DateTimeOffset Instante = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EvaluadorCapacidadesSesion_AuditorConPermisosAuditoria_ExponePermisosHistorialAuditoria()
    {
        var capacidades = EvaluadorCapacidadesSesion.Calcular(
            ["AUDITOR"],
            [
                PermisosSistema.AuditoriaConsultar,
                PermisosSistema.AuditoriaVerDetalle,
                PermisosSistema.AuditoriaExportar,
                PermisosSistema.AuditoriaVerificarIntegridad,
            ]);

        Assert.Contains(PermisosSistema.AuditoriaConsultar, capacidades);
        Assert.Contains(PermisosSistema.AuditoriaVerDetalle, capacidades);
        Assert.Contains(PermisosSistema.AuditoriaExportar, capacidades);
        Assert.Contains(PermisosSistema.AuditoriaVerificarIntegridad, capacidades);
    }

    [Fact]
    public async Task ConsultasCatalogo_DesacopladasDeAdminYSecretario_PermitenPerfilesOperativosYRechazanSinPermiso()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = CrearProveedorServicios();
        using var scope = sp.CreateScope();

        var (cajeroId, cajeroSes) = SembrarUsuario("0901020305", "cajero.ola2", RolCajeroId);
        var (contadorId, contadorSes) = SembrarUsuario("1710020102", "contador.ola2", RolContadorId);
        var (auditorId, auditorSes) = SembrarUsuario("1710020103", "auditor.ola2", RolAuditorId);
        var (sinRolId, sinRolSes) = SembrarUsuario("1710020104", "sinrol.ola2", rolId: null);

        var svcCajas = scope.ServiceProvider.GetRequiredService<ServicioConfigurarCajasYTiposDeTransaccion>();
        var svcUsuarios = scope.ServiceProvider.GetRequiredService<ServicioAdministrarUsuariosYRoles>();
        var svcPersonas = scope.ServiceProvider.GetRequiredService<ServicioRegistrarPersona>();
        var svcNormas = scope.ServiceProvider.GetRequiredService<ServicioRegistrarNormaYObligaciones>();

        // 1. Cajas y tipos: CAJERO y AUDITOR pueden consultar; usuario sin permisos es rechazado.
        using (SesionActual.Establecer(cajeroId, "cajero.ola2", cajeroSes, ["CAJERO"]))
        {
            Assert.True((await svcCajas.ListarCajasYTipos(ct: ct)).EsExito);
        }
        using (SesionActual.Establecer(auditorId, "auditor.ola2", auditorSes, ["AUDITOR"]))
        {
            Assert.True((await svcCajas.ListarCajasYTipos(ct: ct)).EsExito);
        }
        using (SesionActual.Establecer(sinRolId, "sinrol.ola2", sinRolSes, []))
        {
            var rechazo = await svcCajas.ListarCajasYTipos(ct: ct);
            Assert.True(rechazo.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error.Codigo);
        }

        // 2. Directorio de usuarios/roles: CAJERO y CONTADOR pueden consultar; sin permisos rechazado.
        using (SesionActual.Establecer(cajeroId, "cajero.ola2", cajeroSes, ["CAJERO"]))
        {
            Assert.True((await svcUsuarios.AutorizarConsultaUsuariosYRoles(ct)).Exito);
        }
        using (SesionActual.Establecer(contadorId, "contador.ola2", contadorSes, ["CONTADOR"]))
        {
            Assert.True((await svcUsuarios.AutorizarConsultaUsuariosYRoles(ct)).Exito);
        }
        using (SesionActual.Establecer(sinRolId, "sinrol.ola2", sinRolSes, []))
        {
            var rechazo = await svcUsuarios.AutorizarConsultaUsuariosYRoles(ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error?.Codigo);
        }

        // 3. Búsqueda de personas: CONTADOR y AUDITOR pueden buscar; sin permisos rechazado.
        using (SesionActual.Establecer(contadorId, "contador.ola2", contadorSes, ["CONTADOR"]))
        {
            Assert.True((await svcPersonas.BuscarPersona("0901020305", "C", ct)).EsExito);
        }
        using (SesionActual.Establecer(auditorId, "auditor.ola2", auditorSes, ["AUDITOR"]))
        {
            Assert.True((await svcPersonas.BuscarPersona("0901020305", "C", ct)).EsExito);
        }
        using (SesionActual.Establecer(sinRolId, "sinrol.ola2", sinRolSes, []))
        {
            var rechazo = await svcPersonas.BuscarPersona("0901020305", "C", ct);
            Assert.True(rechazo.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error.Codigo);
        }

        // 4. Normas y obligaciones: CONTADOR y AUDITOR pueden consultar; sin permisos rechazado.
        using (SesionActual.Establecer(contadorId, "contador.ola2", contadorSes, ["CONTADOR"]))
        {
            Assert.True((await svcNormas.ConsultarNormas(ct: ct)).Exito);
        }
        using (SesionActual.Establecer(auditorId, "auditor.ola2", auditorSes, ["AUDITOR"]))
        {
            Assert.True((await svcNormas.ConsultarNormas(ct: ct)).Exito);
        }
        using (SesionActual.Establecer(sinRolId, "sinrol.ola2", sinRolSes, []))
        {
            var rechazo = await svcNormas.ConsultarNormas(ct: ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.Error?.Codigo);
        }
    }

    [Fact]
    public async Task AutorizacionesExternasYRecaudacionListar_ExigenSesionYPermisosYBloqueanAuditorEnEscritura()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = CrearProveedorServicios();
        using var scope = sp.CreateScope();

        var (cajeroId, cajeroSes) = SembrarUsuario("1710020201", "cajero.aut", RolCajeroId);
        var (auditorId, auditorSes) = SembrarUsuario("1710020202", "auditor.aut", RolAuditorId);
        var (sinRolId, sinRolSes) = SembrarUsuario("1710020203", "sinrol.aut", rolId: null);

        var svcAut = scope.ServiceProvider.GetRequiredService<ServicioAutorizacionesExternas>();
        var svcRec = scope.ServiceProvider.GetRequiredService<ServicioRecaudacionCompuesta>();

        var cmdAut = new RegistrarAutorizacionExternaComando(Guid.CreateVersion7(), "ACTA-EXT-2026-01");
        using (SesionActual.Establecer(auditorId, "auditor.aut", auditorSes, ["AUDITOR"]))
        {
            var rechazoAud = await svcAut.Registrar(cmdAut, ct);
            Assert.True(rechazoAud.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoAud.Error.Codigo);
            Assert.True((await svcAut.Listar(ct: ct)).EsExito);
        }
        using (SesionActual.Establecer(sinRolId, "sinrol.aut", sinRolSes, []))
        {
            var rechazoSin = await svcAut.Registrar(cmdAut, ct);
            Assert.True(rechazoSin.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoSin.Error.Codigo);
            var rechazoLista = await svcAut.Listar(ct: ct);
            Assert.True(rechazoLista.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazoLista.Error.Codigo);
        }
        using (SesionActual.Establecer(cajeroId, "cajero.aut", cajeroSes, ["CAJERO"]))
        {
            Assert.True((await svcAut.Registrar(cmdAut, ct)).EsExito);
        }

        // Sin sesión -> E-SEG-SESION
        var sinSesion = await svcRec.ListarPoliticasActivas(ct);
        Assert.True(sinSesion.EsFallo);
        Assert.Equal("E-SEG-SESION", sinSesion.Error.Codigo);

        // Sin permisos -> E-SEG-PERMISO-DENEGADO
        using (SesionActual.Establecer(sinRolId, "sinrol.aut", sinRolSes, []))
        {
            var sinPerm = await svcRec.ListarPoliticasActivas(ct);
            Assert.True(sinPerm.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", sinPerm.Error.Codigo);
        }

        // CAJERO y AUDITOR -> éxito
        using (SesionActual.Establecer(cajeroId, "cajero.aut", cajeroSes, ["CAJERO"]))
        {
            Assert.True((await svcRec.ListarPoliticasActivas(ct)).EsExito);
        }
        using (SesionActual.Establecer(auditorId, "auditor.aut", auditorSes, ["AUDITOR"]))
        {
            Assert.True((await svcRec.ListarPoliticasActivas(ct)).EsExito);
        }
    }

    private ServiceProvider CrearProveedorServicios()
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var config = new ConfigurationManager();
        config["Datos:DirectorioArchivos"] = Path.Combine(CarpetaTemporal, "archivos");
        _ = RegistroServicios.Registrar(servicios, config);
        servicios.AddSingleton(CrearFabricaOperativaConSesionActual());
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(Instante));
        return servicios.BuildServiceProvider();
    }

    private (Guid UsuarioId, Guid SesionId) SembrarUsuario(string cedula, string login, string? rolId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Prueba', 'OlaDos', NULL,
                '1990-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-12-14T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @login, @hash, 'ACTIVO', 0, '2026-12-14'
            );
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-12-14T14:55:00.000Z', '127.0.0.1', 'Caja-Ola2', 'EXITO', @huella);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                login,
                hash = HashClave,
                sesionId = sesionId.ToString("D"),
                huella = Convert.ToHexStringLower(SHA256.HashData(sesionId.ToByteArray())),
            },
            tx);

        if (!string.IsNullOrWhiteSpace(rolId))
        {
            cn.Execute(
                "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);",
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);
        }

        tx.Commit();
        return (usuarioId, sesionId);
    }

    [Fact]
    public async Task NucleoFinanciero_RolPersonalizadoConPermisosEfectivos_SuperaAutorizacionYBloqueaAuditor()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = CrearProveedorServicios();
        using var scope = sp.CreateScope();

        var rolPersonalizadoId = Guid.CreateVersion7().ToString("D");
        var permisosCustom = new[]
        {
            "d8.corregir_asiento",
            "d9.conciliar_cuenta_bancaria",
            "d9.registrar_orden_de_ingreso",
            "d7.calificar_y_provisionar_cartera",
        };
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        using (var tx = cn.BeginTransaction(deferred: false))
        {
            cn.Execute(
                "INSERT INTO aud_rol (rol_id, nombre) VALUES (@rolId, 'OPERADOR_PERSONALIZADO_OLA2');",
                new { rolId = rolPersonalizadoId },
                tx);
            foreach (var permiso in permisosCustom)
            {
                cn.Execute(
                    "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                    new { rolId = rolPersonalizadoId, permiso },
                    tx);
            }

            tx.Commit();
        }

        var (customId, customSes) = SembrarUsuario("1710020111", "custom.ola2", rolPersonalizadoId);
        var (auditorId, auditorSes) = SembrarUsuario("1710020112", "auditor.t2.ola2", RolAuditorId);

        var svcCorregir = scope.ServiceProvider.GetRequiredService<ServicioCorregirAsiento>();
        var svcConciliar = scope.ServiceProvider.GetRequiredService<ServicioConciliarCuentaBancaria>();
        var svcOrdenIngreso = scope.ServiceProvider.GetRequiredService<ServicioRegistrarOrdenDeIngreso>();
        var svcCalificar = scope.ServiceProvider.GetRequiredService<ServicioCalificarYProvisionarCartera>();

        // 1. El rol personalizado (sin llamarse CONTADOR ni CAJERO) supera el control RBAC en cada servicio
        // (falla únicamente por validación de dominio/entidad inexistente, nunca por E-SEG-PERMISO*).
        using (SesionActual.Establecer(customId, "custom.ola2", customSes, ["OPERADOR_PERSONALIZADO_OLA2"]))
        {
            var rAsiento = await svcCorregir.CorregirAsiento(
                new CorregirAsientoComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "Ajuste"),
                ct);
            Assert.NotEqual("E-SEG-PERMISO-DENEGADO", rAsiento.Error?.Codigo);
            Assert.NotEqual("E-SEG-PERMISO", rAsiento.Error?.Codigo);

            var rConciliar = await svcConciliar.Conciliar(
                new ConciliarCuentaBancariaComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "2026-12", 0L),
                ct);
            Assert.NotEqual("E-SEG-PERMISO-DENEGADO", rConciliar.Error?.Codigo);
            Assert.NotEqual("E-SEG-PERMISO", rConciliar.Error?.Codigo);

            var rOrden = await svcOrdenIngreso.RegistrarOrdenIngreso(
                new RegistrarOrdenDeIngresoComando(
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    null,
                    "OTROS_INGRESOS",
                    "Ingreso prueba",
                    1000L),
                ct);
            Assert.NotEqual("E-SEG-PERMISO-DENEGADO", rOrden.Error?.Codigo);

            var rCalificar = await svcCalificar.CalificarCartera(
                new CalificarCarteraComando(Guid.CreateVersion7(), new DateOnly(2026, 12, 31)),
                ct);
            Assert.NotEqual("E-SEG-PERMISO-DENEGADO", rCalificar.Error?.Codigo);
            Assert.NotEqual("E-SEG-PERMISO", rCalificar.Error?.Codigo);
        }

        // 2. AUDITOR queda bloqueado por solo lectura en los mismos servicios de escritura.
        using (SesionActual.Establecer(auditorId, "auditor.t2.ola2", auditorSes, ["AUDITOR"]))
        {
            var rAsiento = await svcCorregir.CorregirAsiento(
                new CorregirAsientoComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "Ajuste"),
                ct);
            Assert.True(rAsiento.EsFallo);
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", rAsiento.Error!.Codigo);

            var rConciliar = await svcConciliar.Conciliar(
                new ConciliarCuentaBancariaComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "2026-12", 0L),
                ct);
            Assert.True(rConciliar.EsFallo);
            Assert.Equal("E-SEG-AUDITOR-SOLO-LECTURA", rConciliar.Error!.Codigo);
        }
    }

    [Fact]
    public async Task CapacidadesInstitucionales_DeshabilitadasEnCfgCapacidad_BloqueanModulosConfigurablesYFiltranPla()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = CrearProveedorServicios();
        using var scope = sp.CreateScope();

        var evaluador = scope.ServiceProvider.GetRequiredService<EvaluadorCapacidadInstitucional>();
        var svcAportaciones = scope.ServiceProvider.GetRequiredService<ServicioAportacionesPatrimoniales>();
        var svcFondos = scope.ServiceProvider.GetRequiredService<ServicioFondosInstitucionales>();
        var svcCobranza = scope.ServiceProvider.GetRequiredService<ServicioGestionarCobranza>();
        var svcInversion = scope.ServiceProvider.GetRequiredService<ServicioRegistrarInversion>();
        var svcAlertas = scope.ServiceProvider.GetRequiredService<ServicioAnalizarAlerta>();

        // 1. EvaluadorCapacidadInstitucional mapea PREVENCION_LAVADO (d11.*).
        Assert.True((await evaluador.ExigirPermisoHabilitadoPorCapacidad("d11.analizar_alerta", ct: ct)).EsExito);

        // 2. Deshabilitar capacidades configurables en cfg_capacidad_institucion.
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        using (var tx = cn.BeginTransaction(deferred: false))
        {
            cn.Execute(
                """
                UPDATE cfg_capacidad_institucion
                SET estado = 'DESHABILITADA'
                WHERE capacidad_id IN (
                    SELECT capacidad_id FROM cfg_capacidad
                    WHERE codigo IN ('APORTACIONES', 'FONDOS_INSTITUCIONALES', 'GARANTIAS', 'INVERSIONES', 'COBRANZA', 'PREVENCION_LAVADO')
                );
                """,
                transaction: tx);
            tx.Commit();
        }

        // 3. Evaluador bloquea permiso d11.analizar_alerta tras deshabilitar PREVENCION_LAVADO.
        var capPla = await evaluador.ExigirPermisoHabilitadoPorCapacidad("d11.analizar_alerta", ct: ct);
        Assert.True(capPla.EsFallo);
        Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", capPla.Error.Codigo);

        // 4. Servicios configurables rechazan con E-INS-CAPACIDAD-DESHABILITADA.
        var (contadorId, contadorSes) = SembrarUsuario("1710020121", "contador.cap.ola2", RolContadorId);
        using (SesionActual.Establecer(contadorId, "contador.cap.ola2", contadorSes, ["CONTADOR"]))
        {
            var rApo = await svcAportaciones.DefinirProducto(
                new DefinirProductoAportacionComando(Guid.CreateVersion7(), "APO-T4", "Aportación T4", 1000L),
                ct);
            Assert.True(rApo.EsFallo);
            Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rApo.Error.Codigo);

            var rFon = await svcFondos.CrearFondo(
                new CrearFondoInstitucionalComando(Guid.CreateVersion7(), "FON-T4", "Fondo T4", "CONTRIBUCION_SOCIO", 500L, "MENSUAL"),
                ct);
            Assert.True(rFon.EsFallo);
            Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rFon.Error.Codigo);

            var rCob = await svcCobranza.ConsultarMora(new ConsultarMoraConsulta(), ct);
            Assert.True(rCob.EsFallo);
            Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rCob.Error!.Codigo);

            var rInv = await svcInversion.RegistrarInversion(
                new RegistrarInversionComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "PLAZO_FIJO", 100_000L, 50_000L, PlazoDias: 90),
                ct);
            Assert.True(rInv.EsFallo);
            Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rInv.Error!.Codigo);

            var rPla = await svcAlertas.RevisarAlerta(
                new RevisarAlertaComando(Guid.CreateVersion7(), Guid.CreateVersion7(), "Revisión T4"),
                ct);
            Assert.True(rPla.EsFallo);
            Assert.Equal("E-INS-CAPACIDAD-DESHABILITADA", rPla.Error.Codigo);
        }
    }

    [Fact]
    public async Task T5_DobleFirmaExpirada_PortabilidadNoAtendida_YEventoOperacionRevertido()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = CrearProveedorServicios();
        using var scope = sp.CreateScope();

        // 1. SolicitudAprobacion.ValidarParaEjecucion rechaza expiración (> 24h) con E-AUD-EXPIRADA.
        var solicitanteId = Guid.CreateVersion7();
        var aprobadorId = Guid.CreateVersion7();
        var aprobadaExpirada = new SolicitudAprobacion(
            Guid.CreateVersion7(),
            solicitanteId,
            aprobadorId,
            "APROBADA",
            Instante.AddHours(-30),
            Instante.AddHours(-25),
            Guid.CreateVersion7(),
            null);
        var validacionExpirada = aprobadaExpirada.ValidarParaEjecucion(Instante, TimeSpan.FromHours(24));
        Assert.True(validacionExpirada.EsFallo);
        Assert.Equal("E-AUD-EXPIRADA", validacionExpirada.Error.Codigo);

        // 2. ServicioAprobarOperacionConDobleFirma rechaza aprobar una solicitud pendiente expirada (>24h).
        string rolSupervisorId;
        using (var cnRol = AbrirConexion())
        {
            rolSupervisorId = cnRol.ExecuteScalar<string>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;")!;
        }

        var (cajeroId, cajeroSes) = SembrarUsuario("1710020131", "cajero.t5.ola2", RolCajeroId);
        var (supId, supSes) = SembrarUsuario("1710020132", "sup.t5.ola2", rolSupervisorId);
        var intencionId = Guid.CreateVersion7();
        var solicitudExpId = Guid.CreateVersion7();
        SesionDePrueba = cajeroSes;
        using (var cn = AbrirConexion())
        using (var tx = cn.BeginTransaction(deferred: false))
        {
            cn.Execute(
                """
                INSERT INTO aud_intencion_financiera (
                    intencion_financiera_id, version, tipo_operacion, monto_centavos, fecha_operativa,
                    solicitante_id, payload_canonico_json, huella_intencion, creada_en
                ) VALUES (
                    @intencionId, 1, 'D2.RevertirTransaccion', 1000, '2026-12-13',
                    @solicitanteId, '{}', @huella, @fecha
                );
                INSERT INTO aud_solicitud_aprobacion (
                    solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, aprobador_id,
                    estado, fecha_solicitud, fecha_resolucion, intencion_financiera_id
                ) VALUES (
                    @solicitudId, 'D2.RevertirTransaccion', 'tes_transaccion', @registroId, @solicitanteId, NULL,
                    'PENDIENTE', @fecha, NULL, @intencionId
                );
                """,
                new
                {
                    intencionId = intencionId.ToString("D"),
                    registroId = Guid.CreateVersion7().ToString("D"),
                    solicitudId = solicitudExpId.ToString("D"),
                    solicitanteId = cajeroId.ToString("D"),
                    huella = new string('a', 64),
                    fecha = Instante.AddHours(-30).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture),
                },
                tx);
            tx.Commit();
        }

        var svcAprob = scope.ServiceProvider.GetRequiredService<ServicioAprobarOperacionConDobleFirma>();
        using (SesionActual.Establecer(supId, "sup.t5.ola2", supSes, ["SUPERVISOR"]))
        {
            var resExp = await svcAprob.Resolver(
                new ResolverSolicitudComando(Guid.CreateVersion7(), solicitudExpId, true, null),
                ct);
            Assert.True(resExp.EsFallo);
            Assert.Equal("E-AUD-EXPIRADA", resExp.Error.Codigo);
        }

        // 3. SolicitudDerechoDatos.ValidarPortabilidad exige estado ATENDIDA.
        var solPendiente = SolicitudDerechoDatos.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DerechoTitular.Portabilidad,
            Instante,
            DateOnly.FromDateTime(Instante.UtcDateTime.AddDays(15)),
            respondidaUtc: null,
            resultado: null);
        var resNoAtendida = solPendiente.ValidarPortabilidad(true, true, false);
        Assert.True(resNoAtendida.EsFallo);
        Assert.Equal("E-AUD-PORTABILIDAD-NO-ATENDIDA", resNoAtendida.Error.Codigo);

        // 4. UnidadDeTrabajo registra resultado REVERTIDO en aud_evento_operacion para operaciones de reverso.
        var uow = scope.ServiceProvider.GetRequiredService<SICAFIN.Aplicacion.Puertos.IUnidadDeTrabajo>();
        var cmdRevId = Guid.CreateVersion7();
        using (SesionActual.Establecer(supId, "sup.t5.ola2", supSes, ["CONTADOR"]))
        {
            await using var txUow = await uow.Iniciar(ct);
            var conf = await txUow.Confirmar(
                cmdRevId,
                "D2.RevertirTransaccion",
                "tes_transaccion",
                Guid.CreateVersion7().ToString("D"),
                "ok",
                ct);
            Assert.True(conf.EsExito);
        }

        using (var cnCheck = AbrirConexion())
        {
            var resultadoEvento = cnCheck.ExecuteScalar<string>(
                "SELECT resultado FROM aud_evento_operacion WHERE comando_id = @id;",
                new { id = cmdRevId.ToString("D") });
            Assert.Equal("REVERTIDO", resultadoEvento);
        }
    }
}
