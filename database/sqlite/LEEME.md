# Modelo físico SQLite — Caja de ahorro / caja comunal

Esquema definitivo (`PRAGMA user_version = 2`, `PRAGMA application_id = 1129463873`, `PRAGMA auto_vacuum = INCREMENTAL`) · Generado desde el [diccionario de datos](../diccionario-datos-caja-ahorro.xlsx).

## Resumen verificado en `caja-inicial.db`

| Componente | Cifra verificada | Detalle técnico |
|---|---|---|
| Tablas | **181** | Todas `STRICT`; **24 `WITHOUT ROWID`** en tablas de clave compuesta (`aud_suplencia_rol` y `reg_feriado` son `STRICT`) |
| Vistas | **27** | Operativas, contables, normativas, conciliación de ahorro (`v_aho_conciliacion_saldos`), auditoría y alertas |
| Disparadores | **954** | Reglas de negocio, validación contextual de `con_matriz_contable`, coherencia `vigente_desde >= reg_norma.vigente_desde` en `reg_parametro_normativo`, suplencia temporal (`SEPS-2025-0174` Art. 25, opción `a` sin aprobación previa, días hábiles descontando `reg_feriado` versionado, cierre atómico y tope legal `<= 30`), blindaje integral de cuenta `sistema` e inmutabilidad de `nombre_usuario`, sesiones activas `EXITO` con `fin IS NULL` y `huella_token` (`aud_sesion_usuario`), turnos de caja inmutables al cierre, no eliminación de `cre_credito`, máquinas de estados (`BEFORE INSERT` y transiciones), vinculación actor `ACTIVO` ↔ sesión (`ctx_sesion()`), guardas de origen (`AUTOMATICO`), inmutabilidad, privacidad y bitácora |
| Índices explícitos | **358** | **354** de consulta + **3** únicos parciales vigentes (`WHERE vigente_hasta IS NULL`) + **1** único contextual con `COALESCE` en `con_matriz_contable` |
| Bitácora inicial | **553** | Eventos encadenados iniciales en `aud_bitacora_auditoria` sin secretos (`hash_clave`) ni PII cruda |
| Filas semilla | **1107** | **554** filas maestras (`88` cuentas base CUC SEPS, obligaciones/cuadres, tasas BCE, `23` incompatibilidades, `22` días de descanso 2026–2027 en `reg_feriado` calculados por el Código del Trabajo Art. 65, normas `JPRF-T-2025-0158`, `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345`, `SEPS-IGT-2025-0100` y parámetros PLA) + **553** eventos iniciales de bitácora |

## 1. Archivos y orden de ejecución

El esquema SQL versionado constituye la única fuente física de verdad del modelo de datos (`database/sqlite/`). No se edita manualmente ni se gestiona mediante migraciones generadas por Entity Framework Core.

| Archivo | Contenido | Cuándo se ejecuta |
|---|---|---|
| `00_pragmas.sql` | `foreign_keys`, `WAL`, `synchronous=FULL`, `busy_timeout`, `recursive_triggers=OFF` | **En cada conexión abierta** |
| `01_tablas.sql` | 181 tablas `STRICT` con tipos, `NOT NULL`, claves, `CHECK` y claves foráneas | Al inicializar la base |
| `02_indices.sql` | 358 índices explícitos (354 de consulta, 3 únicos parciales vigentes y 1 único contextual en `con_matriz_contable`) | Al inicializar la base |
| `03_disparadores.sql` | 954 disparadores de negocio, validación contextual de matriz contable, coherencia de vigencias normativas, suplencia temporal Art. 25 (opción `a`, `reg_feriado` versionado, cierre atómico y tope `<= 30`), blindaje integral `sistema`, sesiones activas (`huella_token`, `EXITO`, `fin IS NULL`), turnos de caja, no eliminación de `cre_credito`, ciclo de vida, actor-sesión, origen `AUTOMATICO`, segregación y bitácora | Al inicializar la base |
| `04_vistas.sql` | 27 vistas operativas, contables, de control, conciliación e indicadores | Al inicializar la base |
| `05_semilla.sql` | Jerarquía normativa (`JPRF-T-2025-0158` vigente `2025-07-29`, `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`, `SEPS-2022-0194` `RO 4S 117`, `0345`, `0100`), parámetros (`DIAS_TERMINO`, PLA A/B/C), `reg_feriado`, tasas BCE, CUC base, obligaciones `rep_*` | Una vez en transacción inicial |
| `06_consultas_reportes_basicos.sql` | Consultas parametrizadas (`:corte`, `:desde`, `:cuenta`) de estados básicos y flujo de efectivo | Ejecutadas en tiempo de consulta |
| `schema_completo.sql` | Concatenación de `01_tablas.sql` a `04_vistas.sql` | Alternativa de despliegue inicial |
| `caja-inicial.db` | Base construida con semilla sin cifrar (`auto_vacuum = INCREMENTAL`) | Inspección y copias de prueba |

