using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Infraestructura;

[Trait("Categoria", "Integracion")]
public sealed class RemediacionOla1EsquemaYSemillaPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolOperadorIntegralId = "01920000-0000-7000-8000-00000000a100";
    private const string CuentaEfectivoId = "e8cbb0d6-5969-5ede-9fee-e2cac0bee255";
    private const string CuentaAhorroId = "27b70578-b359-529a-ba71-b7841e92c041";
    private const string CuentaBancosId = "203b484e-563c-5c93-84cd-23e9ce5339dc";

    [Fact]
    public void Semilla_VersionEsquemaEs17_YTasasMaximasEstanEnEscalaDeMillonesimas()
    {
        Assert.Equal(17, FabricaConexiones.VersionEsquemaActual);

        using var cn = AbrirConexion();
        Assert.Equal(17, cn.ExecuteScalar<int>("PRAGMA user_version;"));

        var tasas = cn.Query<(string Codigo, long Tasa)>(
            """
            SELECT s.codigo AS Codigo, t.tasa_efectiva_maxima AS Tasa
            FROM cre_tasa_maxima t
            JOIN cre_segmento_credito s ON s.segmento_id = t.segmento_id
            WHERE t.vigente_hasta IS NULL;
            """).ToDictionary(x => x.Codigo, x => x.Tasa, StringComparer.Ordinal);

        Assert.Equal(167_700L, tasas["CONSUMO"]);
        Assert.Equal(282_300L, tasas["MICRO_MINORISTA"]);
        Assert.Equal(248_900L, tasas["MICRO_ACUM_SIMPLE"]);
        Assert.Equal(220_500L, tasas["MICRO_ACUM_AMPLIADA"]);
        Assert.Equal(95_000L, tasas["EDUCATIVO"]);
    }

    [Fact]
    public void Semilla_YRbac_IncluyenPermisoDesbloquearODarDeBaja_YCorrigenTypoD14()
    {
        Assert.Contains(
            "d14.verificar_bitacora_y_documentos",
            PermisosSistema.ExpandirEquivalentes(PermisosSistema.AuditoriaVerificarIntegridad));
        Assert.Contains(
            Usuario.PermisoDesbloquearODarDeBaja,
            PermisosSistema.ExpandirEquivalentes(PermisosSistema.SeguridadDesbloquearODarDeBaja));

        var capsAdmin = EvaluadorCapacidadesSesion.Calcular(
            ["ADMINISTRADOR_SISTEMA"],
            [Usuario.PermisoDesbloquearODarDeBaja]);
        Assert.Contains(Usuario.PermisoDesbloquearODarDeBaja, capsAdmin);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_rol_permiso WHERE rol_id = @rol AND permiso = @permiso;",
            new { rol = RolAdminId, permiso = Usuario.PermisoDesbloquearODarDeBaja }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_rol_permiso WHERE rol_id = @rol AND permiso = @permiso;",
            new { rol = RolOperadorIntegralId, permiso = Usuario.PermisoDesbloquearODarDeBaja }));
    }

    [Fact]
    public void Semilla_MatrizContableYTipos_CubreBovedaCanalesDesembYReglasBase()
    {
        using var cn = AbrirConexion();

        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM tes_tipo_transaccion WHERE codigo = 'DOTACION_BOVEDA' AND afecta_efectivo = 1;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM tes_tipo_transaccion WHERE codigo = 'DEVOLUCION_BOVEDA' AND afecta_efectivo = 1;"));

        var notaDebitoEfectivo = cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo IN ('NOTA_DEBITO', 'NOTA_CREDITO')
              AND (m.cuenta_debe_id = @ef OR m.cuenta_haber_id = @ef);
            """,
            new { ef = CuentaEfectivoId });
        Assert.Equal(0L, notaDebitoEfectivo);

        Assert.Equal(1L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo = 'TRANSF_AHO'
              AND m.componente = 'CAPITAL'
              AND m.cuenta_debe_id = @aho
              AND m.cuenta_haber_id = @aho;
            """,
            new { aho = CuentaAhorroId }));

        Assert.Equal(1L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo = 'TRANSF_AHO'
              AND m.componente IS NULL
              AND m.cuenta_debe_id = @aho
              AND m.cuenta_haber_id = @ban;
            """,
            new { aho = CuentaAhorroId, ban = CuentaBancosId }));

        Assert.True(cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*) FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo = 'DESEMB' AND m.componente = 'FONDEO_EFECTIVO' AND m.cuenta_haber_id = @ef;
            """,
            new { ef = CuentaEfectivoId }) >= 1L);

        Assert.True(cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*) FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo = 'DESEMB' AND m.componente = 'FONDEO_BANCO' AND m.cuenta_haber_id = @ban;
            """,
            new { ban = CuentaBancosId }) >= 1L);

        foreach (var codigo in new[]
                 {
                     "DOTACION_BOVEDA", "DEVOLUCION_BOVEDA", "CUOTA_SOCIO", "MULTA", "ANULACION",
                     "INVERSION", "PAGO_NOMINA", "FINANCIAMIENTO", "EXCEDENTE", "RECAUDACION_COMPUESTA"
                 })
        {
            Assert.True(cn.ExecuteScalar<long>(
                """
                SELECT COUNT(*) FROM con_matriz_contable m
                JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
                WHERE t.codigo = @codigo;
                """,
                new { codigo }) >= 1L, $"Falta regla contable sembrada para {codigo}.");
        }

        Assert.Equal(0L, cn.ExecuteScalar<long>(
            """
            SELECT COUNT(*) FROM con_matriz_contable m
            JOIN tes_tipo_transaccion t ON t.tipo_id = m.tipo_id
            WHERE t.codigo = 'COMPENSACION_CARGOS';
            """));
    }

    [Fact]
    public void EsquemaV17_ColumnasDocumentalesPartialUniqueReversoYCandadosFuncionan()
    {
        using var cn = AbrirConexion();

        static HashSet<string> ColumnasDe(SqliteConnection c, string tabla) =>
            c.Query<string>($"SELECT name FROM pragma_table_info('{tabla}');")
                .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("archivo_id", ColumnasDe(cn, "per_socio_estado_hist"));
        Assert.Contains("archivo_id", ColumnasDe(cn, "aho_bloqueo_ahorro"));
        Assert.Contains("solicitud_archivo_id", ColumnasDe(cn, "per_verificacion_vinculo"));
        var colsIncidente = ColumnasDe(cn, "aud_incidente_seguridad");
        Assert.Contains("medidas_correctivas", colsIncidente);
        Assert.Contains("cerrado", colsIncidente);

        // Partial unique en revierte_asiento_id: un borrador ANULADO permite un segundo REVERSO activo.
        var ejId = Guid.CreateVersion7().ToString("D");
        var perId = Guid.CreateVersion7().ToString("D");
        var origId = Guid.CreateVersion7().ToString("D");
        var rev1Id = Guid.CreateVersion7().ToString("D");
        var rev2Id = Guid.CreateVersion7().ToString("D");
        var rev3Id = Guid.CreateVersion7().ToString("D");
        var hash = new string('a', 64);
        var sys = SesionActual.UsuarioSistemaId.ToString("D");
        var sesSys = SemillaContablePrueba.SesionSistemaId.ToString("D");

        SesionDePrueba = SemillaContablePrueba.SesionSistemaId;
        var personaApr = Guid.CreateVersion7().ToString("D");
        var userApr = Guid.CreateVersion7().ToString("D");
        var sesAprId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@ejId, 2026, 'ABIERTO');
            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@perId, @ejId, 11, 'ABIERTO');
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en)
            VALUES (@pApr, 'N', 'C', '1799887766', 'Aprobador', 'Contable', '1988-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@uApr, @pApr, 'aprob.ola1', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesApr, @uApr, '2026-11-26T00:00:00.000Z', '127.0.0.1', 'Test', 'EXITO', @hash);
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @origId, 'ASI-ORIG-1', @perId, '2026-11-26', 'DIARIO', 'MANUAL', 'Asiento original',
                1000, 1000, 'BORRADOR', @sys, @hash
            );
            INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber)
            VALUES (@d1, @origId, @ctaEf, 1000, 0),
                   (@d2, @origId, @ctaAho, 0, 1000);
            """,
            new
            {
                ejId,
                perId,
                pApr = personaApr,
                uApr = userApr,
                sesApr = sesAprId.ToString("D"),
                origId,
                d1 = Guid.CreateVersion7().ToString("D"),
                d2 = Guid.CreateVersion7().ToString("D"),
                ctaEf = CuentaEfectivoId,
                ctaAho = CuentaAhorroId,
                sys,
                hash,
            });

        SesionDePrueba = sesAprId;
        cn.Execute(
            """
            UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = @uApr WHERE asiento_id = @origId;
            """,
            new { uApr = userApr, origId });

        SesionDePrueba = SemillaContablePrueba.SesionSistemaId;
        cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro
            ) VALUES (
                @rev1Id, 'ASI-REV-1', @perId, '2026-11-26', 'REVERSO', 'MANUAL', 'Reverso 1',
                1000, 1000, 'BORRADOR', @origId, 'Error', @sys, @hash
            );
            UPDATE con_asiento_contable SET estado = 'ANULADO' WHERE asiento_id = @rev1Id;
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro
            ) VALUES (
                @rev2Id, 'ASI-REV-2', @perId, '2026-11-26', 'REVERSO', 'MANUAL', 'Reverso 2 válido',
                1000, 1000, 'BORRADOR', @origId, 'Segundo intento válido', @sys, @hash
            );
            """,
            new { perId, origId, rev1Id, rev2Id, sys, hash });

        Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro
            ) VALUES (
                @rev3Id, 'ASI-REV-3', @perId, '2026-11-26', 'REVERSO', 'MANUAL', 'Reverso duplicado',
                1000, 1000, 'BORRADOR', @origId, 'Duplicado activo', @sys, @hash
            );
            """,
            new { rev3Id, perId, origId, sys, hash }));

        // Incidente cerrado no puede modificarse, solicitud respondida queda congelada y rep_reporte_emitido bloquea v1 duplicado y mutación de envio/acuse.
        var incId = Guid.CreateVersion7().ToString("D");
        var rep1Id = Guid.CreateVersion7().ToString("D");
        var rep2Id = Guid.CreateVersion7().ToString("D");
        var socioId = Guid.CreateVersion7().ToString("D");
        var solDatId = Guid.CreateVersion7().ToString("D");

        cn.Execute(
            """
            INSERT INTO aud_incidente_seguridad (
                incidente_id, detectado, tipo, afecta_datos_personales, titulares_afectados, medidas, medidas_correctivas, cerrado
            ) VALUES (
                @incId, '2026-11-26T10:00:00.000Z', 'FUGA', 1, 2, 'Contención', 'Rotación de claves', 1
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @pApr, 'SOC-OLA1-01', '2026-01-01', 'ACTIVO', 0);
            INSERT INTO aud_solicitud_derecho_datos (
                solicitud_derecho_id, socio_id, derecho, recibida, fecha_limite, respondida, resultado
            ) VALUES (
                @solDatId, @socioId, 'ACCESO', '2026-11-20T10:00:00.000Z', '2026-12-05', '2026-11-25T10:00:00.000Z', 'ATENDIDA'
            );
            INSERT INTO rep_reporte_emitido (
                reporte_emitido_id, clase, tipo, estructura_id, periodo_contable_id, fecha_corte,
                version, reemplaza_emision_id, generado, elaborado_por, registros, es_carga_inicial, estado
            ) VALUES (
                @rep1Id, 'NORMATIVO', 'ESTRUCTURA', '78b52766-7f50-5f7e-8858-eb95f6993a9b', @perId, '2026-11-30',
                1, NULL, '2026-11-26T10:00:00.000Z', @sys, 10, 0, 'GENERADO'
            );
            UPDATE rep_reporte_emitido SET estado = 'VALIDADO' WHERE reporte_emitido_id = @rep1Id;
            UPDATE rep_reporte_emitido SET estado = 'ENVIADO', enviado = '2026-11-26T12:00:00.000Z' WHERE reporte_emitido_id = @rep1Id;
            UPDATE rep_reporte_emitido SET estado = 'ACEPTADO', acuse_recibo = 'ACUSE-01' WHERE reporte_emitido_id = @rep1Id;
            """,
            new { incId, socioId, pApr = personaApr, solDatId, rep1Id, perId, sys });

        Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aud_incidente_seguridad SET medidas = 'Alterado' WHERE incidente_id = @incId;",
            new { incId }));
        Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE aud_solicitud_derecho_datos SET resultado = 'NEGADA' WHERE solicitud_derecho_id = @solDatId;",
            new { solDatId }));
        Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE rep_reporte_emitido SET enviado = '2026-11-27T12:00:00.000Z' WHERE reporte_emitido_id = @rep1Id;",
            new { rep1Id }));
        Assert.Throws<SqliteException>(() => cn.Execute(
            "UPDATE rep_reporte_emitido SET acuse_recibo = 'ACUSE-02' WHERE reporte_emitido_id = @rep1Id;",
            new { rep1Id }));
        Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO rep_reporte_emitido (
                reporte_emitido_id, clase, tipo, estructura_id, periodo_contable_id, fecha_corte,
                version, reemplaza_emision_id, generado, elaborado_por, registros, es_carga_inicial, estado
            ) VALUES (
                @rep2Id, 'NORMATIVO', 'ESTRUCTURA', '78b52766-7f50-5f7e-8858-eb95f6993a9b', @perId, '2026-11-30',
                1, NULL, '2026-11-26T11:00:00.000Z', @sys, 10, 0, 'GENERADO'
            );
            UPDATE rep_reporte_emitido SET estado = 'VALIDADO' WHERE reporte_emitido_id = @rep2Id;
            """,
            new { rep2Id, perId, sys }));
    }

    [Fact]
    public void Migracion017_DesdeCopiaV16ConEscalaAntigua_MigraCorregidoA17()
    {
        var asm = typeof(ActualizadorBase).Assembly;
        using var stream = asm.GetManifestResourceStream("SICAFIN.Migraciones.RemediacionOla1IntegridadYSemilla.sql");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!);
        var sql017 = reader.ReadToEnd();

        using var streamEsquema = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.schema.sql");
        using var streamSemilla = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.semilla.sql");
        Assert.NotNull(streamEsquema);
        Assert.NotNull(streamSemilla);
        using var rEsq = new StreamReader(streamEsquema!);
        using var rSem = new StreamReader(streamSemilla!);
        var sqlV17 = rEsq.ReadToEnd();
        var sqlV16 = ConstruirEsquemaV16DesdeActual(sqlV17);
        var seedV17 = rSem.ReadToEnd();
        var seedV16 = seedV17.Replace(
            "INSERT INTO con_matriz_contable (matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id, vigente_desde, registrado_en) VALUES ('01920000-0000-7000-8000-00000000c101', '65a22a78-da7b-5e77-8489-6456ac1f05ef', 'CAPITAL', NULL, NULL, NULL, '27b70578-b359-529a-ba71-b7841e92c041', '27b70578-b359-529a-ba71-b7841e92c041', '2023-01-01', '2026-12-04T00:00:00.000Z');",
            string.Empty,
            StringComparison.Ordinal);

        var rutaV16 = Path.Combine(CarpetaTemporal, "v16-para-v17.db");
        const string clave = "ClaveMigracion017#2026!";
        FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(rutaV16, clave, sqlV16, seedV16, versionEsquema: 16);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaV16, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna },
            static () => SemillaContablePrueba.SesionSistemaId);

        using (var exclusion = fabrica.AdquirirExclusionMantenimiento())
        using (var cn = fabrica.AbrirDuranteExclusion(exclusion))
        {
            using (var cmdFkOff = cn.CreateCommand())
            {
                cmdFkOff.CommandText = "PRAGMA foreign_keys = OFF;";
                cmdFkOff.ExecuteNonQuery();
            }

            cn.Execute("DROP TRIGGER IF EXISTS trg_cre_tasa_maxima__versionado;");
            cn.Execute("UPDATE cre_tasa_maxima SET tasa_efectiva_maxima = tasa_efectiva_maxima * 100;");
            cn.Execute("CREATE TRIGGER trg_cre_tasa_maxima__versionado BEFORE UPDATE OF tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en ON cre_tasa_maxima BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cre_tasa_maxima: version inmutable; cerrar vigente_hasta y crear una nueva'); END;");

            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(sql017, transaction: tx);
            cn.Execute("PRAGMA user_version = 17;", transaction: tx);
            tx.Commit();
        }

        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using var cnVerif = fabrica.Abrir();
        Assert.Equal(167_700L, cnVerif.ExecuteScalar<long>(
            "SELECT tasa_efectiva_maxima FROM cre_tasa_maxima WHERE tasa_maxima_id = 'c0e3074c-6699-58b1-ab46-7dcb6de0bdcd';"));
    }

    private static string ConstruirEsquemaV16DesdeActual(string sql)
    {
        var sinLf = sql.Replace("\r\n", "\n", StringComparison.Ordinal);
        return sinLf
            .Replace("    solicitud_archivo_id TEXT CHECK (solicitud_archivo_id IS NULL OR length(solicitud_archivo_id) = 36),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (solicitud_archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n", string.Empty, StringComparison.Ordinal)
            .Replace("    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    revierte_asiento_id TEXT CHECK (length(revierte_asiento_id) = 36),\n", "    revierte_asiento_id TEXT UNIQUE CHECK (length(revierte_asiento_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    medidas_correctivas TEXT CHECK (medidas_correctivas IS NULL OR (length(trim(medidas_correctivas)) > 0 AND length(medidas_correctivas) <= 2000)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    cerrado INTEGER NOT NULL DEFAULT 0 CHECK (cerrado IN (0, 1)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__solicitud_archivo_id ON per_verificacion_vinculo (solicitud_archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__certificado_por_usuario_id ON per_verificacion_vinculo (certificado_por_usuario_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_socio_estado_hist__archivo_id ON per_socio_estado_hist (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_aho_bloqueo_ahorro__archivo_id ON aho_bloqueo_ahorro (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_con_asiento_contable__revierte_activo ON con_asiento_contable (revierte_asiento_id) WHERE revierte_asiento_id IS NOT NULL AND estado <> 'ANULADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_rep_reporte_emitido__version_inicial ON rep_reporte_emitido (clase, tipo, COALESCE(estructura_id, ''), COALESCE(tipo_estado, ''), COALESCE(obligacion_id, ''), periodo_contable_id, fecha_corte) WHERE reemplaza_emision_id IS NULL AND estado <> 'GENERADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', NEW.solicitud_archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id", ", 'certificado_por', NEW.certificado_por", StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', OLD.solicitud_archivo_id, 'certificado_por', OLD.certificado_por, 'certificado_por_usuario_id', OLD.certificado_por_usuario_id", ", 'certificado_por', OLD.certificado_por", StringComparison.Ordinal)
            .Replace("'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id", "'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id", StringComparison.Ordinal)
            .Replace("'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'archivo_id', OLD.archivo_id", "'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', NEW.levantamiento_numero, 'archivo_id', NEW.archivo_id", "'levantamiento_numero', NEW.levantamiento_numero", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', OLD.levantamiento_numero, 'archivo_id', OLD.archivo_id", "'levantamiento_numero', OLD.levantamiento_numero", StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', NEW.medidas_correctivas, 'cerrado', NEW.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', OLD.medidas_correctivas, 'cerrado', OLD.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", solicitud_archivo_id, certificado_por, certificado_por_usuario_id,", ", certificado_por,", StringComparison.Ordinal)
            .Replace(", resolucion_id, autorizacion_id, archivo_id ", ", resolucion_id ", StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_incidente_seguridad__inmutable_cerrado BEFORE UPDATE ON aud_incidente_seguridad\nWHEN OLD.cerrado = 1\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_incidente_seguridad: un incidente cerrado es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_solicitud_derecho_datos__respuesta_congelada BEFORE UPDATE OF respondida, resultado ON aud_solicitud_derecho_datos\nWHEN OLD.respondida IS NOT NULL\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_derecho_datos: una solicitud ya respondida no puede modificarse'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__envio_congelado BEFORE UPDATE OF enviado ON rep_reporte_emitido\nWHEN OLD.enviado IS NOT NULL AND NEW.enviado IS NOT OLD.enviado\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el registro de envio ya fue fijado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__acuse_congelado BEFORE UPDATE OF acuse_recibo, acuse_archivo_id ON rep_reporte_emitido\nWHEN OLD.acuse_recibo IS NOT NULL AND (NEW.acuse_recibo IS NOT OLD.acuse_recibo OR NEW.acuse_archivo_id IS NOT OLD.acuse_archivo_id)\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el acuse de recibo ya fue registrado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("WHEN (NEW.cuenta_debe_id = NEW.cuenta_haber_id\n      AND NOT ((SELECT codigo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) = 'TRANSF_AHO' AND NEW.componente = 'CAPITAL'))", "WHEN NEW.cuenta_debe_id = NEW.cuenta_haber_id", StringComparison.Ordinal);
    }
}
