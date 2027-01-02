using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Reportes;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Repositorios.Supervision;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Modulos.Regulacion;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "Integracion")]
public sealed class RemediacionOla1PersistenciaYSqlPruebas : BaseDePrueba
{
    private static readonly DateOnly FechaHoy = new(2026, 12, 14);
    private const string UsuarioSistemaId = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string GrupoActivoId = "a5059515-9d9b-5a35-8445-67e76b4581fa";

    public RemediacionOla1PersistenciaYSqlPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    public async Task ServicioMantenerManualDeCredito_NuevoArchivo_PersisteBytesEnAlmacenDigital()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var gobSesionId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();

        var rolId = cn.ExecuteScalar<string>("SELECT rol_id FROM aud_rol WHERE nombre = @nombre;", new { nombre = ServicioMantenerManualDeCredito.RolPermitido });

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
            VALUES (@fId, '2026-12-14', 'ABIERTA', '2026-12-14T08:00:00.000Z', @sys);
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pId, 'N', 'C', '1750000101', 'Rep', 'Manual',
                '1985-01-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'FINANZAS', 200000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@uId, @pId, 'rep.manual.bytes', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (@uId, @rolId, '2026-01-01', @sys);
            INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sId, @uId, '2026-12-14T08:00:00.000Z', '127.0.0.1', 'Test', 'EXITO', @huella);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (@orgId, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@gsId, @orgId, 'ORDINARIA', 'PRESENCIAL', '2026-12-14T09:00:00.000Z', 3, 3, 1, 1);
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto)
            VALUES (@resId, @gsId, 'RES-MAN-BYTES', 'CREDITO', 'Manual con bytes reales en disco', 3, 0, 0, 0);
            """,
            new
            {
                fId = Guid.CreateVersion7(),
                sys = UsuarioSistemaId,
                pId = personaId,
                uId = usuarioId,
                sId = sesionId,
                rolId,
                permiso = ServicioMantenerManualDeCredito.PermisoMantenerManualDeCredito,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                orgId = organoId,
                gsId = gobSesionId,
                resId = resolucionId,
            });

        var carpetaArchivos = Path.Combine(CarpetaTemporal, "archivos_manual");
        var contenido = Encoding.UTF8.GetBytes("%PDF-1.7\nContenido binario real del manual de credito.\n%%EOF");
        var huella = Convert.ToHexStringLower(SHA256.HashData(contenido));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["AlmacenArchivos:Directorio"] = carpetaArchivos,
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, config);
        servicios.AddSingleton(CrearFabricaOperativaConSesionActual());
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, config);
        new ModuloNormasYParametros().RegistrarServicios(servicios, config);

        using var proveedor = servicios.BuildServiceProvider();
        using var sesion = SesionActual.Establecer(usuarioId, "rep.manual.bytes", sesionId, [ServicioMantenerManualDeCredito.RolPermitido]);
        using var scope = proveedor.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioMantenerManualDeCredito>();
        var almacen = scope.ServiceProvider.GetRequiredService<IAlmacenArchivoDigital>();

        var res = await servicio.VersionarManual(
            new VersionarManualCreditoComando(
                Guid.CreateVersion7(),
                resolucionId,
                VigenteDesde: FechaHoy,
                NivelesAprobacion: [new NivelAprobacionEntrada(0, 500_000, "BAJO", organoId, 2)],
                NuevoArchivo: new ArchivoManualEntrada("manual_v1.pdf", "INTERNA", contenido, huella)),
            ct);

        Assert.True(res.Exito, res.Error?.Mensaje);
        Assert.NotNull(res.Datos?.ArchivoId);
        var bytesEnDisco = await almacen.Leer(res.Datos!.ArchivoId!.Value, ct);
        Assert.Equal(contenido, bytesEnDisco);
    }

    [Fact]
    public async Task RespaldoBase_ConArchivosDigitales_EmpaquetaYRestauraBinariosEnOtraPc()
    {
        var ct = TestContext.Current.CancellationToken;
        var clave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var dirOrigen = Path.Combine(CarpetaTemporal, "pc-origen");
        Directory.CreateDirectory(dirOrigen);
        var rutaDbOrigen = Path.Combine(dirOrigen, "caja.db");
        FabricaConexiones.CrearBaseCifradaParaPruebas(rutaDbOrigen, clave);

        var fabricaOrigen = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaDbOrigen, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            static () => Guid.Parse("01920000-0000-7000-8000-000000000001"));
        Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);

        var dirArchivosOrigen = Path.Combine(dirOrigen, "archivos_digitales");
        var almacenOrigen = new AlmacenArchivoDigitalLocal(dirArchivosOrigen);
        var archivoId = Guid.CreateVersion7();
        var contenido = Encoding.UTF8.GetBytes("Respaldo binario del pagares/expediente S2.");
        await almacenOrigen.Guardar(archivoId, contenido, ct);

        var rutaBackup = Path.Combine(CarpetaTemporal, "externo", "respaldo.db");
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 18, 0, 0, TimeSpan.Zero));
        var copia = await new RespaldoBase(fabricaOrigen, reloj).GenerarCopia(rutaBackup, ct);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : null);
        Assert.True(File.Exists($"{rutaBackup}.archivos.zip"), "Debe generar el paquete compañero de archivos_digitales.");

        var verif = await new RespaldoBase(fabricaOrigen, reloj).VerificarCopia(rutaBackup, copia.Valor.HuellaSha256, ct);
        Assert.True(verif.EsExito, verif.EsFallo ? verif.Error.Mensaje : null);

        var dirDestino = Path.Combine(CarpetaTemporal, "pc-destino");
        Directory.CreateDirectory(dirDestino);
        var rutaDbDestino = Path.Combine(dirDestino, "caja.db");
        var fabricaDestino = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaDbDestino, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            static () => Guid.Parse("01920000-0000-7000-8000-000000000001"));

        var restaura = await new RespaldoBase(fabricaDestino, reloj)
            .Restaurar(rutaBackup, copia.Valor.HuellaSha256, ct);
        Assert.True(restaura.EsExito, restaura.EsFallo ? restaura.Error.Mensaje : null);

        var almacenDestino = new AlmacenArchivoDigitalLocal(Path.Combine(dirDestino, "archivos_digitales"));
        var restaurado = await almacenDestino.Leer(archivoId, ct);
        Assert.Equal(contenido, restaurado);
    }

    [Fact]
    public async Task ReversoOperacionRepositorio_RegistrarIntencionYSolicitudAprobacion_PersisteConColumnasReales()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();
        var txOrigId = Guid.CreateVersion7();
        var tipoId = cn.ExecuteScalar<string>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO' LIMIT 1;");
        var periodoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var hashAsiento = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("asiento-s2")));

        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por)
            VALUES (@fId, '2026-12-14', 'ABIERTA', '2026-12-14T08:00:00.000Z', @sys);
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@perId, @ejId, 12, 'ABIERTO');
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pId, 'N', 'C', '1750000102', 'Sup', 'Reverso',
                '1984-01-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@uId, @pId, 'sup.rev.s2', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sId, @uId, '2026-12-14T08:00:00.000Z', '127.0.0.1', 'Test', 'EXITO', @huella);
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170150', '1701', 'Quito', 'URBANA');
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                telefono, correo_electronico, regla_socio_garante
            ) VALUES (
                @instId, '1790001122099', 'Caja Rev S2', 'COMUNAL', 'SEPS-2026-02', '2026-01-01',
                'ACTIVA', 'REGULARIZADA', '2027-01-01', 0,
                '0999999998', 'rev@cajas2.ec', 'RECHAZAR_BAJA'
            );
            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@ofId, @instId, '170150', 'OF-001', 'Av Central 100', 1);
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@cajaId, @ofId, 'VENTANILLA', 1000000);
            INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
            VALUES (@turnoId, @cajaId, @uId, '2026-12-14', 10000, 10000, 'ABIERTO');
            """,
            new
            {
                fId = Guid.CreateVersion7(),
                sys = UsuarioSistemaId,
                ejId = ejercicioId,
                perId = periodoId,
                pId = personaId,
                uId = usuarioId,
                sId = sesionId,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                instId = Guid.CreateVersion7(),
                ofId = Guid.CreateVersion7(),
                cajaId,
                turnoId,
            });

        using (var sesionSys = SesionActual.Establecer(Guid.Parse(UsuarioSistemaId), "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]))
        {
            cn.Execute(
                """
                INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, total_debe, total_haber, estado, elaborado_por, hash_registro)
                VALUES (@aId, 'ASI-REV-S2-1', @perId, '2026-12-14', 'DIARIO', 'AUTOMATICO', 'Orig S2', 10000, 10000, 'BORRADOR', @sys, @hashA);
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
                VALUES (@d1, @aId, @ctaEf, 10000, 0), (@d2, @aId, '27b70578-b359-529a-ba71-b7841e92c041', 0, 10000);
                UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @aId;
                INSERT INTO tes_transaccion (transaccion_id, comprobante, tipo_id, turno_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro)
                VALUES (@txId, 'COMP-S2-01', @tipoId, @turnoId, '2026-12-14', '2026-12-14T14:00:00.000Z', 10000, 'V', @sys, @aId, @hashA);
                """,
                new
                {
                    aId = asientoId,
                    perId = periodoId,
                    sys = UsuarioSistemaId,
                    hashA = hashAsiento,
                    d1 = Guid.CreateVersion7(),
                    d2 = Guid.CreateVersion7(),
                    ctaEf = CuentaEfectivoId,
                    txId = txOrigId,
                    tipoId,
                    turnoId,
                });
        }

        using var sesionActor = SesionActual.Establecer(usuarioId, "sup.rev.s2", sesionId, ["SUPERVISOR"]);
        var uow = new UnidadDeTrabajo(CrearFabricaOperativaConSesionActual(), new TraductorErrores(), TimeProvider.System);
        var repo = new ReversoOperacionRepositorio();

        var intencionId = Guid.CreateVersion7();
        var solicitudId = Guid.CreateVersion7();
        var huellaIntencion = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("intencion-s2")));
        var cargaJson = JsonSerializer.Serialize(new { TransaccionOriginalId = txOrigId, Motivo = "Reverso test S2", TurnoId = turnoId });

        await using var tx = await uow.Iniciar(ct);
        await repo.RegistrarIntencionYSolicitudAprobacion(
            tx,
            intencionId,
            Guid.CreateVersion7().ToString("D"),
            "REVERTIR_TRANSACCION",
            cargaJson,
            huellaIntencion,
            solicitudId,
            usuarioId,
            new DateTimeOffset(2026, 12, 14, 15, 0, 0, TimeSpan.Zero),
            ct);
        await tx.Confirmar(ct);

        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_solicitud_aprobacion WHERE solicitud_aprobacion_id = @sId AND intencion_financiera_id = @iId AND registro_id = @rId AND estado = 'PENDIENTE';",
            new { sId = solicitudId, iId = intencionId, rId = txOrigId }));
    }

    [Fact]
    public async Task SocioYBloqueoYIncidenteRepositorios_ManejanNullablesYColumnasV17Correctamente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var vinculoId = Guid.CreateVersion7();
        var solArchivoId = Guid.CreateVersion7();
        var evArchivoId = Guid.CreateVersion7();
        var bajaArchivoId = Guid.CreateVersion7();
        var oficioArchivoId = Guid.CreateVersion7();
        var politicaId = "01920000-0000-7000-8000-0000000000b1";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("doc-s2")));
        var cuentaId = Guid.CreateVersion7();
        var versionProdId = Guid.CreateVersion7();
        var productoId = Guid.CreateVersion7();
        var autorizacionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                telefono, correo_electronico, regla_socio_garante
            ) VALUES (
                @instId, '1790001122001', 'Caja S2', 'COMUNAL', 'SEPS-2026-01', '2026-01-01',
                'ACTIVA', 'REGULARIZADA', '2027-01-01', 0,
                '0999999999', 'contacto@cajas2.ec', 'RECHAZAR_BAJA'
            );
            INSERT INTO reg_vinculo_comun (vinculo_id, institucion_id, tipo, entidad_referencia, documento_legal, vigente_desde)
            VALUES (@vincId, @instId, 'GEOGRAFICO', 'Parroquia S2', 'Resolucion 01', '2026-01-01');
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pId, 'N', 'C', '1750000103', 'Socio', 'Nullable',
                '1990-02-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@uId, @pId, 'oper.s2.null', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sId, @uId, '2026-12-14T08:00:00.000Z', '127.0.0.1', 'Test', 'EXITO', @huella);
            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_en, registrado_por, politica_retencion_id)
            VALUES (@solArc, 'sol.pdf', 'FORMULARIO', 'INTERNA', @hash, 128, '2026-12-14T08:00:00.000Z', @sys, @polId),
                   (@evArc, 'ev.pdf', 'EVIDENCIA', 'INTERNA', @hash, 128, '2026-12-14T08:00:00.000Z', @sys, @polId),
                   (@bajaArc, 'baja.pdf', 'CONTRATO', 'INTERNA', @hash, 128, '2026-12-14T08:00:00.000Z', @sys, @polId),
                   (@ofArc, 'oficio.pdf', 'EVIDENCIA', 'INTERNA', @hash, 128, '2026-12-14T08:00:00.000Z', @sys, @polId);
            INSERT INTO aut_referencia_autorizacion (autorizacion_id, referencia, fecha_autorizacion, emitida_por, registrado_por, registrado_en)
            VALUES (@autId, 'ACTA-01', '2026-12-14', 'Directiva Externa', @sys, '2026-12-14T08:00:00.000Z');
            """,
            new
            {
                instId = institucionId,
                vincId = vinculoId,
                pId = personaId,
                uId = usuarioId,
                sId = sesionId,
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                solArc = solArchivoId,
                evArc = evArchivoId,
                bajaArc = bajaArchivoId,
                ofArc = oficioArchivoId,
                hash,
                sys = UsuarioSistemaId,
                polId = politicaId,
                autId = autorizacionId,
            });

        var solicitudArc = ArchivoDigital.Reconstruir(solArchivoId, "sol.pdf", TipoDocumental.Formulario, ClasificacionArchivo.Interna, hash, 128L, new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero), Guid.Parse(UsuarioSistemaId), Guid.Parse(politicaId), null);
        var evidenciaArc = ArchivoDigital.Reconstruir(evArchivoId, "ev.pdf", TipoDocumental.Evidencia, ClasificacionArchivo.Interna, hash, 128L, new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero), Guid.Parse(UsuarioSistemaId), Guid.Parse(politicaId), null);
        var persona = Persona.Reconstruir(personaId, "N", "C", "1750000103", "Socio", "Nullable", null);

        var admision = Socio.Admitir(
            socioId,
            persona,
            "SOC-009999",
            FechaHoy,
            FechaHoy,
            FechaHoy.AddMonths(12),
            Institucion.ParsearTipoEntidad("COMUNAL").Valor,
            VinculoComun.Reconstruir(vinculoId, institucionId, TipoVinculoComun.Geografico, "Parroquia S2", "Resolucion 01", new DateOnly(2026, 1, 1), null),
            solicitudArc,
            evidenciaArc,
            "Nombramiento laboral",
            certificadoPorDignatarioId: null,
            resolucionId: null,
            esFundador: false,
            autorizacionExternaId: autorizacionId,
            certificadoPorUsuarioId: usuarioId);
        Assert.True(admision.EsExito, admision.EsFallo ? admision.Error.Mensaje : null);

        using var sesionActor = SesionActual.Establecer(usuarioId, "oper.s2.null", sesionId, ["ADMINISTRADOR_SISTEMA"]);
        var uow = new UnidadDeTrabajo(CrearFabricaOperativaConSesionActual(), new TraductorErrores(), TimeProvider.System);

        var socioRepo = new SocioRepositorio();
        var bloqueoRepo = new BloqueoAhorroRepositorio();
        var incidenteRepo = new IncidenteSeguridadRepositorio();

        var bloqueoId = Guid.CreateVersion7();
        var incidenteId = Guid.CreateVersion7();

        await using (var tx = await uow.Iniciar(ct))
        {
            await socioRepo.Insertar(tx, admision.Valor, ct);

            tx.Conexion.Execute(
                """
                INSERT INTO aho_cuenta_ahorro (
                    cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
                    fecha_apertura, saldo_contable, saldo_bloqueado, estado
                ) VALUES (
                    @cId, @sId, 'AHO-S2-001', 'V', 'DA',
                    '2026-12-14', 50000, 10000, 'ACTIVA'
                );
                """,
                new { cId = cuentaId, sId = socioId },
                tx.Transaccion);

            var bloqueo = BloqueoAhorro.CrearOrdenJudicial(
                bloqueoId,
                cuentaId,
                Dinero.DeCentavos(10_000),
                FechaHoy,
                "OF-S2-001",
                "Juzgado S2",
                new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero),
                oficioArchivoId);
            Assert.True(bloqueo.EsExito);
            await bloqueoRepo.Insertar(tx, bloqueo.Valor, ct);

            var inc = IncidenteSeguridad.Registrar(
                incidenteId,
                new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero),
                TipoIncidenteSeguridad.AccesoIndebido,
                afectaDatosPersonales: false,
                titularesAfectados: 0,
                medidas: "Bloqueo temporal").Valor;
            await incidenteRepo.Insertar(tx, inc, null, ct);
            inc.CerrarConMedidasCorrectivas("Rotación completa de llaves");
            await incidenteRepo.ActualizarGestion(tx, inc, null, ct);

            await tx.Confirmar(ct);
        }

        await using var txLectura = await uow.Iniciar(ct);
        var socioLeido = await socioRepo.ObtenerPorId(txLectura, socioId, ct);
        Assert.NotNull(socioLeido);
        Assert.Null(socioLeido!.VerificacionVinculos[0].CertificadoPor);
        Assert.Equal(usuarioId, socioLeido.VerificacionVinculos[0].CertificadoPorUsuarioId);
        Assert.Equal(solArchivoId, socioLeido.VerificacionVinculos[0].SolicitudArchivoId);
        Assert.Equal(solArchivoId, socioLeido.HistorialEstados[0].ArchivoRespaldoId);
        Assert.Equal(solArchivoId.ToString("D"), cn.ExecuteScalar<string?>("SELECT solicitud_archivo_id FROM per_verificacion_vinculo WHERE socio_id = @sId;", new { sId = socioId }));
        Assert.Equal(solArchivoId.ToString("D"), cn.ExecuteScalar<string?>("SELECT archivo_id FROM per_socio_estado_hist WHERE socio_id = @sId;", new { sId = socioId }));

        var incLeido = await incidenteRepo.ObtenerPorId(txLectura, incidenteId, ct);
        Assert.NotNull(incLeido);
        Assert.True(incLeido!.Cerrado);
        Assert.Equal("Rotación completa de llaves", incLeido.MedidasCorrectivas);

        var bloqueoLeido = await bloqueoRepo.ObtenerPorId(txLectura, bloqueoId, ct);
        Assert.NotNull(bloqueoLeido);
        Assert.Equal("OF-S2-001", bloqueoLeido!.OrdenNumero);
        Assert.Equal(oficioArchivoId, bloqueoLeido.ArchivoId);
        await txLectura.Deshacer(ct);
    }

    [Fact]
    public async Task CierreYReportesRepositorios_AgrupanMultiplesCuentasYAplicanSignoContraCuenta()
    {
        var ct = TestContext.Current.CancellationToken;
        using var cn = AbrirConexion();

        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var ctaPadreId = Guid.CreateVersion7();
        var ctaHijaDeudoraId = Guid.CreateVersion7();
        var ctaContraId = Guid.CreateVersion7();
        var asientoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pId, 'N', 'C', '1750000104', 'Socio', 'BaseCierre',
                '1991-03-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'COMERCIO', 180000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@sId, @pId, 'SOC-009998', '2026-01-01', 'ACTIVO', 0);
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito,
                fecha_apertura, saldo_contable, saldo_bloqueado, saldo_promedio_mes, estado
            ) VALUES (
                @c1, @sId, 'AHO-M-1', 'V', 'DA',
                '2026-01-05', 30000, 0, 30000, 'ACTIVA'
            );
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@perId, @ejId, 11, 'ABIERTO');
            INSERT INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
            VALUES (@ctaPadre, '19', 'Grupo Cartera S2', 2, @grupoActivo, 'D', 0, 1, 0, '2023-01-01'),
                   (@ctaDeud, '1905', 'Cartera Bruta S2', 3, @ctaPadre, 'D', 1, 1, 0, '2023-01-01'),
                   (@ctaContra, '1999', 'Provisión Cartera S2', 3, @ctaPadre, 'A', 1, 1, 0, '2023-01-01');
            """,
            new
            {
                pId = personaId,
                sId = socioId,
                c1 = Guid.CreateVersion7(),
                ejId = ejercicioId,
                perId = periodoId,
                ctaPadre = ctaPadreId,
                grupoActivo = GrupoActivoId,
                ctaDeud = ctaHijaDeudoraId,
                ctaContra = ctaContraId,
            });

        using (var sesionSys = SesionActual.Establecer(Guid.Parse(UsuarioSistemaId), "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]))
        {
            var hashA = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("asiento-contra-s2")));
            cn.Execute(
                """
                INSERT INTO con_asiento_contable (asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, total_debe, total_haber, estado, elaborado_por, hash_registro)
                VALUES (@aId, 'ASI-CONTRA-S2', @perId, '2026-11-20', 'DIARIO', 'AUTOMATICO', 'Saldo neto con contra cuenta', 100000, 100000, 'BORRADOR', @sys, @hashA);
                INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
                VALUES (@d1, @aId, @ctaDeud, 100000, 0),
                       (@d2, @aId, @ctaContra, 0, 15000),
                       (@d3, @aId, '27b70578-b359-529a-ba71-b7841e92c041', 0, 85000);
                UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @sys WHERE asiento_id = @aId;
                """,
                new
                {
                    aId = asientoId,
                    perId = periodoId,
                    sys = UsuarioSistemaId,
                    hashA,
                    d1 = Guid.CreateVersion7(),
                    d2 = Guid.CreateVersion7(),
                    d3 = Guid.CreateVersion7(),
                    ctaDeud = ctaHijaDeudoraId,
                    ctaContra = ctaContraId,
                });
        }

        using var sesion = SesionActual.Establecer(Guid.Parse(UsuarioSistemaId), "sistema", SesionActual.SesionTecnicaSistemaId, ["SISTEMA"]);
        var uow = new UnidadDeTrabajo(CrearFabricaOperativaConSesionActual(), new TraductorErrores(), TimeProvider.System);
        var cierreRepo = new CierreEjercicioRepositorio();
        var reportesRepo = new ReportesEIndicadoresRepositorio();

        await using var tx = await uow.Iniciar(ct);
        var bases = await cierreRepo.CalcularBasesSocios(tx, ejercicioId, 2026, BaseRepartoExcedente.AhorroPromedio, ct);
        var baseSocio = Assert.Single(bases, b => b.SocioId == socioId);
        Assert.Equal(30_000L, baseSocio.BaseSocio.Centavos);

        var saldoNetoPadre = await reportesRepo.ObtenerSaldoContableCuentaEnPeriodo(tx, periodoId, ctaPadreId, ct);
        Assert.Equal(85_000L, saldoNetoPadre);
        await tx.Deshacer(ct);
    }
}