### Cobertura funcional de vistas y disparadores

- **Vistas de control y cumplimiento (`27` en total):** saldo disponible y conciliación de ahorros (`v_aho_saldo_disponible`, `v_aho_conciliacion_saldos`, `v_pla_tope_resu`), transacciones sin respaldo contable (`v_tes_no_contabilizadas`), cadena criptográfica de auditoría (`v_aud_cadena_rota`), cuadre de captaciones D01 contra la cuenta 2101 (`v_rep_cuadre_d01`), arqueos pendientes sin asiento aprobado (`v_tes_arqueo_pendiente`), requisitos y composición de órganos según grupo (`v_gob_requisitos_pendientes`, `v_gob_composicion_organos`), vigencia de parámetros (`v_reg_parametro_vigente`), vencimientos (`v_rep_vencimiento`) y alertas/castigos (`v_cre_castigo_pendiente`, `v_cre_alerta_castigo`).
- **Vistas contables y de cartera:** diario general, mayor general, sumas y saldos, saldos al corte (`v_con_saldo_cuenta_corte`, excluyendo `CIERRE` en grupos `4`/`5` y preservando `6`/`7`), flujo de efectivo depurado (`v_con_flujo_efectivo`), presupuesto contra real, plan de cuentas jerárquico y ancestros recursivos (`v_con_cuenta_ancestro`), movimiento por cuenta (base de los reportes básicos), saldo diario de ahorro por `secuencia_movimiento`, cobertura de provisiones, indicadores al corte y totales de rol de pagos.
- **Disparadores (`954` en total):** garantizan escritura exclusiva bajo sesión activa `EXITO` con `fin IS NULL` (`ctx_sesion()`), inmutabilidad de `aud_usuario.nombre_usuario` para todos los usuarios, inmutabilidad integral sobre la cuenta técnica `sistema` (`4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`), sesión técnica sembrada única (`01920000-0000-7000-8000-000000000001`, con `huella_token IS NULL`, sin nuevas sesiones ni cierre), `huella_token` SHA-256 única e inmutable de token aleatorio ≥256 bits distinta de `sesion_usuario_id` en sesiones humanas `EXITO`, inmutabilidad de `aud_sesion_usuario.resultado`, cierre único `fin` (`NULL -> fecha`), sesiones `EXITO` exclusivas para usuarios `ACTIVO` sin `fecha_baja`, vinculación obligatoria de las `27` columnas de actor al momento del hecho con el usuario `ACTIVO` de la sesión activa (`36` disparadores `__actor_sesion_*`, excluyendo columnas de asignación), encadenamiento SHA-256 sin secretos ni PII cruda en bitácora, reglas de modificación (`E`, `V`, `I`, `C`), estados iniciales cerrados `BEFORE INSERT` y máquinas de estados (incluida **ES-14**), suplencia temporal (opción `a` sin aprobación previa obligatoria, días hábiles descontando `reg_feriado` versionado sin duplicados vigentes ni reapertura de cierre, cierre atómico de rol y tope normativo `PLAZO_SUPLENCIA_OC <= 30` como excepción deliberada a `DEC-78`), protección de saldos de ahorro (`aho_saldo_componente`), secuencia monotónica de movimientos, contabilización atómica, partida doble, reversos espejo, turnos de caja inmutables al cierre y únicos abiertos por caja/cajero también en `UPDATE`, no eliminación de `cre_credito`, bloqueo `BEFORE INSERT` de `origen = 'AUTOMATICO'` restringido por `usuario_id` fijo de `sistema`, segregación `R-05` en asientos manuales, bloqueo `Art. 316` CUC (`DEC-51`/`53`/`57`), tasas máximas *fail-closed* al desembolsar (incluyendo cambio de `producto_id`) y requisitos por grupo.

## 2. Decisiones de diseño (ADR) del esquema

