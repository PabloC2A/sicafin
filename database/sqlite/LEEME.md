# Modelo físico SQLite — Caja de ahorro / caja comunal

Esquema definitivo (`PRAGMA user_version = 9`, `PRAGMA application_id = 1129463873`, `PRAGMA auto_vacuum = INCREMENTAL`) · Generado de forma reproducible desde `tools/generador-esquema/definiciones/tablas_base.json` (SSOT).

> **Alcance de versión `user_version = 4` (`DEC-101`, `SCRUM-43`, Issues `#61` y `#64`):** línea base de instalación limpia pre-piloto (`caja-inicial.db` nunca sustituye una base existente con datos). Incorpora `per_cargo_socio.resolucion_condonacion_id` (FK + índice + bitácora), `gob_resolucion_organo.materia` con `'ELECCION'`, `gob_sesion.convocatoria_numero IN (1, 2)`, y las correcciones de disparadores para doble firma en `tes_transaccion.aprobado_por` (`#64`) y cierre de rol `REPRESENTANTE_LEGAL` tras suplencia finalizada/revocada (`#61`). Cualquier base previa en `user_version < 4` entra de forma segura en `EstadoArranque.Restringido` al arrancar (`VerificacionArranque`), bloqueando escritura operativa hasta entregar la migración incremental en `SCRUM-140`.

## Resumen verificado en `caja-inicial.db`

| Componente | Cifra verificada | Detalle técnico |
|---|---|---|
| Tablas | **195** | Todas `STRICT`; **23 `WITHOUT ROWID`** en tablas de clave compuesta (`reg_fecha_operativa`, `aud_intencion_financiera`, `cre_pago_fuente`, `apo_*`, `fon_*`, `rec_*`) |
| Vistas | **29** | Operativas, contables, normativas, conciliación de ahorro (`v_aho_conciliacion_saldos`), aportaciones (`v_apo_conciliacion_saldos`) y fondos (`v_fon_conciliacion_saldos`), auditoría y alertas; cero usos de `'now'` (`ADR-036`) |
| Disparadores | **1024** | `916` **Clase I** generados (`E-DAT-001..006`, `E-SEG-001` + `572` bitácora) + `85` **Clase II** + `23` **Clase III** (`E-…` estable en cada `RAISE`) |
| Índices explícitos | **395** | **382** de consulta (incluye índices de `cre_pago_fuente`, `apo_*`, `fon_*` y `rec_*`) + **11** únicos parciales vigentes (`WHERE ...`) + **2** únicos contextuales con `COALESCE` (`con_matriz_contable` y `cre_medida_alivio_territorio`) |
| Bitácora inicial | **637** | Eventos encadenados iniciales en `aud_bitacora_auditoria` sin secretos (`hash_clave`) ni PII cruda |
| Filas semilla | **1275** | **638** filas maestras (`104` cuentas base CUC SEPS, `41` reglas en `con_matriz_contable`, `7` permisos iniciales de `ADMINISTRADOR_SISTEMA` en `aud_rol_permiso`, `4` factores de riesgo y `4` listas de control PLA, catálogos SEPS `Tabla 12` y `Tabla 25`, obligaciones/cuadres, tasas BCE, `23` incompatibilidades, `22` días de descanso 2026–2027 en `reg_feriado`, normas, parámetros regulatorios/PLA y apertura de `reg_fecha_operativa`) + **637** eventos iniciales de bitácora |

### Compensación de cargos del socio

Las instalaciones nuevas incluyen `COMPENSACION_CARGOS` como débito de ahorro sin efectivo. La semilla deja la matriz sin asignar y la doble firma activa desde el primer centavo. El contador configura el debe, el haber y la vigencia en la matriz contable. El administrador autorizado gestiona la regla de firma. Si falta la matriz, se rechaza la operación. Si corresponde una segunda firma, el escritorio muestra el identificador de la solicitud y no registra asientos ni modifica el ahorro. Tras la aprobación del supervisor, el operador vuelve a calcular la liquidación con ese identificador. Si cambian los cargos, las cuentas, el plazo o la fecha operativa, debe solicitar otra firma. La autorización del pago es independiente.

El catálogo de una instalación anterior permanece intacto. Si falta el tipo, el servicio devuelve `E-TES-TIPO-NO-CONFIGURADO`. No se debe sustituir una base en uso con la semilla.

## 1. Archivos y orden de ejecución

El esquema SQL versionado se genera de forma reproducible desde `tools/generador-esquema/generar.py` (`ADR-038`) y constituye la única fuente física de verdad del modelo de datos (`database/sqlite/`). No se edita manualmente ni se gestiona mediante migraciones generadas por Entity Framework Core.

