using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Regulacion;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Comun;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-85")]
public sealed class VerificarLimitesPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    private static readonly Guid CuentaEfectivo = Guid.Parse("e8cbb0d6-5969-5ede-9fee-e2cac0bee255"); // 110105 movimiento=1
    private static readonly Guid CuentaAhorro = Guid.Parse("27b70578-b359-529a-ba71-b7841e92c041");   // 210135 movimiento=1
    private static readonly Guid TipoCapitalizacion = Guid.Parse("3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32"); // CAPITALIZACION afecta_efectivo=0
    private static readonly Guid SenalRechazoTopeResuId = Guid.Parse("3e6b0757-3cdf-510b-ba37-6aa3b94b1f0a");

    private (VerificarLimites Servicio, UnidadDeTrabajo Unidad, FabricaConexiones Fabrica, List<string> LogsMotor) CrearServicio(TimeProvider? reloj = null)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var logsMotor = new List<string>();
        var relojReal = reloj ?? new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
        var traductor = new TraductorErrores((c, m, d) => logsMotor.Add($"{c} ({m}): {d}"));
        var unidad = new UnidadDeTrabajo(fabrica, traductor, relojReal);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        var repositorio = new LimitesNormativosRepositorio();
        var servicio = new VerificarLimites(unidad, parametros, repositorio, traductor);

        return (servicio, unidad, fabrica, logsMotor);
    }

    private EscenarioPlaSembrado SembrarEscenarioPla(
        bool incluirOficialVigente = true,
        bool incluirOficialSeparado = false,
        bool incluirOficina = false,
        bool incluirContabilidad = false)
    {
        var personaUsuarioId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionUsuarioId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();
        var oficialSeparadoId = Guid.CreateVersion7();
        var productoAhorroId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();

        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            var ahoraUtc = "2026-11-26T08:00:00.000Z";

            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaUsuarioId, 'N', 'C', @cedulaUsuario, 'Ana', 'Operadora',
                    '1991-03-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 90000, 0, @ahoraUtc
                ), (
                    @personaSocioId, 'N', 'C', @cedulaSocio, 'Luis', 'Socio',
                    '1988-07-15', 'M', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                    'AGRICULTOR', 'AGRICULTURA', 60000, 0, @ahoraUtc
                );

                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaUsuarioId, @nombreUsuario,
                    '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );

                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesionUsuarioId, @usuarioId, @ahoraUtc, '127.0.0.1', 'Ventanilla-1', 'EXITO', @huellaToken);

                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaSocioId, @numeroSocio, '2024-01-15', 'ACTIVO', 0);

                INSERT INTO pla_contraparte (
                    contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                    frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
                ) VALUES (
                    @contraparteSocioId, @personaSocioId, 'SOCIO', 'BAJO',
                    12, '2026-11-01', '2024-01-15', NULL
                );

                INSERT INTO cmp_producto_financiero (
                    producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde
                ) VALUES (
                    @productoAhorroId, 'AHORRO', @codigoProducto, 'Ahorro a la vista', 'EN_EVALUACION', 0, '2026-01-01'
                );
                INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
                VALUES(@productoAhorroId,@productoAhorroId,'Riesgo','BAJO','Control','2025-01-01');
                UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@productoAhorroId WHERE producto_id=@productoAhorroId;

                INSERT INTO aho_version_producto (
                    version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo
                ) VALUES (
                    @versionProductoId, @productoAhorroId, 'LIBRE', 1, 1, 0
                );

                INSERT INTO aho_cuenta_ahorro (
                    cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                    saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
                ) VALUES (
                    @cuentaAhorroId, @socioId, @numeroCuenta, 'V', 'DA', '2026-01-15',
                    0, 0, 0, 0, 'ACTIVA'
                );

                INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuentaAhorroId, @versionProductoId);
                """,
                new
                {
                    personaUsuarioId = personaUsuarioId.ToString("D"),
                    cedulaUsuario = "1710000001",
                    usuarioId = usuarioId.ToString("D"),
                    nombreUsuario = "op_" + usuarioId.ToString("N")[^12..],
                    sesionUsuarioId = sesionUsuarioId.ToString("D"),
                    huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                    personaSocioId = personaSocioId.ToString("D"),
                    cedulaSocio = "1710000002",
                    socioId = socioId.ToString("D"),
                    numeroSocio = "SOC-" + socioId.ToString("N")[^12..],
                    contraparteSocioId = contraparteSocioId.ToString("D"),
                    productoAhorroId = productoAhorroId.ToString("D"),
                    codigoProducto = "AHO-" + productoAhorroId.ToString("N")[^12..],
                    versionProductoId = versionProductoId.ToString("D"),
                    cuentaAhorroId = cuentaAhorroId.ToString("D"),
                    numeroCuenta = "CTA-" + cuentaAhorroId.ToString("N")[^12..],
                    ahoraUtc,
                },
                tx);

            if (incluirOficialVigente || incluirOficialSeparado)
            {
                cn.Execute(
                    """
                    INSERT INTO per_persona (
                        persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                        fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                        actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                    ) VALUES (
                        @personaOficialId, 'N', 'C', @cedulaOficial, 'Carlos', 'Cumplimiento',
                        '1984-05-20', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                        'EMPLEADO', 'FINANZAS', 150000, 0, @ahoraUtc
                    );

                    INSERT INTO pla_contraparte (
                        contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                        frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
                    ) VALUES (
                        @contraparteOficialId, @personaOficialId, 'EMPLEADO', 'BAJO',
                        12, '2026-11-01', '2025-01-01', NULL
                    );

                    INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
                    VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');

                    INSERT INTO gob_sesion (
                        sesion_id, organo_id, clase, modalidad, inicio, fin,
                        socios_habilitados, presentes, quorum, convocatoria_numero
                    ) VALUES (
                        @sesionOrganoId, @organoId, 'ORDINARIA', 'PRESENCIAL',
                        '2026-01-10T15:00:00.000Z', '2026-01-10T17:00:00.000Z',
                        20, 16, 1, 1
                    );

                    INSERT INTO gob_resolucion_organo (
                        resolucion_id, sesion_id, numero, materia, texto,
                        votos_favor, votos_contra, abstenciones, voto_secreto
                    ) VALUES (
                        @resolucionId, @sesionOrganoId, 'RES-OC-001', 'OTRA',
                        'Designacion de oficial de cumplimiento', 16, 0, 0, 0
                    );
                    """,
                    new
                    {
                        personaOficialId = personaOficialId.ToString("D"),
                        cedulaOficial = "1710000003",
                        contraparteOficialId = contraparteOficialId.ToString("D"),
                        organoId = organoId.ToString("D"),
                        sesionOrganoId = sesionOrganoId.ToString("D"),
                        resolucionId = resolucionId.ToString("D"),
                        ahoraUtc,
                    },
                    tx);

                if (incluirOficialSeparado)
                {
                    cn.Execute(
                        """
                        INSERT INTO pla_oficial_cumplimiento (
                            oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                            numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe,
                            horas_capacitacion_pla, fecha_verificacion_impedimentos, fecha_separacion
                        ) VALUES (
                            @oficialSeparadoId, @contraparteOficialId, 'INTERNO', 'TITULAR', @resolucionId,
                            'SEPS-OC-2025-001', '2025-02-01', '2027-02-01', 'UAFE-OC-001',
                            40, '2025-01-20', '2026-11-20'
                        );
                        """,
                        new
                        {
                            oficialSeparadoId = oficialSeparadoId.ToString("D"),
                            contraparteOficialId = contraparteOficialId.ToString("D"),
                            resolucionId = resolucionId.ToString("D"),
                        },
                        tx);
                }

                if (incluirOficialVigente)
                {
                    cn.Execute(
                        """
                        INSERT INTO pla_oficial_cumplimiento (
                            oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                            numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe,
                            horas_capacitacion_pla, fecha_verificacion_impedimentos, fecha_separacion
                        ) VALUES (
                            @oficialId, @contraparteOficialId, 'INTERNO', 'TITULAR', @resolucionId,
                            'SEPS-OC-2026-002', '2026-01-15', NULL, 'UAFE-OC-002',
                            48, '2026-01-14', NULL
                        );
                        """,
                        new
                        {
                            oficialId = oficialId.ToString("D"),
                            contraparteOficialId = contraparteOficialId.ToString("D"),
                            resolucionId = resolucionId.ToString("D"),
                        },
                        tx);
                }
            }

            if (incluirOficina)
            {
                cn.Execute(
                    """
                    INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                    INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                    INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Centro', 'URBANA');

                    INSERT INTO reg_institucion (
                        institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                        estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
                    ) VALUES (
                        @institucionId, '1790000000001', 'Caja Comunal Limites', 'COMUNAL', 'SEPS-PRB-001', '2023-01-01',
                        'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
                    );

                    INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                    VALUES (@oficinaId, @institucionId, '170101', 'OF-001', 'Calle Principal 123', 1);
                    """,
                    new
                    {
                        institucionId = institucionId.ToString("D"),
                        oficinaId = oficinaId.ToString("D"),
                    },
                    tx);
            }

            if (incluirContabilidad)
            {
                cn.Execute(
                    """
                    INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
                    VALUES (@ejercicioId, 2026, 'ABIERTO');

                    INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre)
                    VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO', NULL, NULL);
                    """,
                    new
                    {
                        ejercicioId = ejercicioId.ToString("D"),
                        periodoId = periodoId.ToString("D"),
                    },
                    tx);
            }

            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }

        return new EscenarioPlaSembrado(
            usuarioId,
            sesionUsuarioId,
            socioId,
            contraparteSocioId,
            incluirOficialVigente ? oficialId : null,
            incluirOficialSeparado ? oficialSeparadoId : null,
            cuentaAhorroId,
            versionProductoId,
            incluirContabilidad ? periodoId : null);
    }

    private (Guid SocioId, Guid CuentaAhorroId, Guid VersionProductoId) SembrarCuentaAdicional()
    {
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var productoAhorroId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();

        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaSocioId, 'N', 'C', @cedula, 'Maria', 'Socia',
                    '1990-02-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'COMERCIANTE', 'COMERCIO', 80000, 0, '2026-11-26T08:00:00.000Z'
                );

                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaSocioId, @numeroSocio, '2024-02-01', 'ACTIVO', 0);

                INSERT INTO cmp_producto_financiero (
                    producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde
                ) VALUES (
                    @productoAhorroId, 'AHORRO', @codigoProducto, 'Ahorro adicional', 'EN_EVALUACION', 0, '2026-01-01'
                );
                INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
                VALUES(@productoAhorroId,@productoAhorroId,'Riesgo','BAJO','Control','2025-01-01');
                UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@productoAhorroId WHERE producto_id=@productoAhorroId;

                INSERT INTO aho_version_producto (
                    version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo
                ) VALUES (
                    @versionProductoId, @productoAhorroId, 'LIBRE', 1, 1, 0
                );

                INSERT INTO aho_cuenta_ahorro (
                    cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                    saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
                ) VALUES (
                    @cuentaAhorroId, @socioId, @numeroCuenta, 'V', 'DA', '2026-02-01',
                    0, 0, 0, 0, 'ACTIVA'
                );

                INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuentaAhorroId, @versionProductoId);
                """,
                new
                {
                    personaSocioId = personaSocioId.ToString("D"),
                    cedula = "1710000004",
                    socioId = socioId.ToString("D"),
                    numeroSocio = "SOC-" + socioId.ToString("N")[^12..],
                    productoAhorroId = productoAhorroId.ToString("D"),
                    codigoProducto = "AHO-" + productoAhorroId.ToString("N")[^12..],
                    versionProductoId = versionProductoId.ToString("D"),
                    cuentaAhorroId = cuentaAhorroId.ToString("D"),
                    numeroCuenta = "CTA-" + cuentaAhorroId.ToString("N")[^12..],
                },
                tx);
            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }

        return (socioId, cuentaAhorroId, versionProductoId);
    }

    private void SembrarMovimientoAhorro(
        Guid periodoId,
        Guid socioId,
        Guid cuentaAhorroId,
        Guid versionProductoId,
        string naturaleza,
        long valorCentavos,
        DateOnly fechaValor)
    {
        var asientoId = Guid.CreateVersion7();
        var detalleDebeId = Guid.CreateVersion7();
        var detalleHaberId = Guid.CreateVersion7();
        var transaccionId = Guid.CreateVersion7();
        var movimientoId = Guid.CreateVersion7();
        var fechaValorTexto = fechaValor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);

            var hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray()));
            var hashTx = Convert.ToHexStringLower(SHA256.HashData(transaccionId.ToByteArray()));
            var ultimaSecuencia = cn.ExecuteScalar<long>(
                "SELECT COALESCE(MAX(secuencia_movimiento), 0) FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id = @cuentaId;",
                new { cuentaId = cuentaAhorroId.ToString("D") },
                tx);
            var saldoAnterior = cn.ExecuteScalar<long>(
                """
                SELECT COALESCE(
                    (SELECT saldo_resultante
                     FROM aho_movimiento_ahorro
                     WHERE cuenta_ahorro_id = @cuentaId AND version_producto_id = @versionProductoId
                     ORDER BY secuencia_movimiento DESC
                     LIMIT 1),
                    0);
                """,
                new { cuentaId = cuentaAhorroId.ToString("D"), versionProductoId = versionProductoId.ToString("D") },
                tx);

            var nuevoSaldo = naturaleza == "C"
                ? saldoAnterior + valorCentavos
                : saldoAnterior - valorCentavos;

            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @numeroAsiento, @periodoId, '2026-11-26', 'DIARIO', 'AUTOMATICO',
                    'Movimiento sembrado para verificacion RESU', @valor, @valor, 'BORRADOR',
                    @usuarioSistema, NULL, @hashAsiento
                );

                INSERT INTO con_asiento_detalle (
                    detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
                ) VALUES
                    (@detalleDebeId, @asientoId, @cuentaEfectivo, @socioId, @valor, 0, 'Debe prueba'),
                    (@detalleHaberId, @asientoId, @cuentaAhorro, @socioId, 0, @valor, 'Haber prueba');

                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @usuarioSistema
                WHERE asiento_id = @asientoId;

                INSERT INTO tes_transaccion (
                    transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                    documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                    reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
                ) VALUES (
                    @transaccionId, @comprobante, NULL, @tipoId, @socioId, NULL,
                    'DOC-RESU', '2026-11-26', '2026-11-26T10:00:00.000Z', @valor, 'V',
                    NULL, NULL, @usuarioSistema, NULL, @asientoId, @hashTx
                );

                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id,
                    naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movimientoId, @transaccionId, @cuentaId, @versionProductoId,
                    @naturaleza, @valor, @saldoResultante, @fechaValor, @secuencia
                );


                UPDATE aho_cuenta_ahorro
                SET saldo_contable = @saldoResultante,
                    fecha_ultimo_movimiento = @fechaValor
                WHERE cuenta_ahorro_id = @cuentaId;
                """,
                new
                {
                    asientoId = asientoId.ToString("D"),
                    numeroAsiento = "ASI-" + asientoId.ToString("N")[^12..],
                    periodoId = periodoId.ToString("D"),
                    valor = valorCentavos,
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    hashAsiento,
                    detalleDebeId = detalleDebeId.ToString("D"),
                    detalleHaberId = detalleHaberId.ToString("D"),
                    cuentaEfectivo = CuentaEfectivo.ToString("D"),
                    cuentaAhorro = CuentaAhorro.ToString("D"),
                    socioId = socioId.ToString("D"),
                    transaccionId = transaccionId.ToString("D"),
                    comprobante = "CMP-" + transaccionId.ToString("N")[^12..],
                    tipoId = TipoCapitalizacion.ToString("D"),
                    hashTx,
                    movimientoId = movimientoId.ToString("D"),
                    cuentaId = cuentaAhorroId.ToString("D"),
                    versionProductoId = versionProductoId.ToString("D"),
                    naturaleza,
                    saldoResultante = nuevoSaldo,
                    fechaValor = fechaValorTexto,
                    secuencia = ultimaSecuencia + 1,
                },
                tx);

            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    private void ReemplazarVigenciaParametro(string codigo, long? nuevoValor, DateOnly cierreHasta, DateOnly? nuevoDesde = null)
    {
        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);

            var cierreTexto = cierreHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var filas = cn.Execute(
                "UPDATE reg_parametro_normativo SET vigente_hasta = @cierre WHERE codigo = @codigo AND vigente_hasta IS NULL;",
                new { cierre = cierreTexto, codigo },
                tx);
            Assert.Equal(1, filas);

            if (nuevoValor is { } valor && nuevoDesde is { } desde)
            {
                cn.Execute(
                    """
                    INSERT INTO reg_parametro_normativo (
                        parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta
                    )
                    SELECT @nuevoId, articulo_id, codigo, @valor, unidad, @desde, NULL
                    FROM reg_parametro_normativo
                    WHERE codigo = @codigo AND vigente_hasta = @cierre;
                    """,
                    new
                    {
                        nuevoId = Guid.CreateVersion7().ToString("D"),
                        valor,
                        desde = desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        codigo,
                        cierre = cierreTexto,
                    },
                    tx);
            }

            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    // ---------- · BEGIN IMMEDIATE, concurrencia y registro en ModuloComun ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-1")]
    public async Task ModuloComun_ResuelveVerificarLimitesYRepositorioDesdeDiYEjecutaSobreCopiaReal()
    {
        var ct = TestContext.Current.CancellationToken;
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new ModuloComun().RegistrarServicios(servicios, new ConfigurationBuilder().Build());

        Assert.Contains(servicios, static d =>
            d.ServiceType == typeof(ILimitesNormativosRepositorio)
            && d.ImplementationType == typeof(LimitesNormativosRepositorio)
            && d.Lifetime == ServiceLifetime.Scoped);
        Assert.Contains(servicios, static d =>
            d.ServiceType == typeof(VerificarLimites)
            && d.ImplementationType == typeof(VerificarLimites)
            && d.Lifetime == ServiceLifetime.Scoped);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        servicios.AddSingleton(fabrica);

        await using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var repo = alcance.ServiceProvider.GetRequiredService<ILimitesNormativosRepositorio>();
        var verificarLimites = alcance.ServiceProvider.GetRequiredService<VerificarLimites>();

        Assert.IsType<LimitesNormativosRepositorio>(repo);
        Assert.NotNull(verificarLimites);

        var evaluado = await verificarLimites.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(100_000m)),
            ct);

        Assert.True(evaluado.EsExito);
        Assert.True(evaluado.Valor.Permitida);
        Assert.False(evaluado.Valor.TieneAlertas);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-1")]
    public async Task VerificarLimitesPrudencialesYResu_OperanDentroDeBeginImmediateYSinCondicionesDeCarrera()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: true, incluirOficina: true);
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.limites", escenario.SesionUsuarioId, ["CAJERO"]);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var traductor = new TraductorErrores();
        var unidadReal = new UnidadDeTrabajo(fabrica, traductor, new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero)));
        var unidadObservadora = new UnidadObservadora(unidadReal);
        var bloqueosBeginImmediateObservados = 0;

        void VerificarBloqueoEscritorUnicoActivo()
        {
            using var segundaConexion = fabrica.AbrirSinVerificar();
            using (var pragma = segundaConexion.CreateCommand())
            {
                pragma.CommandTimeout = 1;
                pragma.CommandText = "PRAGMA busy_timeout = 50;";
                pragma.ExecuteNonQuery();
            }

            using var cmd = segundaConexion.CreateCommand();
            cmd.CommandTimeout = 1;
            cmd.CommandText = "BEGIN IMMEDIATE;";
            var ex = Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
            Assert.Equal(5, ex.SqliteErrorCode); // SQLITE_BUSY confirma BEGIN IMMEDIATE activo en SQLite
            bloqueosBeginImmediateObservados++;
        }

        var repoObservador = new RepositorioObservadorBeginImmediate(
            new LimitesNormativosRepositorio(),
            VerificarBloqueoEscritorUnicoActivo);

        var servicioObservado = new VerificarLimites(
            unidadObservadora,
            new ParametrosVigentes(new ConsultaSql(fabrica)),
            repoObservador,
            traductor);

        // 1) Prudenciales adquiere BEGIN IMMEDIATE, evalúa y revierte sin confirmar escrituras.
        var resPrudencial = await servicioObservado.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                ActivosProyectados: Dinero.DeDolares(200_000m),
                VerificarOficinaUnica: true),
            ct);
        Assert.True(resPrudencial.EsExito);
        Assert.True(resPrudencial.Valor.Permitida);
        Assert.Equal(1, unidadObservadora.Inicios);
        Assert.Equal(1, unidadObservadora.Reversiones);
        Assert.Equal(0, unidadObservadora.Confirmaciones);
        Assert.Equal(1, bloqueosBeginImmediateObservados);

        // 2) Tope RESU permitido adquiere BEGIN IMMEDIATE, evalúa y revierte sin alerta.
        var resResuPermitido = await servicioObservado.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(500m), "Deposito menor"),
            ct);
        Assert.True(resResuPermitido.EsExito);
        Assert.True(resResuPermitido.Valor.Permitida);
        Assert.Null(resResuPermitido.Valor.AlertaLavadoId);
        Assert.Equal(2, unidadObservadora.Inicios);
        Assert.Equal(2, unidadObservadora.Reversiones);
        Assert.Equal(0, unidadObservadora.Secuenciales);
        Assert.Equal(2, bloqueosBeginImmediateObservados);

        // 3) Tope RESU rechazado adquiere BEGIN IMMEDIATE, revierte evaluación y ejecuta secuencialmente la alerta.
        var resResuRechazado = await servicioObservado.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(10_000m), "Deposito en umbral"),
            ct);
        Assert.True(resResuRechazado.EsExito);
        Assert.False(resResuRechazado.Valor.Permitida);
        Assert.NotNull(resResuRechazado.Valor.AlertaLavadoId);
        Assert.Equal(3, unidadObservadora.Inicios);
        Assert.Equal(1, unidadObservadora.Secuenciales);
        Assert.Equal(3, bloqueosBeginImmediateObservados);

        // 4) Concurrencia real sobre SQLite (prudenciales + múltiples rechazos RESU en paralelo) sin carreras.
        var (servicioReal, _, _, logsMotor) = CrearServicio();
        var tareasPrudenciales = Enumerable.Range(0, 3)
            .Select(_ => servicioReal.VerificarLimitesPrudenciales(
                new VerificarLimitesPrudencialesComando(
                    ActivosProyectados: Dinero.DeDolares(360_000m),
                    VerificarOficinaUnica: true),
                ct));
        var tareasResu = Enumerable.Range(1, 3)
            .Select(i => servicioReal.VerificarTopeResu(
                new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(10_000m), $"Concurrente {i}"),
                ct));

        var resultadosPrudenciales = await Task.WhenAll(tareasPrudenciales);
        var resultadosResu = await Task.WhenAll(tareasResu);

        Assert.All(resultadosPrudenciales, static r =>
        {
            Assert.True(r.EsExito);
            Assert.True(r.Valor.Permitida);
            Assert.True(r.Valor.AlertaRepresentanteLegal);
        });
        Assert.All(resultadosResu, r =>
        {
            Assert.True(r.EsExito, r.EsFallo ? $"{r.Error.Codigo}: {r.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
            Assert.False(r.Valor.Permitida);
            Assert.NotNull(r.Valor.AlertaLavadoId);
        });
        Assert.Equal(3, resultadosResu.Select(static r => r.Valor.AlertaLavadoId!.Value).Distinct().Count());

        // 5) Guardias de entrada y fecha operativa cerrada.
        var oficinasNegativas = await servicioReal.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(OficinasAdicionales: -1),
            ct);
        Assert.True(oficinasNegativas.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorContextoInvalido, oficinasNegativas.Error.Codigo);

        var cuentaVacia = await servicioReal.VerificarTopeResu(
            new VerificarTopeResuComando(Guid.Empty, Dinero.DeDolares(100m)),
            ct);
        Assert.True(cuentaVacia.EsFallo);
        Assert.Equal("E-AHO-CUENTA-NO-ENCONTRADA", cuentaVacia.Error.Codigo);

        var cuentaInexistente = await servicioReal.VerificarTopeResu(
            new VerificarTopeResuComando(Guid.CreateVersion7(), Dinero.DeDolares(100m)),
            ct);
        Assert.True(cuentaInexistente.EsFallo);
        Assert.Equal("E-AHO-CUENTA-NO-ENCONTRADA", cuentaInexistente.Error.Codigo);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(4L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
        }

        // Cerrar fecha operativa y confirmar rechazo E-REG-013.
        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cnCierre = AbrirConexion();
            await cnCierre.ExecuteAsync(
                "UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE estado = 'ABIERTA';");
            await cnCierre.ExecuteAsync(
                "UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z' WHERE estado = 'EN_CIERRE';");
        }
        finally
        {
            SesionDePrueba = previa;
        }

        var sinFechaAbierta = await servicioReal.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(10_000m)),
            ct);
        Assert.True(sinFechaAbierta.EsFallo);
        Assert.Equal(CodigosError.Reg013, sinFechaAbierta.Error.Codigo);
    }

    // ---------- · Advertencia que recibe la unidad consumidora ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    public async Task EvaluacionesEnTransaccion_AlNoventaPorCiento_EntreganAdvertenciaParaAmbosRolesSinBloquearNiRegistrar()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: true);
        var (servicio, unidad, _, _) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.resu", escenario.SesionUsuarioId, ["CAJERO"]);

        await using (var tx = await unidad.Iniciar(ct))
        {
            var prudencial = await servicio.VerificarLimitesPrudencialesEnTransaccion(
                tx,
                new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(360_000.00m)),
                ct);
            var resu = await servicio.EvaluarTopeResuEnTransaccion(
                tx,
                new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeCentavos(999_999L), "Deposito USD 9.999,99"),
                ct);

            Assert.True(prudencial.EsExito);
            Assert.True(prudencial.Valor.Permitida);
            Assert.True(resu.EsExito);
            AssertAdvertenciaParaAmbosRoles(Assert.Single(prudencial.Valor.Evaluaciones), TipoLimiteNormativo.TopeActivos);
            AssertAdvertenciaParaAmbosRoles(resu.Valor.Evaluacion, TipoLimiteNormativo.TopeResu);
            await tx.Deshacer(ct);
        }

        using var cn = AbrirConexion();
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
    }

    private static void AssertAdvertenciaParaAmbosRoles(EvaluacionLimite evaluacion, TipoLimiteNormativo tipo)
    {
        Assert.Equal(tipo, evaluacion.Tipo);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, evaluacion.Nivel);
        Assert.True(evaluacion.AlertaRepresentanteLegal);
        Assert.True(evaluacion.AlertaOficialCumplimiento);
        Assert.Null(evaluacion.CodigoError);
    }

    // ---------- + · Límites prudenciales reales desde reg_parametro_normativo ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    [Trait("Criterio", "SCRUM-85/CA-3")]
    public async Task VerificarLimitesPrudenciales_LimitesNormativosRealesYOficinaUnica_AlertaAl90YBloqueaAlSuperar()
    {
        var ct = TestContext.Current.CancellationToken;
        var (servicio, _, _, _) = CrearServicio();

        // 1) TOPE_ACTIVOS semilla = USD 400.000 (90 % = USD 360.000)
        var activosBajo90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(359_999.99m)),
            ct);
        Assert.True(activosBajo90.EsExito);
        Assert.True(activosBajo90.Valor.Permitida);
        Assert.False(activosBajo90.Valor.TieneAlertas);
        Assert.Equal(NivelEvaluacionLimite.Permitido, Assert.Single(activosBajo90.Valor.Evaluaciones).Nivel);

        var activosEn90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(360_000.00m)),
            ct);
        Assert.True(activosEn90.EsExito);
        Assert.True(activosEn90.Valor.Permitida);
        Assert.True(activosEn90.Valor.AlertaRepresentanteLegal);
        Assert.True(activosEn90.Valor.AlertaOficialCumplimiento);
        var evalActivos90 = Assert.Single(activosEn90.Valor.Evaluaciones);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, evalActivos90.Nivel);
        Assert.Null(evalActivos90.CodigoError);

        var activosSobreTope = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(400_000.01m)),
            ct);
        Assert.True(activosSobreTope.EsExito);
        Assert.False(activosSobreTope.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeActivos, activosSobreTope.Valor.Bloqueo!.CodigoError);
        Assert.Equal(TipoLimiteNormativo.TopeActivos, activosSobreTope.Valor.Bloqueo.Tipo);

        // 2) PCT_AHO_SOCIO semilla = 5 % de depósitos (USD 100.000 -> límite USD 5.000, 90 % = USD 4.500)
        var ahorroBajo90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                AhorroSocioProyectado: Dinero.DeDolares(4_499.99m),
                DepositosTotales: Dinero.DeDolares(100_000.00m)),
            ct);
        Assert.True(ahorroBajo90.EsExito);
        Assert.True(ahorroBajo90.Valor.Permitida);
        Assert.False(ahorroBajo90.Valor.TieneAlertas);

        var ahorroEn90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                AhorroSocioProyectado: Dinero.DeDolares(4_500.00m),
                DepositosTotales: Dinero.DeDolares(100_000.00m)),
            ct);
        Assert.True(ahorroEn90.EsExito);
        Assert.True(ahorroEn90.Valor.Permitida);
        Assert.True(ahorroEn90.Valor.AlertaRepresentanteLegal);
        Assert.True(ahorroEn90.Valor.AlertaOficialCumplimiento);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(ahorroEn90.Valor.Evaluaciones).Nivel);

        var ahorroSobreTope = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                AhorroSocioProyectado: Dinero.DeDolares(5_000.01m),
                DepositosTotales: Dinero.DeDolares(100_000.00m)),
            ct);
        Assert.True(ahorroSobreTope.EsExito);
        Assert.False(ahorroSobreTope.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteAhorroSocio, ahorroSobreTope.Valor.Bloqueo!.CodigoError);

        // 3) PCT_CRED_SOCIO semilla = 5 % de activos (USD 200.000 -> límite USD 10.000, 90 % = USD 9.000)
        var creditoBajo90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                CreditoSocioProyectado: Dinero.DeDolares(8_999.99m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(creditoBajo90.EsExito);
        Assert.True(creditoBajo90.Valor.Permitida);
        Assert.False(creditoBajo90.Valor.TieneAlertas);

        var creditoEn90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                CreditoSocioProyectado: Dinero.DeDolares(9_000.00m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(creditoEn90.EsExito);
        Assert.True(creditoEn90.Valor.Permitida);
        Assert.True(creditoEn90.Valor.AlertaRepresentanteLegal);
        Assert.True(creditoEn90.Valor.AlertaOficialCumplimiento);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(creditoEn90.Valor.Evaluaciones).Nivel);

        var creditoSobreTope = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                CreditoSocioProyectado: Dinero.DeDolares(10_000.01m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(creditoSobreTope.EsExito);
        Assert.False(creditoSobreTope.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteCreditoSocio, creditoSobreTope.Valor.Bloqueo!.CodigoError);

        // 4) PCT_ACT_FIJO semilla = 10 % de activos (USD 200.000 -> límite USD 20.000, 90 % = USD 18.000)
        var actFijoBajo90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                ActivosFijosProyectados: Dinero.DeDolares(17_999.99m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(actFijoBajo90.EsExito);
        Assert.True(actFijoBajo90.Valor.Permitida);
        Assert.False(actFijoBajo90.Valor.TieneAlertas);

        var actFijoEn90 = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                ActivosFijosProyectados: Dinero.DeDolares(18_000.00m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(actFijoEn90.EsExito);
        Assert.True(actFijoEn90.Valor.Permitida);
        Assert.True(actFijoEn90.Valor.AlertaRepresentanteLegal);
        Assert.True(actFijoEn90.Valor.AlertaOficialCumplimiento);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(actFijoEn90.Valor.Evaluaciones).Nivel);

        var actFijoSobreTope = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                ActivosFijosProyectados: Dinero.DeDolares(20_000.01m),
                ActivosTotales: Dinero.DeDolares(200_000.00m)),
            ct);
        Assert.True(actFijoSobreTope.EsExito);
        Assert.False(actFijoSobreTope.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteActivoFijo, actFijoSobreTope.Valor.Bloqueo!.CodigoError);

        // 5) Oficina única (reg_oficina): 0 -> +1 = 1 permitida; tras sembrar 1 -> +0 permitida, +1 (> 1) bloqueada
        var primeraOficina = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(VerificarOficinaUnica: true, OficinasAdicionales: 1),
            ct);
        Assert.True(primeraOficina.EsExito);
        Assert.True(primeraOficina.Valor.Permitida);
        Assert.False(primeraOficina.Valor.TieneAlertas);

        SembrarEscenarioPla(incluirOficialVigente: false, incluirOficina: true);

        var oficinaExistente = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(VerificarOficinaUnica: true, OficinasAdicionales: 0),
            ct);
        Assert.True(oficinaExistente.EsExito);
        Assert.True(oficinaExistente.Valor.Permitida);

        var segundaOficina = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(VerificarOficinaUnica: true, OficinasAdicionales: 1),
            ct);
        Assert.True(segundaOficina.EsExito);
        Assert.False(segundaOficina.Valor.Permitida);
        Assert.Equal(TipoLimiteNormativo.OficinaUnica, segundaOficina.Valor.Bloqueo!.Tipo);
        Assert.Equal(ValidadorLimites.CodigoErrorOficinaUnica, segundaOficina.Valor.Bloqueo.CodigoError);

        // 6) Evaluación combinada de los 5 límites prudenciales excedidos al mismo tiempo
        var todosBloqueados = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(
                ActivosProyectados: Dinero.DeDolares(400_000.01m),
                AhorroSocioProyectado: Dinero.DeDolares(5_000.01m),
                DepositosTotales: Dinero.DeDolares(100_000.00m),
                CreditoSocioProyectado: Dinero.DeDolares(10_000.01m),
                ActivosTotales: Dinero.DeDolares(200_000.00m),
                ActivosFijosProyectados: Dinero.DeDolares(20_000.01m),
                VerificarOficinaUnica: true,
                OficinasAdicionales: 1),
            ct);
        Assert.True(todosBloqueados.EsExito);
        Assert.False(todosBloqueados.Valor.Permitida);
        Assert.Equal(5, todosBloqueados.Valor.Bloqueos.Count);
        Assert.Equal(
            [
                ValidadorLimites.CodigoErrorTopeActivos,
                ValidadorLimites.CodigoErrorLimiteAhorroSocio,
                ValidadorLimites.CodigoErrorLimiteCreditoSocio,
                ValidadorLimites.CodigoErrorLimiteActivoFijo,
                ValidadorLimites.CodigoErrorOficinaUnica,
            ],
            todosBloqueados.Valor.Bloqueos.Select(static b => b.CodigoError!).ToArray());

        // 7) Sin parámetro vigente (cerrando TOPE_ACTIVOS sin reemplazo) no cae en constantes fijas: falla cerrado.
        ReemplazarVigenciaParametro("TOPE_ACTIVOS", nuevoValor: null, cierreHasta: FechaOperativaSemilla.AddDays(-1));
        var sinTopeVigente = await servicio.VerificarLimitesPrudenciales(
            new VerificarLimitesPrudencialesComando(ActivosProyectados: Dinero.DeDolares(100_000m)),
            ct);
        Assert.True(sinTopeVigente.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroNoVigente, sinTopeVigente.Error.Codigo);
    }

    // ---------- + · Tope RESU real con v_pla_tope_resu y alerta RECHAZO_TOPE_RESU ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    [Trait("Criterio", "SCRUM-85/CA-5")]
    public async Task VerificarTopeResu_BordeSemilla9999_99PermiteY10000RechazaConAlertaPendienteYSinTransaccion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: true);
        var (servicio, _, _, logsMotor) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.resu", escenario.SesionUsuarioId, ["CAJERO"]);

        // 1) Depósito que deja el saldo en USD 9.999,99 -> permitido (alerta 90 % sin bloqueo ni fila en pla_alerta_lavado).
        var permitidoEnBorde = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(
                escenario.CuentaAhorroId,
                Dinero.DeCentavos(999_999L),
                "Deposito USD 9.999,99"),
            ct);

        Assert.True(permitidoEnBorde.EsExito, permitidoEnBorde.EsFallo ? $"{permitidoEnBorde.Error.Codigo}: {permitidoEnBorde.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
        Assert.True(permitidoEnBorde.Valor.Permitida);
        Assert.Null(permitidoEnBorde.Valor.AlertaLavadoId);
        Assert.Equal(TipoLimiteNormativo.TopeResu, permitidoEnBorde.Valor.Evaluacion.Tipo);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, permitidoEnBorde.Valor.Evaluacion.Nivel);
        Assert.True(permitidoEnBorde.Valor.Evaluacion.AlertaRepresentanteLegal);
        Assert.True(permitidoEnBorde.Valor.Evaluacion.AlertaOficialCumplimiento);
        Assert.Null(permitidoEnBorde.Valor.Evaluacion.CodigoError);
        Assert.Null(permitidoEnBorde.Valor.Evaluacion.CodigoSenalPla);

        using (var cnAntes = AbrirConexion())
        {
            Assert.Equal(0L, await cnAntes.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
            Assert.Equal(0L, await cnAntes.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
        }

        // 2) Depósito que deja el saldo en USD 10.000,00 -> rechazado (E-PLA-TOPE-RESU), 0 transacciones y alerta PENDIENTE.
        var rechazadoEnTope = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(
                escenario.CuentaAhorroId,
                Dinero.DeCentavos(1_000_000L),
                "Deposito ventanilla USD 10.000,00"),
            ct);

        Assert.True(rechazadoEnTope.EsExito, rechazadoEnTope.EsFallo ? $"{rechazadoEnTope.Error.Codigo}: {rechazadoEnTope.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
        Assert.False(rechazadoEnTope.Valor.Permitida);
        Assert.NotNull(rechazadoEnTope.Valor.AlertaLavadoId);
        Assert.Equal(NivelEvaluacionLimite.Bloqueado, rechazadoEnTope.Valor.Evaluacion.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, rechazadoEnTope.Valor.Evaluacion.CodigoError);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, rechazadoEnTope.Valor.Evaluacion.CodigoSenalPla);
        Assert.True(rechazadoEnTope.Valor.Evaluacion.AlertaOficialCumplimiento);

        using var cn = AbrirConexion();
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM aho_movimiento_ahorro;"));
        Assert.Equal(1L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));

        var alerta = await cn.QuerySingleAsync<FilaAlertaLavado>(
            """
            SELECT a.alerta_lavado_id AS AlertaLavadoId,
                   a.contraparte_id AS ContraparteId,
                   a.senal_id AS SenalId,
                   s.codigo AS SenalCodigo,
                   a.transaccion_id AS TransaccionId,
                   a.fecha AS Fecha,
                   a.monto AS Monto,
                   a.motivo AS Motivo,
                   a.estado AS Estado,
                   a.analisis AS Analisis,
                   a.fecha_revision AS FechaRevision,
                   a.decision AS Decision,
                   a.oficial_id AS OficialId
            FROM pla_alerta_lavado a
            JOIN pla_senal_alerta s ON s.senal_id = a.senal_id
            WHERE a.alerta_lavado_id = @id;
            """,
            new { id = rechazadoEnTope.Valor.AlertaLavadoId.Value.ToString("D") });

        Assert.Equal(escenario.ContraparteSocioId.ToString("D"), alerta.ContraparteId);
        Assert.Equal(SenalRechazoTopeResuId.ToString("D"), alerta.SenalId);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, alerta.SenalCodigo);
        Assert.Null(alerta.TransaccionId);
        Assert.Equal("2026-11-26", alerta.Fecha);
        Assert.Equal(1_000_000L, alerta.Monto);
        Assert.Equal("PENDIENTE", alerta.Estado);
        Assert.Contains("Deposito ventanilla USD 10.000,00", alerta.Motivo, StringComparison.Ordinal);
        Assert.Null(alerta.Analisis);
        Assert.Null(alerta.FechaRevision);
        Assert.Null(alerta.Decision);
        Assert.Equal(escenario.OficialVigenteId!.Value.ToString("D"), alerta.OficialId);

        var sesionBitacora = await cn.QuerySingleAsync<string>(
            "SELECT sesion_usuario_id FROM aud_bitacora_auditoria WHERE tabla = 'pla_alerta_lavado' AND registro_id = @id;",
            new { id = rechazadoEnTope.Valor.AlertaLavadoId.Value.ToString("D") });
        Assert.Equal(escenario.SesionUsuarioId.ToString("D"), sesionBitacora);
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    [Trait("Criterio", "SCRUM-85/CA-5")]
    public async Task VerificarTopeResu_VentanaConRetiroDebitosYCreditosFueraDeVentana_ConsultaVPlaTopeResu()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: true, incluirContabilidad: true);
        var (servicio, _, _, logsMotor) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.resu", escenario.SesionUsuarioId, ["CAJERO"]);

        var periodoId = escenario.PeriodoId!.Value;

        // 1) Depósito USD 6.000 + retiro USD 5.000 dentro de ventana -> saldo USD 1.000, créditos ventana USD 6.000.
        SembrarMovimientoAhorro(periodoId, escenario.SocioId, escenario.CuentaAhorroId, escenario.VersionProductoId, "C", 600_000L, new DateOnly(2026, 11, 10));
        SembrarMovimientoAhorro(periodoId, escenario.SocioId, escenario.CuentaAhorroId, escenario.VersionProductoId, "D", 500_000L, new DateOnly(2026, 11, 15));

        // Segundo depósito USD 3.000: créditos acumulados USD 9.000 -> permitido (alerta 90 % sin bloquear ni crear alerta PLA).
        var segundoDeposito = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeCentavos(300_000L), "Segundo deposito USD 3.000"),
            ct);
        Assert.True(segundoDeposito.EsExito, segundoDeposito.EsFallo ? $"{segundoDeposito.Error.Codigo}: {segundoDeposito.Error.Mensaje} | {string.Join("; ", logsMotor)}" : "");
        Assert.True(segundoDeposito.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, segundoDeposito.Valor.Evaluacion.Nivel);
        Assert.Null(segundoDeposito.Valor.AlertaLavadoId);

        SembrarMovimientoAhorro(periodoId, escenario.SocioId, escenario.CuentaAhorroId, escenario.VersionProductoId, "C", 300_000L, new DateOnly(2026, 11, 20));

        using (var cnVista = AbrirConexion())
        {
            var vista = await cnVista.QuerySingleAsync<(long Saldo, long CreditosVentana, int AlcanzaTope)>(
                "SELECT saldo AS Saldo, creditos_ventana AS CreditosVentana, alcanza_tope AS AlcanzaTope FROM v_pla_tope_resu WHERE cuenta_ahorro_id = @id;",
                new { id = escenario.CuentaAhorroId.ToString("D") });
            Assert.Equal(400_000L, vista.Saldo);
            Assert.Equal(900_000L, vista.CreditosVentana);
            Assert.Equal(0, vista.AlcanzaTope);
        }

        // 2) Otro depósito de USD 1.000 deja saldo en USD 5.000 (< 10.000), pero lleva créditos en ventana a USD 10.000 -> rechazado.
        var tercerDeposito = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeCentavos(100_000L), "Deposito USD 1.000 sobre acumulado USD 9.000"),
            ct);
        Assert.True(tercerDeposito.EsExito);
        Assert.False(tercerDeposito.Valor.Permitida);
        Assert.NotNull(tercerDeposito.Valor.AlertaLavadoId);
        Assert.Equal(NivelEvaluacionLimite.Bloqueado, tercerDeposito.Valor.Evaluacion.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, tercerDeposito.Valor.Evaluacion.CodigoError);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, tercerDeposito.Valor.Evaluacion.CodigoSenalPla);

        using (var cnPost = AbrirConexion())
        {
            Assert.Equal(3L, await cnPost.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
            Assert.Equal(3L, await cnPost.ExecuteScalarAsync<long>("SELECT count(*) FROM aho_movimiento_ahorro;"));
            var alertaVentana = await cnPost.QuerySingleAsync<(string Estado, string? TransaccionId, string OficialId, long Monto, string SenalCodigo)>(
                """
                SELECT a.estado AS Estado, a.transaccion_id AS TransaccionId, a.oficial_id AS OficialId,
                       a.monto AS Monto, s.codigo AS SenalCodigo
                FROM pla_alerta_lavado a
                JOIN pla_senal_alerta s ON s.senal_id = a.senal_id
                WHERE a.alerta_lavado_id = @id;
                """,
                new { id = tercerDeposito.Valor.AlertaLavadoId.Value.ToString("D") });
            Assert.Equal("PENDIENTE", alertaVentana.Estado);
            Assert.Null(alertaVentana.TransaccionId);
            Assert.Equal(escenario.OficialVigenteId!.Value.ToString("D"), alertaVentana.OficialId);
            Assert.Equal(100_000L, alertaVentana.Monto);
            Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, alertaVentana.SenalCodigo);
        }

        // 3) Débito o monto cero (montoCreditoOperacion <= 0) no suman y son permitidos sin generar alertas.
        var debito = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeCentavos(-500_000L), "Retiro USD 5.000"),
            ct);
        var montoCero = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.Cero, "Consulta cero"),
            ct);

        Assert.True(debito.EsExito);
        Assert.True(debito.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.Permitido, debito.Valor.Evaluacion.Nivel);
        Assert.Null(debito.Valor.AlertaLavadoId);

        Assert.True(montoCero.EsExito);
        Assert.True(montoCero.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.Permitido, montoCero.Valor.Evaluacion.Nivel);
        Assert.Null(montoCero.Valor.AlertaLavadoId);

        // 4) Crédito fuera de ventana DIAS_ACUMULADO_UMBRAL (> 30 días antes de 2026-11-26, límite '2026-10-27') ya no cuenta.
        var (socio2Id, cuentaFueraId, comp2Id) = SembrarCuentaAdicional();
        SembrarMovimientoAhorro(periodoId, socio2Id, cuentaFueraId, comp2Id, "C", 950_000L, new DateOnly(2026, 10, 27));
        SembrarMovimientoAhorro(periodoId, socio2Id, cuentaFueraId, comp2Id, "D", 850_000L, new DateOnly(2026, 11, 5));
        SembrarMovimientoAhorro(periodoId, socio2Id, cuentaFueraId, comp2Id, "C", 200_000L, new DateOnly(2026, 10, 28));

        using (var cnFuera = AbrirConexion())
        {
            var vistaFuera = await cnFuera.QuerySingleAsync<(long Saldo, long CreditosVentana)>(
                "SELECT saldo AS Saldo, creditos_ventana AS CreditosVentana FROM v_pla_tope_resu WHERE cuenta_ahorro_id = @id;",
                new { id = cuentaFueraId.ToString("D") });
            Assert.Equal(300_000L, vistaFuera.Saldo);
            Assert.Equal(200_000L, vistaFuera.CreditosVentana);
        }

        var depositoConCreditoVencido = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(cuentaFueraId, Dinero.DeDolares(2_000m), "Deposito tras expirar ventana"),
            ct);
        Assert.True(depositoConCreditoVencido.EsExito);
        Assert.True(depositoConCreditoVencido.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.Permitido, depositoConCreditoVencido.Valor.Evaluacion.Nivel);
        Assert.Null(depositoConCreditoVencido.Valor.AlertaLavadoId);

        using var cnFinal = AbrirConexion();
        Assert.Equal(1L, await cnFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    // ---------- · Cambio dinámico de parámetros en reg_parametro_normativo sin recompilar ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-6")]
    public async Task CambiarParametrosEnBase_CerrandoVigenteHastaEInsertandoNuevaVersion_CambiaAlertaYBloqueoDeInmediato()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: true);
        var (servicio, _, _, _) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.param", escenario.SesionUsuarioId, ["CAJERO"]);

        var cmdPrudenciales = new VerificarLimitesPrudencialesComando(
            ActivosProyectados: Dinero.DeDolares(450_000m),
            AhorroSocioProyectado: Dinero.DeDolares(7_000m),
            DepositosTotales: Dinero.DeDolares(100_000m),
            CreditoSocioProyectado: Dinero.DeDolares(7_000m),
            ActivosTotales: Dinero.DeDolares(100_000m),
            ActivosFijosProyectados: Dinero.DeDolares(12_000m));
        var cmdResu = new VerificarTopeResuComando(
            escenario.CuentaAhorroId,
            Dinero.DeDolares(12_000m),
            "Deposito evaluado con cambio dinamico");

        // Con los valores semilla, todas las reglas anteriores quedan bloqueadas.
        var antesPrudenciales = await servicio.VerificarLimitesPrudenciales(cmdPrudenciales, ct);
        Assert.True(antesPrudenciales.EsExito);
        Assert.False(antesPrudenciales.Valor.Permitida);
        Assert.Equal(4, antesPrudenciales.Valor.Bloqueos.Count);

        var antesResu = await servicio.VerificarTopeResu(cmdResu, ct);
        Assert.True(antesResu.EsExito);
        Assert.False(antesResu.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, antesResu.Valor.Evaluacion.CodigoError);
        Assert.NotNull(antesResu.Valor.AlertaLavadoId);

        // Cerrar vigente_hasta e insertar nueva versión vigente desde la fecha operativa (2026-11-26).
        var cierre = FechaOperativaSemilla.AddDays(-1);
        ReemplazarVigenciaParametro("TOPE_ACTIVOS", 50_000_000L, cierre, FechaOperativaSemilla);  // USD 500.000
        ReemplazarVigenciaParametro("PCT_AHO_SOCIO", 1_000L, cierre, FechaOperativaSemilla);      // 10 %
        ReemplazarVigenciaParametro("PCT_CRED_SOCIO", 1_000L, cierre, FechaOperativaSemilla);     // 10 %
        ReemplazarVigenciaParametro("PCT_ACT_FIJO", 1_500L, cierre, FechaOperativaSemilla);       // 15 %
        ReemplazarVigenciaParametro("UMBRAL_RESU", 1_500_000L, cierre, FechaOperativaSemilla);    // USD 15.000

        // Reutilizando exactamente la misma instancia de servicio (sin caché ni recompilación): ahora pasan.
        var despuesPrudenciales = await servicio.VerificarLimitesPrudenciales(cmdPrudenciales, ct);
        Assert.True(despuesPrudenciales.EsExito);
        Assert.True(despuesPrudenciales.Valor.Permitida);
        Assert.Empty(despuesPrudenciales.Valor.Bloqueos);
        // 450.000 es exactamente el 90 % del nuevo TOPE_ACTIVOS (500.000).
        Assert.True(despuesPrudenciales.Valor.AlertaRepresentanteLegal);
        Assert.True(despuesPrudenciales.Valor.AlertaOficialCumplimiento);

        var despuesResuPermitido = await servicio.VerificarTopeResu(cmdResu, ct);
        Assert.True(despuesResuPermitido.EsExito);
        Assert.True(despuesResuPermitido.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.Permitido, despuesResuPermitido.Valor.Evaluacion.Nivel);
        Assert.Null(despuesResuPermitido.Valor.AlertaLavadoId);

        var despuesResuNoventa = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(13_500m)),
            ct);
        Assert.True(despuesResuNoventa.EsExito);
        Assert.True(despuesResuNoventa.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, despuesResuNoventa.Valor.Evaluacion.Nivel);

        var despuesResuBloqueado = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(15_000m), "Nuevo umbral USD 15.000"),
            ct);
        Assert.True(despuesResuBloqueado.EsExito);
        Assert.False(despuesResuBloqueado.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, despuesResuBloqueado.Valor.Evaluacion.CodigoError);
        Assert.NotNull(despuesResuBloqueado.Valor.AlertaLavadoId);

        using var cn = AbrirConexion();
        Assert.Equal(2L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
        Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    // ---------- Disparador SQLite real trg_pla_alerta_lavado__oficial_vigente y sin oficial vigente ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-5")]
    public async Task PlaAlertaLavado_OficialSeparadoDisparaEPla001YSinOficialVigenteFallaConEPlaOficialNoVigente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = SembrarEscenarioPla(incluirOficialVigente: false, incluirOficialSeparado: true);
        var (servicio, _, _, _) = CrearServicio();
        using var ambito = SesionActual.Establecer(escenario.UsuarioId, "cajero.pla", escenario.SesionUsuarioId, ["CAJERO"]);

        // 1) Inserción directa en pla_alerta_lavado con oficial separado dispara trg_pla_alerta_lavado__oficial_vigente -> E-PLA-001.
        var previa = SesionDePrueba;
        SesionDePrueba = escenario.SesionUsuarioId;
        try
        {
            using var cn = AbrirConexion();
            var sqlEx = await Assert.ThrowsAsync<SqliteException>(() =>
                cn.ExecuteAsync(
                    """
                    INSERT INTO pla_alerta_lavado (
                        alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha,
                        monto, motivo, estado, analisis, fecha_revision, decision, oficial_id
                    ) VALUES (
                        @alertaId, @contraparteId, @senalId, NULL, '2026-11-26',
                        1000000, 'Prueba trigger oficial separado', 'PENDIENTE', NULL, NULL, NULL, @oficialSeparadoId
                    );
                    """,
                    new
                    {
                        alertaId = Guid.CreateVersion7().ToString("D"),
                        contraparteId = escenario.ContraparteSocioId.ToString("D"),
                        senalId = SenalRechazoTopeResuId.ToString("D"),
                        oficialSeparadoId = escenario.OficialSeparadoId!.Value.ToString("D"),
                    }));

            Assert.Contains("E-PLA-001", sqlEx.Message, StringComparison.Ordinal);

            var traducido = new TraductorErrores().Traducir(sqlEx);
            Assert.Equal(TipoError.Funcional, traducido.Tipo);
            Assert.Equal("E-PLA-001", traducido.Codigo);
            Assert.DoesNotContain("pla_alerta_lavado", traducido.Mensaje, StringComparison.Ordinal);
            Assert.DoesNotContain("pla_oficial_cumplimiento", traducido.Mensaje, StringComparison.Ordinal);
        }
        finally
        {
            SesionDePrueba = previa;
        }

        // 2) Sin oficial vigente en la base, VerificarTopeResu al superar el umbral falla limpiamente con E-PLA-OFICIAL-NO-VIGENTE.
        var resultado = await servicio.VerificarTopeResu(
            new VerificarTopeResuComando(escenario.CuentaAhorroId, Dinero.DeDolares(10_000m), "Rechazo sin oficial vigente"),
            ct);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Tecnico, resultado.Error.Tipo);
        Assert.Equal("E-PLA-OFICIAL-NO-VIGENTE", resultado.Error.Codigo);

        using var cnFinal = AbrirConexion();
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM pla_alerta_lavado;"));
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM tes_transaccion;"));
        Assert.Equal(0L, await cnFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    private sealed class UnidadObservadora(IUnidadDeTrabajo interna) : IUnidadDeTrabajo
    {
        public int Inicios { get; private set; }
        public int Reversiones { get; private set; }
        public int Confirmaciones { get; private set; }
        public int Secuenciales { get; private set; }

        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) =>
            interna.YaProcesado(comandoId, ct);

        public Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacionEsperada, CancellationToken ct = default) =>
            interna.YaProcesado(comandoId, operacionEsperada, ct);

        public async Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default)
        {
            Inicios++;
            var tx = await interna.Iniciar(ct).ConfigureAwait(false);
            return new TransaccionObservadora(this, tx);
        }

        public Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> registroSecuencial,
            CancellationToken ct = default)
        {
            Secuenciales++;
            var internaTx = transaccionRechazada is TransaccionObservadora obs ? obs.Interna : transaccionRechazada;
            return interna.EjecutarSecuencialTrasRechazo(internaTx, registroSecuencial, ct);
        }

        private sealed class TransaccionObservadora(UnidadObservadora padre, ITransaccionUnidadDeTrabajo interna) : ITransaccionUnidadDeTrabajo
        {
            public ITransaccionUnidadDeTrabajo Interna => interna;
            public IDbConnection Conexion => interna.Conexion;
            public IDbTransaction Transaccion => interna.Transaccion;

            public Task<Resultado<ComandoProcesado?>> YaProcesado(
                Guid comandoId,
                string operacionEsperada,
                string? entidadTablaEsperada = null,
                CancellationToken ct = default) =>
                interna.YaProcesado(comandoId, operacionEsperada, entidadTablaEsperada, ct);

            public Task<Resultado<T>> Confirmar<T>(
                Guid comandoId,
                string operacion,
                string entidadTabla,
                string registroId,
                T resultado,
                CancellationToken ct = default)
            {
                padre.Confirmaciones++;
                return interna.Confirmar(comandoId, operacion, entidadTabla, registroId, resultado, ct);
            }

            public Task<Resultado> Confirmar(CancellationToken ct = default)
            {
                padre.Confirmaciones++;
                return interna.Confirmar(ct);
            }

            public Task Deshacer(CancellationToken ct = default)
            {
                padre.Reversiones++;
                return interna.Deshacer(ct);
            }

            public ValueTask DisposeAsync() => interna.DisposeAsync();
        }
    }

    private sealed class RepositorioObservadorBeginImmediate(
        ILimitesNormativosRepositorio interno,
        Action alConsultarDentroDeTx) : ILimitesNormativosRepositorio
    {
        public Task<DateOnly?> ObtenerFechaOperativaVigente(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default) =>
            interno.ObtenerFechaOperativaVigente(tx, ct);

        public Task<TopeResuCuentaDatos?> ObtenerTopeResuCuenta(ITransaccionUnidadDeTrabajo tx, Guid cuentaAhorroId, CancellationToken ct = default)
        {
            alConsultarDentroDeTx();
            return interno.ObtenerTopeResuCuenta(tx, cuentaAhorroId, ct);
        }

        public Task<int> ContarOficinas(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default)
        {
            alConsultarDentroDeTx();
            return interno.ContarOficinas(tx, ct);
        }

        public Task<Guid?> ObtenerOficialCumplimientoVigente(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct = default) =>
            interno.ObtenerOficialCumplimientoVigente(tx, fecha, ct);

        public Task<Guid?> ObtenerSenalAlertaPorCodigo(ITransaccionUnidadDeTrabajo tx, string codigo, CancellationToken ct = default) =>
            interno.ObtenerSenalAlertaPorCodigo(tx, codigo, ct);

        public Task<Guid?> ObtenerContrapartePorSocio(ITransaccionUnidadDeTrabajo tx, Guid socioId, CancellationToken ct = default) =>
            interno.ObtenerContrapartePorSocio(tx, socioId, ct);

        public Task InsertarAlertaLavado(ITransaccionUnidadDeTrabajo tx, AlertaLavadoRegistro alerta, CancellationToken ct = default) =>
            interno.InsertarAlertaLavado(tx, alerta, ct);
    }

    private sealed record EscenarioPlaSembrado(
        Guid UsuarioId,
        Guid SesionUsuarioId,
        Guid SocioId,
        Guid ContraparteSocioId,
        Guid? OficialVigenteId,
        Guid? OficialSeparadoId,
        Guid CuentaAhorroId,
        Guid VersionProductoId,
        Guid? PeriodoId);

    private sealed class FilaAlertaLavado
    {
        public string AlertaLavadoId { get; init; } = string.Empty;
        public string? ContraparteId { get; init; }
        public string SenalId { get; init; } = string.Empty;
        public string SenalCodigo { get; init; } = string.Empty;
        public string? TransaccionId { get; init; }
        public string Fecha { get; init; } = string.Empty;
        public long Monto { get; init; }
        public string? Motivo { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string? Analisis { get; init; }
        public string? FechaRevision { get; init; }
        public string? Decision { get; init; }
        public string OficialId { get; init; } = string.Empty;
    }
}