**ADR-01 · Una caja por archivo, un solo proceso escritor.** SQLite admite un único escritor concurrente. El archivo cifrado `caja.db` reside exclusivamente en el equipo principal y únicamente el servicio local `SICAFIN.Servicio` lo abre; las estaciones de trabajo (hasta 5 usuarios concurrentes en la red local) consumen servicios gRPC sobre TLS en el puerto 5443 sin abrir el archivo ni acceder por carpetas compartidas SMB. La migración hacia PostgreSQL se rige únicamente por el criterio objetivo unificado de la **sección 6**.

**ADR-02 · Prefijo por módulo.** Al carecer SQLite de esquemas nominales, cada tabla utiliza un prefijo de módulo que se corresponde directamente con un esquema lógico en PostgreSQL:

| Prefijo | Módulo | Prefijo | Módulo |
|---|---|---|---|
| `cmp_` | Elementos compartidos | `cre_` | Crédito |
| `reg_` | Entidad y regulación | `tes_` | Caja y tesorería |
| `gob_` | Gobierno y actas | `con_` | Contabilidad |
| `per_` | Personas y roles | `aud_` | Auditoría y seguridad |
| `aho_` | Ahorros | `pla_` | Prevención de lavado |
| | | `rep_` | Reportes |

**ADR-03 · Dominios del diccionario y tipos físicos SQLite.**

| Dominio | Tipo SQLite | Regla física aplicada |
|---|---|---|
| `ID` | `TEXT` | UUIDv7 de 36 caracteres en minúsculas (`Guid.CreateVersion7()`) |
| `CODIGO` | `TEXT` | **174 listas de valores** cerradas mediante `CHECK (… IN (…))` |
| `TEXTO` | `TEXT` | Longitud acotada por `CHECK`; obligatorio exige `length(trim(x)) > 0` |
| `MONTO` | `INTEGER` | **Centavos de dólar** (`USD 1.234,56 = 123456`). Prohibido `REAL` o `decimal` directo |
| `TASA` | `INTEGER` | **Millonésimas** (`16,77 % = 16770000`). Porcentajes en centésimas según `unidad` |
| `ENTERO` | `INTEGER` | Entero no negativo (`>= 0`) |
| `FECHA` | `TEXT` | Formato `AAAA-MM-DD` validado con `date(x) IS x` |
| `FECHAHORA` | `TEXT` | ISO-8601 en UTC con sufijo `Z`, validado con `strftime` |
| `LOGICO` | `INTEGER` | Booleano estricto `IN (0, 1)` |
| `HUELLA` | `TEXT` | Resumen SHA-256 en hexadecimal de 64 caracteres |

*Excepción documentada:* `aud_bitacora_auditoria.evento_id` y las cotas `evento_desde` / `evento_hasta` de `aud_sello_bitacora` son `INTEGER AUTOINCREMENT` para asegurar orden estricto e irrepetibilidad en la cadena de auditoría.

**ADR-04 · Obligatoriedad y valores por defecto.** Todo atributo obligatorio lleva `NOT NULL`. Las columnas condicionales admiten `NULL` con restricciones `CHECK` cruzadas cuando procede. Todo texto tiene límite explícito (`200` caracteres por defecto, `2.000` en textos extensos, `15` cédula, `13` RUC, `32` número de operación); montos admiten 15 dígitos con 2 decimales y tasas 9 con 6. La base de interés usa días reales sobre factor `360` (`BASE_DIAS_ANIO`).

**ADR-05 · Claves foráneas e indexación.** Todas las claves foráneas declaran `ON UPDATE RESTRICT ON DELETE RESTRICT` (12 claves foráneas diferibles `DEFERRABLE INITIALLY DEFERRED` en 9 tablas: ciclo producto ↔ evaluación de riesgo, bitácora y 7 claves foráneas autorreferenciales). Todas las claves foráneas que no encabezan una clave primaria cuentan con índice explícito en `02_indices.sql`.

**ADR-06 · Reglas de modificación en disparadores.** Las invariantes viven en la base de datos para proteger los datos ante cualquier escritura:

| Regla | Comportamiento físico en disparadores |
|---|---|
| **E** editable | Permite actualización; registra valor anterior y nuevo en bitácora |
| **V** versionado | Prohíbe `DELETE`; solo permite cerrar `vigente_hasta` una vez sin solapar vigencias |
| **I** solo inserción | Prohíbe `DELETE`; `UPDATE` restringido a columnas de transición permitidas |
| **C** congelado | Prohíbe `DELETE`; editable solo mientras el período contable está `ABIERTO` |