| Archivo | Contenido | Cuándo se ejecuta |
|---|---|---|
| `00_pragmas.sql` | `foreign_keys`, `WAL`, `synchronous=FULL`, `busy_timeout`, `recursive_triggers=OFF` | **En cada conexión abierta** |
| `01_tablas.sql` | 183 tablas `STRICT` con tipos, `NOT NULL`, claves, `CHECK` y claves foráneas | Al inicializar la base |
| `02_indices.sql` | 369 índices explícitos (361 de consulta, 7 únicos parciales y 1 único contextual en `con_matriz_contable`) | Al inicializar la base |
| `03_disparadores.sql` | 972 disparadores (`864` Clase I generados, `85` Clase II de integridad específica y `23` Clase III pendientes de traspaso al dominio; todo `RAISE` inicia con código `E-…`) | Al inicializar la base |
| `04_vistas.sql` | 27 vistas operativas, contables, de control, conciliación e indicadores (`reg_fecha_operativa`, cero `'now'`) | Al inicializar la base |
| `05_semilla.sql` | Jerarquía normativa, parámetros, `reg_feriado`, tasas BCE, CUC base, obligaciones `rep_*` y apertura de `reg_fecha_operativa` | Una vez en transacción inicial |
| `06_consultas_reportes_basicos.sql` | Consultas parametrizadas (`:corte`, `:desde`, `:cuenta`) de estados básicos y flujo de efectivo | Ejecutadas en tiempo de consulta |
| `schema_completo.sql` | Concatenación de `01_tablas.sql` a `04_vistas.sql` | Alternativa de despliegue inicial |
| `caja-inicial.db` | Base construida con semilla sin cifrar (`auto_vacuum = INCREMENTAL`) | Inspección y copias de prueba |

### Cobertura funcional de vistas y disparadores

- **Vistas de control y cumplimiento (`27` en total):** saldo disponible y conciliación de ahorros (`v_aho_saldo_disponible`, `v_aho_conciliacion_saldos`, `v_pla_tope_resu`), transacciones sin respaldo contable (`v_tes_no_contabilizadas`), cadena criptográfica de auditoría (`v_aud_cadena_rota`), cuadre de captaciones D01 contra la cuenta 2101 (`v_rep_cuadre_d01`), arqueos pendientes sin asiento aprobado (`v_tes_arqueo_pendiente`), requisitos y composición de órganos según grupo (`v_gob_requisitos_pendientes`, `v_gob_composicion_organos`), vigencia de parámetros (`v_reg_parametro_vigente`), vencimientos (`v_rep_vencimiento`) y alertas/castigos (`v_cre_castigo_pendiente`, `v_cre_alerta_castigo`).
- **Vistas contables y de cartera:** diario general, mayor general, sumas y saldos, saldos al corte (`v_con_saldo_cuenta_corte`, excluyendo `CIERRE` en grupos `4`/`5` y preservando `6`/`7`), flujo de efectivo depurado (`v_con_flujo_efectivo`), presupuesto contra real, plan de cuentas jerárquico y ancestros recursivos (`v_con_cuenta_ancestro`), movimiento por cuenta (base de los reportes básicos), saldo diario de ahorro por `secuencia_movimiento`, cobertura de provisiones, indicadores al corte y totales de rol de pagos.
- **Disparadores (`972` en total):** `864` de **Clase I**, `85` de **Clase II** y `23` de **Clase III** (ver detalle completo en la sección 7); garantizan escritura exclusiva bajo sesión activa `EXITO` con `fin IS NULL` (`ctx_sesion()`), inmutabilidad de `aud_usuario.nombre_usuario` para todos los usuarios, inmutabilidad integral sobre la cuenta técnica `sistema` (`4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1`), sesión técnica sembrada única (`01920000-0000-7000-8000-000000000001`, con `huella_token IS NULL`, sin nuevas sesiones ni cierre), `huella_token` SHA-256 única e inmutable de token aleatorio ≥256 bits distinta de `sesion_usuario_id` en sesiones humanas `EXITO`, inmutabilidad de `aud_sesion_usuario.resultado`, cierre único `fin` (`NULL -> fecha`), sesiones `EXITO` exclusivas para usuarios `ACTIVO` sin `fecha_baja`, vinculación obligatoria de las columnas de actor al momento del hecho con el usuario `ACTIVO` de la sesión activa (`38` disparadores `__actor_sesion_*`, excluyendo columnas de asignación), encadenamiento SHA-256 sin secretos ni PII cruda en bitácora, reglas de modificación (`E`, `V`, `I`, `C`), ciclo de `reg_fecha_operativa`, turno obligatorio según `afecta_efectivo`, vínculo único 1:1 a solicitud aprobada e intención financiera, tasas máximas *fail-closed* al desembolsar y requisitos por grupo.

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
5. **Integridad de ahorros, idempotencia y CUC:** `aho_cuenta_ahorro.saldo_contable` y su vinculación contractual `aho_contrato_ahorro` exigen respaldo en `aho_movimiento_ahorro` ordenado por `secuencia_movimiento`, `v_aho_conciliacion_saldos` verifica cero diferencias, `aud_comando_procesado` y `aud_ejecucion_proceso` sostienen idempotencia y reanudación batch, y `con_plan_cuenta` siembra las **104** cuentas base adoptadas por decisión de diseño (`DEC-45`) del Catálogo Único de Cuentas expedido por la **Resolución No. SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194** (`RO 4S 117 de 01/08/2022`, vigente desde `01/01/2023`; `Leyes/CUC-2023.md`, prevaleciendo la versión post-`0345`) con bloqueo `Art. 316` (`DEC-51`/`53`/`57`).
6. **Fecha operativa persistida sin reloj del sistema (`ADR-036`):** las cuatro vistas de corte (`v_gob_requisitos_pendientes`, `v_rep_vencimiento`, `v_reg_parametro_vigente`, `v_pla_tope_resu`) leen la fecha vigente desde `reg_fecha_operativa` sin usar `'now'` ni desplazamiento horario fijo.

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