**ADR-07 · Bitácora encadenada en la base.** Cada `INSERT`, `UPDATE` y `DELETE` sobre las tablas de negocio inserta un evento en `aud_bitacora_auditoria` con el JSON anterior, el JSON nuevo y `hash_actual = sha256(hash_anterior | fecha_hora_utc | tabla | registro_id | accion | valor_anterior | valor_nuevo)`.

**ADR-08 · Concurrencia.** Toda transacción de escritura ejecuta `BEGIN IMMEDIATE … COMMIT`. Las validaciones agregadas (5 % de depósitos, 5 % de activos, tope RESU en 30 días, formulario de licitud desde USD 5.000, efectivo máximo de USD 10.000) leen y escriben dentro del mismo bloqueo inmediato serializado sin condiciones de carrera.

**ADR-09 · Credenciales con Argon2id.** `aud_usuario.hash_clave` almacena exclusivamente resúmenes en formato PHC (`$argon2id$v=19$m=…,t=…,p=…$sal$hash`), validados por `CHECK`.

### Configuración del esquema (`SCRUM-82`)

1. **Versionado sin bloqueo en catálogos y productos:** `cmp_producto_financiero` (máquina de estados **ES-14** mediante `trg_cmp_producto_financiero__estado`), `reg_norma` y `con_plan_cuenta` permiten cerrar `vigente_hasta` e insertar nuevas versiones vigentes del mismo código o número mediante los **3 índices únicos parciales**:
   - `uq_cmp_producto_financiero_codigo_vigente` sobre `cmp_producto_financiero (codigo) WHERE vigente_hasta IS NULL`
   - `uq_reg_norma_numero_vigente` sobre `reg_norma (numero) WHERE vigente_hasta IS NULL`
   - `uq_con_plan_cuenta_codigo_vigente` sobre `con_plan_cuenta (codigo) WHERE vigente_hasta IS NULL`