- **Plan de cuentas, topes de tasa BCE y catálogos SEPS:** `05_semilla.sql` inicializa las **104** cuentas base adoptadas por decisión de diseño (`DEC-45`) del **Catálogo Único de Cuentas (CUC)** expedido mediante **Resolución No. SEPS-IGT-IGS-INSESF-INR-INFMR-INGINT-2022-0194 de 28 de junio de 2022** (`RO 4S 117 de 01/08/2022`, vigente desde el 01/01/2023; Disposición Derogatoria sustituida por `SEPS-IGT-IGS-INSESF-INGINT-2022-0338` de 31/10/2022; reformado por `SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345` y `SEPS-IGT-2025-0100`; copia local en `Leyes/CUC-2023.md`), compatibles con el Art. 316 (`DEC-45`, `DEC-51`, `DEC-53`, `DEC-57`). Asimismo, `cre_tasa_maxima` contiene los topes máximos BCE vigentes desde `2026-11-01` y **se actualiza cada mes con la publicación oficial de tasas activas efectivas máximas del Banco Central del Ecuador (BCE)**, cerrando `vigente_hasta` en la versión anterior e insertando la nueva versión vigente; se incluyen obligaciones/cuadres `rep_*`, normas (`JPRF-T-2025-0158`, `JPRFM-2026-052-F`, `SEPS-IGT-INR-INGINT-2021-0038`), `reg_feriado`, roles y catálogos SEPS. Cada caja amplía sus subcuentas operativas mediante `IImportadorApertura` (CU-D16.3) desde CSV con fecha de vigencia y aprobación del contador y órgano directivo (`DEC-45`), sujeto al bloqueo físico del motor contra cuentas prohibidas por el Art. 316.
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

## 7. Clasificación de disparadores (`ADR-034` / `U-02`)

Distribución vigente de los **972** disparadores del esquema:

- **Clase I · integridad genérica (`865`):** generados automáticamente por `tools/generador-esquema/generar.py` desde `clase_i.json` y el diccionario de datos (no se editan a mano): `151` `no_delete` (`E-DAT-001`), `82` `solo_insercion` (`E-DAT-002`), `17` `versionado` (`E-DAT-003`), `17` `cierre_vigencia` (`E-DAT-004`), `8` `corte_congelado` (`E-DAT-005`), `16` `sin_solape` (`E-DAT-006`), `38` `actor_sesion_*` (`E-SEG-001`), más `536` disparadores `AFTER` de bitácora encadenada (`179` `aud_insert`, `179` `aud_update`, `178` `aud_delete`).
- **Clase II · integridad específica (`84`):** permanecen en SQLite como segundo candado de dinero, estados finales, partida doble, reversos, huella e inmutabilidad (`E-…` estable en cada `RAISE`).
- **Clase III · decisión de negocio (`23`):** reglas parametrizables o de negocio que permanecen activas en SQLite hasta que su unidad propietaria las implanta y prueba en `SICAFIN.Dominio` y retira el disparador en `disparadores_especificos.json` con PR controlado y aprobación del Product Owner.

### Disparadores de Clase III (23, pendientes de traspaso al dominio)