2. **Segregación `R-05` diferenciada por origen y control estricto de `sistema` y sesiones:** `con_asiento_contable.origen` (`AUTOMATICO` | `MANUAL`) permite contabilización automática atómica sin bloqueo mutuo cuando `elaborado_por = aprobado_por`, restringida por el disparador `BEFORE INSERT` `trg_con_asiento_contable__origen_automatico_sistema` exclusivamente al `usuario_id` fijo de `sistema` (`4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`, nunca por `nombre_usuario`), y exige segunda persona en asientos `MANUAL` si `reg_institucion.exige_aprobacion_asiento = 1`. El usuario técnico `sistema` se siembra `ACTIVO` (sin `fecha_baja`) con `hash_clave` Argon2id nulo/no verificable para operar exclusivamente procesos internos (`SCRUM-31` rechaza cuentas técnicas no humanas en `IniciarSesion`), mientras `trg_aud_usuario__nombre_usuario_inmutable` hace inmutable `nombre_usuario` para todos los usuarios, `trg_aud_usuario__sistema_inmutable` impide actualizar `nombre_usuario`, `hash_clave`, `estado` o `fecha_baja` de `sistema`, `trg_aud_sesion_usuario__sin_sesion_nueva_sistema` prohíbe abrir sesiones nuevas de `sistema` (solo existe la sesión técnica sembrada `01920000-0000-7000-8000-000000000001`, con `huella_token IS NULL` y rechazada siempre por gRPC en `ValidadorSesion`), `trg_aud_sesion_usuario__huella_token_valida` y la restricción `UNIQUE` exigen que cada sesión humana `EXITO` persista únicamente la huella SHA-256 (`huella_token`, inmutable y distinta de `sha256(sesion_usuario_id)`) de un token opaco aleatorio de al menos 256 bits que nunca se almacena ni registra en bitácora, y `trg_aud_sesion_usuario__cierre_unico` y `trg_aud_sesion_usuario__exito_usuario_activo` hacen inmutables `resultado` y `huella_token`, limitan el cierre `fin` a una sola transición `NULL -> fecha` (sin cerrar la sesión sembrada de `sistema`), impiden sesiones `EXITO` sobre usuarios no activos y exigen usuario `ACTIVO` sin `fecha_baja` en los `36` disparadores `__actor_sesion_*`. Asimismo, se homologan al español técnico (`DEC-06`) `aud_usuario.nombre_usuario`, `aud_usuario.segundo_factor_activo`, `reg_institucion.correo_electronico`, `cre_analisis_credito.puntaje_*` (objeto de valor compuesto `AnalisisCredito.puntaje : Evaluacion5C`) y `cre_consulta_buro.puntaje`. Disparadores `BEFORE INSERT` impiden saltar el estado inicial en `con_asiento_contable`, `cre_informe_calificacion`, `rep_reporte_emitido` y `aud_solicitud_aprobacion`.
3. **Verificación de bitácora sin exposición de secretos ni PII (`RGLOPDP Art. 9`):** `v_aud_cadena_rota` recalcula `sha256(...)`; los disparadores excluyen `hash_clave` (`clave_modificada`), enmascaran campos reservados `pla_*` y sustituyen PII cruda de `per_persona*` por huellas. `aud_sello_bitacora` protege `evento_hasta` y `archivo_id` archivado.
4. **Control paramétrico de grupo y tasas BCE *fail-closed*:** `reg_grupo_caja.regimen_prevencion` referencia por clave foránea única a `reg_norma` (`SEPS-2025-0174` para `G1`/`G2`, y `JPRF-T-2025-0158` para `G3` como simplificación de clave única —ya que `JPRF-T-2025-0158` rige para grupos 1 a 3 desde `2025-07-29`, `SEPS-2025-0174` añade especificidades para grupos 1 y 2 y sus valores se toman en grupo 3 «por aplicación de referencia» conforme a `DEC-91`, pues `SEPS-IGT-IGS-IGJ-INR-INSESF-INGINT-2026-0119` Art. 2 excluye cajas y `SEPS-IGT-INR-INGINT-2021-0038` `RO 3S 410` cubre la calificación del oficial de cumplimiento—), `DIA_LIMITE_NO_REPORTE` rige en unidad `DIAS_TERMINO` (`10` días término), y los disparadores `trg_cre_credito__tasa_maxima_*` rechazan todo desembolso si no existe tope vigente en `cre_tasa_maxima` o `tasa_maxima_aplicada` es nula. `cre_tasa_maxima` se actualiza cada mes con la publicación oficial del Banco Central del Ecuador (BCE), cerrando `vigente_hasta` en la versión anterior e insertando la nueva versión vigente sin modificar el esquema.
5. **Integridad de ahorros, idempotencia y CUC:** `aho_saldo_componente` exige respaldo en `aho_movimiento_ahorro` ordenado por `secuencia_movimiento`, `v_aho_conciliacion_saldos` verifica cero diferencias, `aud_comando_procesado` y `aud_ejecucion_proceso` sostienen idempotencia y reanudación batch, y `con_plan_cuenta` siembra las **88** cuentas base adoptadas por decisión de diseño (`DEC-45`) del Catálogo Único de Cuentas expedido por la **Resolución No. SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194** (`RO 4S 117 de 01/08/2022`, vigente desde `01/01/2023`; `Leyes/CUC-2023.md`, prevaleciendo la versión post-`0345`) con bloqueo `Art. 316` (`DEC-51`/`53`/`57`).
6. **Fechas de negocio ajustadas a Ecuador (`UTC-5`):** las vistas de corte diario emplean `date('now', '-5 hours')`.

## 3. Directrices técnicas de conexión y persistencia en .NET 10 / C# 14

```csharp
// Paquetes: Microsoft.Data.Sqlite.Core (10.0.15) + SQLite3MC.PCLRaw.bundle (2.7.1, MIT; ADR-031)
public static SqliteConnection Abrir(string ruta, string clave)
{
    var csb = new SqliteConnectionStringBuilder
    {
        DataSource = $"file:{ruta.Replace('\\', '/')}?cipher=sqlcipher&legacy=4",
        Mode = SqliteOpenMode.ReadWrite,
        Password = clave,
        Pooling = false // Evita arrastre de estado/sesión entre llamadas; si se habilita pool, limpiar AsyncLocal estrictamente
    };

    var cn = new SqliteConnection(csb.ToString());
    cn.Open();

    // Funciones escalares requeridas por disparadores y v_aud_cadena_rota
    cn.CreateFunction("sha256", (string s) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s))), isDeterministic: true);
    cn.CreateFunction("ctx_sesion", () => SesionContexto.IdActual?.ToString());

    foreach (var linea in File.ReadAllLines("00_pragmas.sql"))
    {
        var sql = linea.Split("--", 2)[0].Trim();
        if (sql.Length > 0)
        {
            using var cmd = new SqliteCommand(sql, cn);
            cmd.ExecuteNonQuery();
        }
    }

    return cn;
}

// Escritura obligatoria dentro de UnidadDeTrabajo (nunca DEFERRED):
using var tx = cn.BeginTransaction(deferred: false); // Emite BEGIN IMMEDIATE
// ... los repositorios ejecutan su SQL con Dapper sobre (cn, tx): inserciones y actualizaciones ...
tx.Commit();
```