| Código | Disparador | Tabla | Unidad propietaria | Regla y pruebas equivalentes |
|---|---|---|---|---|
| `E-CON-006` | `trg_con_asiento_contable__segregacion_r05` | `con_asiento_contable` | `SCRUM-53` | con_asiento_contable: la configuracion institucional exige aprobacion de segunda persona en asientos manuales (R-05). *Equivalente:* Permitir aprobador igual al elaborador solo cuando exige_aprobacion_asiento=0 y rechazar cuando es 1 en dominio + prueba equivalente |
| `E-AUD-012` | `trg_aud_usuario_rol__incompatible` | `aud_usuario_rol` | `SCRUM-32` | aud_usuario_rol: el usuario tiene un rol incompatible en el mismo periodo. *Equivalente:* Verificar matriz aud_incompatibilidad_rol en AsignarRol y excepcion unica de suplencia vigente |
| `E-AUD-013` | `trg_aud_usuario_rol__incompatible_update` | `aud_usuario_rol` | `SCRUM-32` | aud_usuario_rol: el cambio deja al usuario con un rol incompatible en el mismo periodo. *Equivalente:* Verificar incompatibilidad de roles al actualizar vigencias o roles asignados |
| `E-TES-007` | `trg_tes_arqueo_caja__testigo_exigido` | `tes_arqueo_caja` | `SCRUM-48 / SCRUM-52` | tes_arqueo_caja: la caja exige testigo del arqueo (el sorpresivo siempre lo lleva). *Equivalente:* Evaluar reg_institucion.exige_testigo_arqueo y arqueos sorpresivos en servicio de arqueo |
| `E-REG-002` | `trg_reg_vinculo_comun__tipo_entidad` | `reg_vinculo_comun` | `SCRUM-34` | reg_vinculo_comun: la caja comunal tiene vinculo geografico y la caja de ahorro gremial, institucional, laboral, familiar o barrial (SEPS-2025-0148 Arts. 4 y 5). *Equivalente:* Validar tipo de vinculo segun reg_institucion.tipo_entidad (COMUNAL vs AHORRO) al registrar vinculo comun |
| `E-CRE-001` | `trg_cre_credito__tasa_maxima_desembolso` | `cre_credito` | `SCRUM-72 / SCRUM-73` | cre_credito: al desembolsar, debe existir tasa maxima vigente del segmento y la tasa efectiva no puede superarla (Libro I Cap. XI Arts. 9 y 12). *Equivalente:* Revalidar tope BCE vigente en desembolso o cambio de producto en servicio de credito |
| `E-CRE-002` | `trg_cre_credito__tasa_maxima_alta` | `cre_credito` | `SCRUM-72 / SCRUM-73` | cre_credito: al desembolsar, debe existir tasa maxima vigente del segmento y la tasa efectiva no puede superarla (Libro I Cap. XI Arts. 9 y 12). *Equivalente:* Validar existencia y tope BCE vigente en cre_tasa_maxima al conceder o aprobar credito |
| `E-CRE-005` | `trg_cre_politica_provision__dentro_rango` | `cre_politica_provision` | `SCRUM-96` | cre_politica_provision: porcentaje fuera del rango de la banda o banda no vigente (Art. 60). *Equivalente:* Validar rango minimo-maximo de reg_politica_provision contra banda vigente de matriz de calificacion |
| `E-CRE-006` | `trg_cre_corte_credito__banda_insert` | `cre_corte_credito` | `SCRUM-97` | cre_corte_credito: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0). *Equivalente:* Asignar categoria A..E y politica de provision vigente segun segmento y dias de mora en dominio |
| `E-CRE-007` | `trg_cre_calificacion_activo__banda_insert` | `cre_calificacion_activo` | `SCRUM-99` | cre_calificacion_activo: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67). *Equivalente:* Asignar categoria de otros activos segun dias de mora y matriz vigente en dominio |
| `E-CRE-008` | `trg_cre_corte_credito__banda_update` | `cre_corte_credito` | `SCRUM-97` | cre_corte_credito: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0). *Equivalente:* Revalidar categoria y politica de provision vigente al recalificar corte de cartera |
| `E-CRE-009` | `trg_cre_calificacion_activo__banda_update` | `cre_calificacion_activo` | `SCRUM-99` | cre_calificacion_activo: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67). *Equivalente:* Revalidar categoria de otros activos y politica vigente al actualizar calificacion |
| `E-CRE-013` | `trg_cre_informe_calificacion__organos` | `cre_informe_calificacion` | `SCRUM-100` | cre_informe_calificacion: cada resolucion debe ser del organo que corresponde (Disposicion General Segunda). *Equivalente:* Validar resoluciones de organo directivo y organo de control segun disposiciones vigentes en dominio |
| `E-REG-005` | `trg_reg_historial_grupo__segmento_g3` | `reg_historial_grupo` | `SCRUM-115` | reg_historial_grupo: el segmento de la JPRF-F-2023-074 se registra solo, y siempre, en el grupo 3 (SEPS 0174 DG 1.a). *Equivalente:* Exigir segmento JPRF-F-2023-074 unicamente cuando la caja clasifica en grupo G3 |
| `E-REG-006` | `trg_reg_historial_grupo__grupo_por_activos` | `reg_historial_grupo` | `SCRUM-115` | reg_historial_grupo: el grupo no corresponde a los activos totales (SEPS 0148 Art. 14). *Equivalente:* Calcular grupo de la caja G1/G2/G3 segun total de activos y umbrales vigentes en dominio |
| `E-GOB-001` | `trg_gob_verificacion_requisito__cargo` | `gob_verificacion_requisito` | `SCRUM-107` | gob_verificacion_requisito: el requisito no corresponde al cargo del dignatario o no esta vigente a la fecha. *Equivalente:* Validar correspondencia de requisito normativo con cargo del dignatario y vigencia del requisito |
| `E-CRE-014` | `trg_cre_informe_calificacion__cobertura_100` | `cre_informe_calificacion` | `SCRUM-100` | cre_informe_calificacion: cada categoria debe cubrir el 100 % de su provision minima; falta el asiento de provision aprobado por la suma de los ajustes. *Equivalente:* Verificar cobertura >= 100 % de provision constituida vs requerida por categoria antes de aprobar informe |
| `E-CRE-015` | `trg_cre_calificacion_activo__antiguo_e` | `cre_calificacion_activo` | `SCRUM-99` | cre_calificacion_activo: sin fecha de vencimiento o con mas de DIAS_ALERTA_CASTIGO dias va en E con provision total y se castiga. *Equivalente:* Clasificar en categoria E activos vencidos > DIAS_ALERTA_CASTIGO o sin fecha de exigibilidad |
| `E-REP-006` | `trg_rep_reporte_emitido__cuadre` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: ninguna estructura se valida si algun cuadre contra la contabilidad no cuadra. *Equivalente:* Ejecutar rep_regla_cuadre contra contabilidad antes de aprobar o enviar estructura SEPS/UAFE |
| `E-REP-007` | `trg_rep_reporte_emitido__dependencia` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: la estructura requerida del mismo corte debe estar aceptada antes de enviar esta. *Equivalente:* Exigir aceptacion previa de la estructura dependiente del mismo corte antes de envio/aceptacion |
| `E-AHO-008` | `trg_aho_interes_ahorro_diario__base_360` | `aho_interes_ahorro_diario` | `SCRUM-59` | aho_interes_ahorro_diario: la base de dias debe ser la del parametro BASE_DIAS_ANIO vigente (Codificacion JPRF L. I Cap. X Art. 45). *Equivalente:* Consultar BASE_DIAS_ANIO vigente en IParametrosVigentes al calcular devengo diario de interes |
| `E-AUD-017` | `trg_aud_suplencia_rol__solo_rep_legal_oc` | `aud_suplencia_rol` | `SCRUM-32` | aud_suplencia_rol: la suplencia temporal solo aplica al Representante Legal vigente asumiendo Oficial de Cumplimiento y la registra el propio Representante Legal (SEPS-2025-0174 Arts. 24 num. 4 y 25). *Equivalente:* Validar en dominio que solo el Representante Legal vigente registre su suplencia hacia Oficial de Cumplimiento |
| `E-AUD-018` | `trg_aud_suplencia_rol__plazo_maximo` | `aud_suplencia_rol` | `SCRUM-32` | aud_suplencia_rol: la duracion excede el parametro vigente PLAZO_SUPLENCIA_OC en dias termino. *Equivalente:* Calcular dias habiles descontando reg_feriado y validar PLAZO_SUPLENCIA_OC en dominio (tope legal 30 dias permanece en BD o doble candado) |