### Reglas obligatorias de implementación en .NET

1. **Aislamiento de sesión (`ctx_sesion()`):** configurar `Pooling=False` en `SqliteConnectionStringBuilder` o implementar limpieza estricta basada en `AsyncLocal<Guid?>` (restablecimiento determinista en `finally`/`DisposeAsync`) para garantizar que ninguna conexión reutilizada herede la identidad de otra operación. La carga inicial (`05_semilla.sql`) y la carga de apertura utilizan la sesión de sistema `01920000-0000-7000-8000-000000000001`.
2. **Transacciones explícitas `BEGIN IMMEDIATE`:** `UnidadDeTrabajo` inicia toda transacción de escritura mediante `BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE`), evitando transacciones `DEFERRED` que provocan errores `SQLITE_BUSY` irrecuperables al escalar de lectura a escritura.
3. **Acceso a datos con Dapper (`ADR-035`):** los repositorios de cada raíz de agregado ejecutan su SQL con Dapper sobre la conexión y la transacción de `UnidadDeTrabajo`, con manejadores de tipo comunes que respetan los formatos de este esquema (`Guid` en minúsculas, `FECHA` como `AAAA-MM-DD`, `FECHAHORA` en UTC con sufijo `Z`, `MONTO` y `TASA` como enteros).
4. **Identificadores y dinero:** claves generadas con `Guid.CreateVersion7()` en minúsculas; montos en `long` (centavos) y tasas en `long` (millonésimas). Todo cálculo intermedio en `decimal` aplica explícitamente `MidpointRounding.AwayFromZero` antes de su conversión a centavos `long`.
5. **Consecutivos sin saltos:** serie por contador incrementada mediante `UPDATE … RETURNING` dentro de la misma transacción `BEGIN IMMEDIATE`.
6. **Custodia de clave SQLite3 Multiple Ciphers (`ADR-031`):** el servicio recibe la clave desde configuración protegida en el servidor mediante DPAPI (`CurrentUser` bajo cuenta dedicada del servicio) y mantiene clave de recuperación dividida en dos custodios con rotación `PRAGMA cipher='sqlcipher'; PRAGMA legacy=4; PRAGMA rekey='…';` (piso mínimo obligatorio `>= 2.7.1`). Al crear una base cifrada nueva, `PRAGMA auto_vacuum = INCREMENTAL; VACUUM;` se ejecuta después de crear el esquema.
7. **Verificación automatizada de reglas de base:** las pruebas de integración en `tests/SICAFIN.Pruebas` operan sobre copias temporales de `caja-inicial.db` validando los rechazos de disparadores traducidos a códigos funcionales estables y la integridad continua de `v_aud_cadena_rota`.

### Pruebas del esquema

Las pruebas automatizadas del esquema (`T01` a `T11`) las crea `SCRUM-82` en el repositorio de código y la prueba de la base cifrada la crea `SCRUM-80`; ambas trabajan sobre copias temporales de `caja-inicial.db`.

## 4. Operación y respaldos cifrados seguros (`ADR-031`)