### Disparadores de Clase II (84, integridad específica permanente)

| Código | Disparador | Tabla | Unidad | Regla |
|---|---|---|---|---|
| `E-CMP-001` | `trg_cmp_producto_financiero__estado` | `cmp_producto_financiero` | `SCRUM-38 / SCRUM-64` | cmp_producto_financiero: transicion de estado no permitida (ES-14) |
| `E-TES-001` | `trg_tes_turno_caja__cerrado_inmutable` | `tes_turno_caja` | `SCRUM-45 / SCRUM-48` | tes_turno_caja: un turno CERRADO es inmutable y no puede reabrirse ni modificarse |
| `E-TES-002` | `trg_tes_turno_caja__un_turno_por_caja_upd` | `tes_turno_caja` | `SCRUM-45 / SCRUM-48` | tes_turno_caja: la caja ya tiene un turno abierto |
| `E-TES-003` | `trg_tes_turno_caja__un_turno_por_cajero_upd` | `tes_turno_caja` | `SCRUM-45 / SCRUM-48` | tes_turno_caja: el cajero ya tiene un turno abierto en otra caja |
| `E-CON-001` | `trg_con_asiento_contable__estado_inicial` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: todo asiento nace en estado BORRADOR y sin aprobador |
| `E-AUD-001` | `trg_aud_usuario__nombre_usuario_inmutable` | `aud_usuario` | `SCRUM-31 / SCRUM-32` | aud_usuario: el nombre_usuario es inmutable |
| `E-AUD-002` | `trg_aud_usuario__sistema_inmutable` | `aud_usuario` | `SCRUM-31 / SCRUM-32` | aud_usuario: la cuenta tecnica sistema es completamente inmutable |
| `E-AUD-003` | `trg_aud_sesion_usuario__cierre_unico` | `aud_sesion_usuario` | `SCRUM-31` | aud_sesion_usuario: fin solo puede pasar de NULL a una fecha una unica vez y no cierra la sesion tecnica sembrada |
| `E-AUD-004` | `trg_aud_sesion_usuario__exito_usuario_activo` | `aud_sesion_usuario` | `SCRUM-31` | aud_sesion_usuario: solo un usuario ACTIVO sin fecha_baja puede abrir sesion EXITO |
| `E-AUD-005` | `trg_aud_sesion_usuario__sin_sesion_nueva_sistema` | `aud_sesion_usuario` | `SCRUM-31` | aud_sesion_usuario: el usuario tecnico sistema solo admite la sesion tecnica sembrada |
| `E-AUD-006` | `trg_aud_sesion_usuario__huella_token_valida` | `aud_sesion_usuario` | `SCRUM-31` | aud_sesion_usuario: huella_token debe corresponder a un secreto aleatorio de al menos 256 bits distinto de sesion_usuario_id |
| `E-AUD-007` | `trg_aud_sello_bitacora__archivo_inmutable` | `aud_sello_bitacora` | `SCRUM-61` | aud_sello_bitacora: la evidencia archivada del sello ya no se reemplaza |
| `E-AUD-008` | `trg_aud_bitacora_auditoria__cadena` | `aud_bitacora_auditoria` | `U-01 / SCRUM-61` | aud_bitacora_auditoria: la cadena de huellas no coincide |
| `E-AUD-009` | `trg_aud_bitacora_auditoria__sello_unico` | `aud_bitacora_auditoria` | `U-01 / SCRUM-61` | aud_bitacora_auditoria: el evento ya fue sellado |
| `E-REG-001` | `trg_reg_institucion__unica` | `reg_institucion` | `SCRUM-34` | reg_institucion: una instalacion corresponde a una sola caja |
| `E-PER-001` | `trg_per_socio__persona_natural` | `per_socio` | `SCRUM-41` | per_socio: solo una persona natural puede ser socia (JPRF Art. 306) |
| `E-TES-004` | `trg_tes_transaccion__revertida` | `tes_transaccion` | `SCRUM-83 / SCRUM-50 / SCRUM-51` | tes_transaccion: solo pasa a revertida una transaccion vigente que ya tiene su reverso |
| `E-TES-005` | `trg_tes_transaccion__contabilizacion_atomica` | `tes_transaccion` | `SCRUM-83 / SCRUM-50 / SCRUM-51` | tes_transaccion: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica) |
| `E-TES-006` | `trg_tes_transaccion__reverso` | `tes_transaccion` | `SCRUM-83 / SCRUM-50 / SCRUM-51` | tes_transaccion: el reverso debe ser de una transaccion vigente, del mismo tipo y valor, y su asiento debe invertir el original |
| `E-AHO-001` | `trg_aho_movimiento_ahorro__reverso` | `aho_movimiento_ahorro` | `SCRUM-46 / SCRUM-47 / SCRUM-51` | aho_movimiento_ahorro: el reverso compensa un movimiento original de la misma cuenta, componente y valor, con naturaleza contraria y dentro del reverso de su transaccion |
| `E-AHO-002` | `trg_aho_interes_ahorro_diario__capitalizacion` | `aho_interes_ahorro_diario` | `SCRUM-59 / SCRUM-60` | aho_interes_ahorro_diario: el devengo ya fue capitalizado |
| `E-CON-002` | `trg_con_asiento_contable__estado` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: transicion de estado no permitida; un asiento aprobado se corrige con su reverso |
| `E-CON-003` | `trg_con_asiento_contable__reverso_de_aprobado` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: solo se revierte un asiento aprobado |
| `E-CON-004` | `trg_con_asiento_contable__reverso_espejo` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: el reverso debe tener las mismas cuentas y valores del original en sentido contrario |
| `E-CON-005` | `trg_con_asiento_contable__partida_doble` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: el asiento no cuadra o no tiene aprobador |
| `E-CON-007` | `trg_con_asiento_contable__origen_automatico_sistema` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: solo el usuario tecnico sistema puede emitir asientos con origen AUTOMATICO (R-05) |
| `E-CON-008` | `trg_con_asiento_contable__periodo_abierto` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: el periodo contable no esta abierto |
| `E-CON-009` | `trg_con_asiento_detalle__solo_borrador` | `con_asiento_detalle` | `SCRUM-83 / SCRUM-53` | con_asiento_detalle: solo se agregan lineas a un asiento en borrador |
| `E-CON-010` | `trg_con_plan_cuenta__art316_bloqueo` | `con_plan_cuenta` | `SCRUM-37` | con_plan_cuenta: cuenta prohibida para cajas comunales y de ahorro por JPRF-F-2025-0154 Art. 316 (DEC-51, DEC-53, DEC-57) |
| `E-CON-011` | `trg_con_plan_cuenta__jerarquia` | `con_plan_cuenta` | `SCRUM-37` | con_plan_cuenta: el padre debe ser una cuenta de grupo del nivel anterior y el codigo debe empezar con el codigo del padre |
| `E-CON-012` | `trg_con_plan_cuenta__padre_sin_movimiento` | `con_plan_cuenta` | `SCRUM-37` | con_plan_cuenta: una cuenta con subcuentas no acepta movimiento |
| `E-CON-013` | `trg_con_asiento_detalle__cuenta_vigente` | `con_asiento_detalle` | `SCRUM-83 / SCRUM-53` | con_asiento_detalle: la cuenta no esta vigente en la fecha del asiento |
| `E-CON-014` | `trg_con_asiento_detalle__cuenta_movimiento` | `con_asiento_detalle` | `SCRUM-83 / SCRUM-53` | con_asiento_detalle: la cuenta no acepta movimiento |
| `E-CON-015` | `trg_con_periodo_contable__estado` | `con_periodo_contable` | `SCRUM-57` | con_periodo_contable: transicion de estado no permitida; un periodo cerrado no se reabre |
| `E-CON-016` | `trg_con_periodo_contable__sin_borradores` | `con_periodo_contable` | `SCRUM-57` | con_periodo_contable: hay asientos en borrador |
| `E-AUD-010` | `trg_aud_solicitud_aprobacion__estado_inicial` | `aud_solicitud_aprobacion` | `SCRUM-50 / U-02` | aud_solicitud_aprobacion: toda solicitud nace en estado PENDIENTE sin resolucion |
| `E-AUD-011` | `trg_aud_solicitud_aprobacion__resolver` | `aud_solicitud_aprobacion` | `SCRUM-50 / U-02` | aud_solicitud_aprobacion: solo se resuelve una solicitud pendiente, con aprobador y fecha |
| `E-CRE-003` | `trg_cre_cargo_credito__sin_anatocismo` | `cre_cargo_credito` | `SCRUM-74 / SCRUM-75` | cre_cargo_credito: la mora se liquida solo sobre el capital vencido de la cuota, nunca sobre intereses (Libro I Cap. XI Art. 37; COMYF Art. 130) |
| `E-PLA-001` | `trg_pla_alerta_lavado__oficial_vigente` | `pla_alerta_lavado` | `SCRUM-84 / SCRUM-90` | pla_alerta_lavado: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado |
| `E-REG-003` | `trg_reg_parametro_normativo__articulo_vigente` | `reg_parametro_normativo` | `SCRUM-63 / SCRUM-32` | reg_parametro_normativo: el articulo que lo fundamenta esta derogado (DEC-65) |
| `E-REG-004` | `trg_reg_articulo_norma__derogar_sin_parametros` | `reg_articulo_norma` | `SCRUM-116` | reg_articulo_norma: cierre antes la vigencia de los parametros que fundamenta (DEC-65) |
| `E-PLA-002` | `trg_pla_oficial_cumplimiento__uno_vigente` | `pla_oficial_cumplimiento` | `SCRUM-106` | pla_oficial_cumplimiento: registre antes la separacion del oficial vigente; hay un solo oficial vigente (SEPS-2025-0174 Art. 25) |
| `E-AUD-014` | `trg_aud_bitacora_auditoria__con_sesion` | `aud_bitacora_auditoria` | `U-01 / SCRUM-61` | aud_bitacora_auditoria: toda escritura necesita una sesion activa valida con resultado EXITO y fin NULL (ctx_sesion) |
| `E-CRE-004` | `trg_cre_credito_origen__mismo_socio` | `cre_credito_origen` | `SCRUM-72 / SCRUM-102` | cre_credito_origen: la operacion anterior debe ser del mismo socio (C01 V20.0) |
| `E-AHO-003` | `trg_aho_movimiento_ahorro__secuencia` | `aho_movimiento_ahorro` | `SCRUM-46 / SCRUM-47 / SCRUM-51` | aho_movimiento_ahorro: secuencia_movimiento debe ser estrictamente creciente por cuenta |
| `E-AHO-004` | `trg_aho_movimiento_ahorro__saldo_resultante` | `aho_movimiento_ahorro` | `SCRUM-46 / SCRUM-47 / SCRUM-51` | aho_movimiento_ahorro: el saldo resultante es el saldo anterior de la cuenta mas o menos el valor; un retiro no puede dejarlo negativo |
| `E-AHO-006` | `trg_aho_cuenta_ahorro__saldo_respaldado` | `aho_cuenta_ahorro` | `SCRUM-46 / SCRUM-47` | aho_cuenta_ahorro: saldo distinto del ultimo movimiento |
| `E-AHO-009` | `trg_aho_contrato_ahorro__oferta` | `aho_contrato_ahorro` | `v5` | aho_contrato_ahorro: la version no admite nuevas contrataciones |
| `E-AHO-010` | `trg_aho_version_producto__inmutable` | `aho_version_producto` | `v5` | aho_version_producto: nuevas condiciones requieren otra version |
| `E-TES-008` | `trg_tes_turno_caja__un_turno_por_caja` | `tes_turno_caja` | `SCRUM-45 / SCRUM-48` | tes_turno_caja: la caja ya tiene un turno abierto |
| `E-TES-009` | `trg_tes_turno_caja__un_turno_por_cajero` | `tes_turno_caja` | `SCRUM-45 / SCRUM-48` | tes_turno_caja: el cajero ya tiene un turno abierto en otra caja |
| `E-AHO-007` | `trg_aho_movimiento_ahorro__cuenta_cancelada` | `aho_movimiento_ahorro` | `SCRUM-46 / SCRUM-47 / SCRUM-51` | aho_movimiento_ahorro: una cuenta cancelada no recibe movimientos |
| `E-CON-017` | `trg_con_asiento_contable__fecha_en_periodo` | `con_asiento_contable` | `SCRUM-83 / SCRUM-53 / SCRUM-54` | con_asiento_contable: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable |
| `E-TES-010` | `trg_tes_transaccion__tipo_permitido` | `tes_transaccion` | `SCRUM-83 / SCRUM-50 / SCRUM-51` | tes_transaccion: operacion no permitida por la JPRF (Art. 316) |
| `E-CRE-010` | `trg_cre_informe_calificacion__estado_inicial` | `cre_informe_calificacion` | `SCRUM-100` | cre_informe_calificacion: todo informe nace en estado BORRADOR sin resoluciones asignadas |
| `E-CRE-011` | `trg_cre_informe_calificacion__estado` | `cre_informe_calificacion` | `SCRUM-100` | cre_informe_calificacion: transicion de estado no permitida |
| `E-CRE-012` | `trg_cre_informe_calificacion__congelado` | `cre_informe_calificacion` | `SCRUM-100` | cre_informe_calificacion: un informe aprobado no se modifica |
| `E-REP-001` | `trg_rep_reporte_emitido_linea__generado` | `rep_reporte_emitido_linea` | `SCRUM-92` | rep_reporte_emitido_linea: solo se agregan renglones a una emision recien generada |
| `E-REP-002` | `trg_rep_reporte_emitido__estado_inicial` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: toda emision nace en estado GENERADO y sin firmantes |
| `E-REP-003` | `trg_rep_reporte_emitido__firmantes_distintos` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: el contador y el representante legal firmantes deben ser personas distintas |
| `E-REP-004` | `trg_rep_reporte_emitido__estado` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: transicion de estado no permitida |
| `E-REP-005` | `trg_rep_reporte_emitido__firma_congelada` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: una emision firmada no cambia de firmantes |
| `E-REP-008` | `trg_rep_reporte_emitido__version` | `rep_reporte_emitido` | `SCRUM-92` | rep_reporte_emitido: un reemplazo es del mismo reporte y corte, con la version siguiente |
| `— (AFTER)` | `trg_rep_reporte_emitido__marca_reemplazada` | `rep_reporte_emitido` | `SCRUM-92` | Propagación/cierre atómico automático |
| `E-CRE-016` | `trg_cre_informe_calificacion_linea__borrador` | `cre_informe_calificacion_linea` | `SCRUM-100` | cre_informe_calificacion_linea: solo se agregan renglones a un informe en borrador |
| `E-CON-018` | `trg_con_rol_pagos__estado` | `con_rol_pagos` | `SCRUM-127 (V2)` | con_rol_pagos: transicion de estado no permitida |
| `E-CON-019` | `trg_con_rol_pagos__aprobado_congelado` | `con_rol_pagos` | `SCRUM-127 (V2)` | con_rol_pagos: un rol aprobado no cambia de aprobador |
| `E-CON-020` | `trg_con_rol_pagos_detalle__borrador` | `con_rol_pagos_detalle` | `SCRUM-127 (V2)` | con_rol_pagos_detalle: solo se agregan lineas a un rol en borrador |
| `E-TES-011` | `trg_tes_arqueo_caja__testigo_distinto` | `tes_arqueo_caja` | `SCRUM-48 / SCRUM-52` | tes_arqueo_caja: el testigo no puede ser el cajero del turno |
| `E-AUD-015` | `trg_aud_suplencia_rol__estado_insert` | `aud_suplencia_rol` | `SCRUM-32` | aud_suplencia_rol: la suplencia solo puede registrarse en estado VIGENTE |
| `E-AUD-016` | `trg_aud_suplencia_rol__transicion_estado` | `aud_suplencia_rol` | `SCRUM-32` | aud_suplencia_rol: solo se admite cerrar o revocar una suplencia VIGENTE con fecha_cierre >= desde sin alterar sus datos aprobados |
| `— (AFTER)` | `trg_aud_suplencia_rol__cierre_atomico_rol` | `aud_suplencia_rol` | `SCRUM-32` | Propagación/cierre atómico automático |
| `E-REG-007` | `trg_reg_parametro_normativo__tope_suplencia_oc_ins` | `reg_parametro_normativo` | `SCRUM-63 / SCRUM-32` | reg_parametro_normativo: PLAZO_SUPLENCIA_OC no puede superar el tope legal de 30 dias termino (SEPS-2025-0174 Art. 25) |
| `E-REG-008` | `trg_reg_parametro_normativo__tope_suplencia_oc_upd` | `reg_parametro_normativo` | `SCRUM-63 / SCRUM-32` | reg_parametro_normativo: PLAZO_SUPLENCIA_OC no puede superar el tope legal de 30 dias termino (SEPS-2025-0174 Art. 25) |
| `E-REG-009` | `trg_reg_feriado__sin_duplicado_vigente` | `reg_feriado` | `SCRUM-33 / SCRUM-32` | reg_feriado: ya existe un feriado vigente para la misma fecha y ambito con vigencia solapada |
| `E-CON-021` | `trg_con_matriz_contable__contexto_ins` | `con_matriz_contable` | `SCRUM-37` | con_matriz_contable: combinacion contextual invalida entre tipo de transaccion, producto, segmento, estado de cartera o cuentas |
| `E-CON-022` | `trg_con_matriz_contable__contexto_upd` | `con_matriz_contable` | `SCRUM-37` | con_matriz_contable: combinacion contextual invalida entre tipo de transaccion, producto, segmento, estado de cartera o cuentas |
| `E-REG-010` | `trg_reg_parametro_normativo__vigencia_norma_ins` | `reg_parametro_normativo` | `SCRUM-63 / SCRUM-32` | reg_parametro_normativo: vigente_desde no puede ser anterior al vigente_desde de su norma |
| `E-REG-011` | `trg_reg_parametro_normativo__vigencia_norma_upd` | `reg_parametro_normativo` | `SCRUM-63 / SCRUM-32` | reg_parametro_normativo: vigente_desde no puede ser anterior al vigente_desde de su norma |
| `E-REG-012` | `trg_reg_fecha_operativa__estado_inicial` | `reg_fecha_operativa` | `U-02` | Toda fecha operativa nace en estado ABIERTA sin ejecucion de cierre |
| `E-REG-013` | `trg_reg_fecha_operativa__transicion_estado` | `reg_fecha_operativa` | `U-02 / SCRUM-86` | Transicion valida ABIERTA -> EN_CIERRE -> CERRADA sin reabrir fechas cerradas |
| `E-TES-012` | `trg_tes_transaccion__turno_segun_efectivo` | `tes_transaccion` | `U-02 / SCRUM-83` | turno_id obligatorio cuando el tipo de transaccion afecta efectivo y opcional en caso contrario |
| `E-TES-013` | `trg_tes_transaccion__solicitud_aprobada` | `tes_transaccion` | `U-02 / SCRUM-50` | Si referencia solicitud_aprobacion_id, debe existir una solicitud APROBADA |
| `E-TES-014` | `trg_tes_transaccion__referencias_inmutables` | `tes_transaccion` | `U-02 / SCRUM-50` | turno_id y solicitud_aprobacion_id son inmutables tras el registro de la transaccion |
| `E-AUD-019` | `trg_aud_solicitud_aprobacion__intencion_inmutable` | `aud_solicitud_aprobacion` | `U-02 / SCRUM-50` | intencion_financiera_id es inmutable tras crear la solicitud de aprobacion |