- **Respaldo en caliente cifrado:** ejecutar el respaldo mediante la API oficial **`SqliteConnection.BackupDatabase`** hacia una conexión de destino cifrada (`cipher=sqlcipher&legacy=4`, sin archivos intermedios en texto plano; se descarta `VACUUM INTO` por incompatibilidad verificada con `auto_vacuum = INCREMENTAL` en SQLite3MC).
- **Verificación obligatoria de cabecera no-plaintext:** tras cada respaldo, el proceso verifica que el archivo generado **no** comience con la cabecera ASCII de texto plano `"SQLite format 3"` en sus primeros 16 bytes, calcula su huella SHA-256 y valida la apertura cifrada antes de copiarlo al equipo de respaldo en la red local (LAN) y al medio físico externo (en V1 no existe respaldo en la nube).
- **Anclaje externo:** al cierre diario se sella la bitácora (`aud_sello_bitacora`), se imprime el `hash_raiz` y se asienta en el acta del órgano de control.
- **Salud semanal:** ejecutar `PRAGMA integrity_check` (`ok`), `PRAGMA foreign_key_check` (vacío) y `SELECT count(*) FROM v_aud_cadena_rota` (`0`).
- **Retención (`DEC-69`):** archivos contables, respaldos y prevención de lavado se conservan **10 años en físico y 15 años en digital**, sin purga mientras exista relación vigente, reclamo, investigación o litigio abierto.
- **Volumetría:** una caja del grupo 2 con 500 socios genera menos de 50.000 transacciones anuales (~300.000 eventos de bitácora), manteniendo la base en pocos gigabytes durante el horizonte de 15 años.

## 5. Atención en la carga de datos

- **Plan de cuentas, topes de tasa BCE y catálogos SEPS:** `05_semilla.sql` inicializa las **88** cuentas base adoptadas por decisión de diseño (`DEC-45`) del **Catálogo Único de Cuentas (CUC)** expedido mediante **Resolución No. SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194 de 28 de junio de 2022** (`RO 4S 117 de 01/08/2022`, vigente desde el 01/01/2023; Disposición Derogatoria sustituida por `SEPS-IGT-IGS-INSESF-INGINT-2022-0338` de 31/10/2022; reformado por `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100`; copia local en `Leyes/CUC-2023.md`), compatibles con el Art. 316 (`DEC-45`, `DEC-51`, `DEC-53`, `DEC-57`). Asimismo, `cre_tasa_maxima` contiene los topes máximos BCE vigentes desde `2026-11-01` y **se actualiza cada mes con la publicación oficial de tasas activas efectivas máximas del Banco Central del Ecuador (BCE)**, cerrando `vigente_hasta` en la versión anterior e insertando la nueva versión vigente; se incluyen obligaciones/cuadres `rep_*`, normas (`JPRF-T-2025-0158`, `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`), `reg_feriado`, roles y catálogos SEPS. Cada caja amplía sus subcuentas operativas mediante `IImportadorApertura` (CU-D16.3) desde CSV con fecha de vigencia y aprobación del contador y órgano directivo (`DEC-45`), sujeto al bloqueo físico del motor contra cuentas prohibidas por el Art. 316.
- **Calificación y provisiones (`cre_matriz_calificacion` y `cre_politica_provision`):** se inicializan con el mínimo de cada banda y sin resolución vinculada; antes de ejecutar calificaciones productivas, el órgano directivo aprueba los porcentajes mediante resolución versionada.
- **Requisitos por cargo (`reg_requisito_cargo`):** cargados según SEPS-2025-0148 Arts. 52 y 55 con vigencia desde `2025-11-20`.

## 6. Criterio unificado y ruta de migración a PostgreSQL

| Elemento en SQLite | Equivalente en PostgreSQL |
|---|---|
| Prefijo `cre_` | Esquema `cre` |
| `TEXT` UUIDv7 | `uuid` |
| `INTEGER` centavos | `bigint` (o `numeric(14,2)` en vistas) |
| Disparador de solapamiento | `EXCLUDE USING gist (clave WITH =, daterange(desde, hasta, '[]') WITH &&)` |
| `sha256()` en aplicación | `encode(digest(…, 'sha256'), 'hex')` (`pgcrypto`) |
| Segregación de ROS | `ROW LEVEL SECURITY` sobre esquema `pla` |
| Disparadores solo inserción | Además, `REVOKE UPDATE, DELETE` al rol de aplicación |
| `BEGIN IMMEDIATE` | `SERIALIZABLE` o `SELECT … FOR UPDATE` sobre la entidad raíz |

**Criterio único objetivo de migración a PostgreSQL (alineado con ADR-01 y `SCRUM-26`):** se ejecutará la migración del adaptador de persistencia hacia PostgreSQL cuando se verifique cualquiera de las siguientes condiciones objetivas:

1. Espera de bloqueo en escritura en el percentil 95 (`p95`) **superior a 500 ms de forma sostenida**;
2. Operación de **más de 5 usuarios concurrentes** contra `SICAFIN.Servicio`;
3. Necesidad operativa de **acceso de escritura fuera de la red local (LAN)**.
