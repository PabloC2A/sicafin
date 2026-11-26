# SICAFIN · Diseño de sistema (System Design)

| Campo | Valor oficial |
|---|---|
| **Estado** | `APPROVED` (Pablo Criollo, Product Owner, 25/11/2026) |
| **Alcance operativo** | Oficina única en red local cableada (`LAN`), `1` servidor dedicado (`sicafin-srv`) y hasta `5` estaciones simultáneas |
| **Decisiones vinculadas** | [ADR-001](../00_gobernanza/ADR.md), [ADR-002](../00_gobernanza/ADR.md), [ADR-031 a ADR-039](../00_gobernanza/ADR.md), `DEC-01`, `DEC-02`, `DEC-43`, `DEC-69`, `DEC-88` |
| **Diagramas relacionados** | [DP-01 a DP-06 Despliegue](B_arquitectura/diagramas-despliegue-caja-ahorro.drawio) · [CP-01 Componentes](B_arquitectura/diagrama-componentes-caja-ahorro.drawio) · [PQ-01 a PQ-04 Paquetes](B_arquitectura/diagramas-paquetes-caja-ahorro.drawio) · [Diseño objetivo del núcleo financiero](NUCLEO_FINANCIERO.md) |

Este documento formaliza las propiedades de **System Design** de SICAFIN V1 (consistencia, rendimiento, resiliencia, observabilidad, disponibilidad, caché y guardas contra antipatrones) alineadas con los contratos arquitectónicos vigentes y sin incorporar sobreingeniería distribuida ajena a una caja en red local.

---

## 1. Topología, consistencia y modelo CAP

1. **Topología cliente-servidor en LAN (`ADR-001`, `DP-01`):** el servidor dedicado (`sicafin-srv`, Windows, IP fija en LAN cableada sin navegación a internet y conectado a UPS) ejecuta `SICAFIN.Servicio` como único proceso que abre `caja.db`. Las estaciones ejecutan `SICAFIN.Escritorio` y consumen exclusivamente contratos gRPC; ninguna estación accede al archivo `.db` ni monta carpetas compartidas SMB.
2. **Consistencia fuerte (`CP` / ACID estricto):** SICAFIN prioriza consistencia estricta sobre disponibilidad distribuida ante particiones de red:
   - Toda mutación financiera corre en una sola transacción `BEGIN IMMEDIATE … COMMIT` sobre `SQLite` en modo `WAL` con `PRAGMA synchronous = FULL` y `PRAGMA foreign_keys = ON` (`SCRUM-80`).
   - La partida doble (`con_asiento_contable`), los saldos (`aho_saldo_componente`), los disparadores de integridad Clase I/II (`ADR-034`) y la bitácora encadenada SHA-256 confirman o revierten de forma atómica ([NUCLEO_FINANCIERO.md](NUCLEO_FINANCIERO.md) §2).
   - Ninguna operación financiera opera con consistencia eventual ni confirma éxito antes del `COMMIT`.

---

## 2. Rendimiento, latencia, throughput y escalamiento

| Dimensión | Meta verificable en V1 | Mecanismo y control |
|---|---|---|
| **Latencia de ventanilla** | Espera de bloqueo `p95 < 500 ms` con `5` estaciones simultáneas (`SCRUM-26`) | Transacciones cortas `BEGIN IMMEDIATE`, `busy_timeout = 5000`, cero escrituras largas dentro de la transacción de caja |
| **Throughput de cierre diario** | `5.000` socios procesados en `≤ 5 minutos` (`SCRUM-86`) | Procesamiento por lotes con `Dapper` y punto de reanudación |
| **Costo de apertura cifrada** | Apertura con clave cruda de `256` bits: mediana `41`–`79 ms` frente a `207`–`433 ms` con clave derivada (`SCRUM-80` CA-6, `100` aperturas por modalidad) | `ADR-039` aceptado: clave cruda `x'…'` protegida con DPAPI y `Pooling=False` (una conexión nueva por operación); `SCRUM-26` reevalúa conexiones de vida larga solo si la apertura pesa en el `p95` |
| **Escalamiento vertical y migración** | Umbral objetivo hacia PostgreSQL (`ADR-001`, `DP-06`, `SCRUM-26` CA-3) | Migra únicamente `SICAFIN.Infraestructura.Datos` cuando `p95 > 500 ms` sostenido, existen `> 5` usuarios concurrentes o se requiere escritura fuera de la LAN |

---

## 3. Comunicación, idempotencia y resiliencia en cliente

1. **Transporte (`ADR-032`):** comunicación exclusiva **gRPC sobre HTTP/2 con TLS** en el puerto `5443` mediante `SICAFIN.Contratos`. El servidor presenta certificado con SAN DNS + IP de la LAN emitido por CA interna privada; cada estación valida la CA mediante *pinning* SPKI. Los límites de mensaje son `>= 32 MB` con *streaming* de servidor para reportes extensos (`SCRUM-147`).
2. **Idempotencia fuerte (`U-01` CA-5, `NUCLEO_FINANCIERO.md` §2):** todo comando de escritura envía un `ComandoId` (`Guid.CreateVersion7()`) único junto con la intención financiera canónica registrada en `aud_comando_procesado`. Un reintento con el mismo `ComandoId`, usuario e intención recupera el resultado original sin duplicar movimientos; un `ComandoId` reutilizado con distinta intención u operación se rechaza.
3. **Protocolo ante resultado incierto en `CanalServicio`:** cuando la red falla o expira el tiempo de espera tras enviar un comando de escritura, `CanalServicio` primero reintenta con el mismo `ComandoId` (§6, *Retry Storm*). Si el resultado sigue incierto tras el último intento, `SICAFIN.Escritorio` muestra el estado «verificación pendiente», consulta el resultado del comando original y no habilita una nueva captura hasta conocerlo (`U-01` CA-13).

---

## 4. Procesos programados y transacciones compensatorias

1. **Planificador supervisado (*Scheduler Agent Supervisor*, `SCRUM-86`):** `PlanificadorProcesos` corre como `BackgroundService` dentro de `SICAFIN.Servicio` (`DP-03`), dispara intentos desde `TimeProvider` y reclama una ejecución única por proceso y fecha operativa en `reg_fecha_operativa` y `aud_ejecucion_proceso` (`ADR-036`).
2. **Reanudación y aislamiento por elemento:** cada lote confirma efectos y punto de reanudación juntos; el fallo en un registro concreto se aísla y reporta sin abortar el resto del lote. Un fallo crítico que compromete el cuadre bloquea el avance de la fecha operativa ([NUCLEO_FINANCIERO.md](NUCLEO_FINANCIERO.md) §5).
3. **Transacción compensatoria (*Compensating Transaction*):** queda prohibido `DELETE` físico en tablas financieras y contables (`DEC-43`). Toda reversión (`SCRUM-51`, `SCRUM-153`) o anulación de desembolso (`SCRUM-152`) crea un registro de reverso vinculado de forma única al original, emite su asiento espejo en período abierto y revierte o compensa efectos de ahorro, cartera y cupo en la misma unidad de trabajo.

---

## 5. Base de datos, ajuste SQL y política estricta de caché

1. **Motor y esquema (`03_datos/modelo-fisico-sqlite/`, `ADR-035`):** Línea base previa a `U-02`: `181` tablas `STRICT` (`24` `WITHOUT ROWID`), `27` vistas, `943` disparadores y `357` índices explícitos. `U-02` retira los disparadores de clase III (reglas de negocio que pasan al dominio), por lo que el número de disparadores baja; la cifra vigente es la del `LEEME.md` del modelo físico en el repositorio `SICAFIN`. El acceso usa exclusivamente `Microsoft.Data.Sqlite.Core 10.0.15` + `SQLite3MC.PCLRaw.bundle 2.7.1` + `Dapper 2.1.100`, con preparación automatizada de todas las sentencias SQL contra `caja-inicial.db` (`Categoria=Arquitectura`).
2. **Ajuste de SQLite (`00_pragmas.sql`, `SCRUM-80` CA-5):** `WAL`, `synchronous = FULL`, `foreign_keys = ON`, `temp_store = MEMORY`, `cache_size = -16000`, `busy_timeout = 5000`. `auto_vacuum = INCREMENTAL` con compactación controlada (`PRAGMA incremental_vacuum` + `PRAGMA wal_checkpoint(TRUNCATE)`) **no está adoptado**: sigue comentado en `00_pragmas.sql` hasta que el experimento de `SCRUM-80` CA-5 confirme que funciona sobre la base cifrada.
3. **Política estricta de caché (*Cache-Aside* acotado):**
   - **Prohibido cachear:** saldos de ahorro y cartera, estado de caja y turnos, acumulados PLA/RESU, sesiones activas (`aud_sesion_usuario`) y registros de idempotencia (`aud_comando_procesado`). Estos datos se leen siempre frescos dentro de `BEGIN IMMEDIATE`.
   - **Caché permitido solo si se requiere en medición (`SCRUM-26`; regla verificada por `U-01` CA-15):** catálogos de lectura frecuente y baja mutación (`reg_parametro_normativo`, `con_plan_cuenta`, `reg_feriado`, división territorial) pueden usar *Cache-Aside* en memoria dentro de `SICAFIN.Servicio` únicamente con **invalidación determinista inmediata** al confirmar cualquier escritura que versione dichos catálogos.

---

## 6. Guardas contra antipatrones de rendimiento y Bulkhead

| Antipatró­n / Riesgo | Guarda obligatoria en SICAFIN |
|---|---|
| **Busy Database** | Cero consultas largas ni cálculos de reportes dentro de `BEGIN IMMEDIATE`; toda lectura pesada corre fuera de la transacción de escritura. |
| **Busy Frontend** | La UI no calcula amortizaciones, mora, provisiones ni arma PDFs/Excel; recibe vistas proyectadas y binarios desde `SICAFIN.Servicio`. |
| **Chatty I/O y Extraneous Fetching** | Cada pantalla carga su contexto mediante RPCs compuestos diseñados por caso de uso (`SICAFIN.Contratos`); prohibidos bucles de llamadas gRPC N+1 desde `SICAFIN.Escritorio`. |
| **Synchronous I/O** | Toda llamada de red, disco y base de datos usa E/S asíncrona con `CancellationToken` propagado hasta Dapper/Kestrel. |
| **Retry Storm** | `CanalServicio` aplica reintentos automáticos únicamente ante errores transitorios de transporte, con tope máximo (`≤ 3` intentos), retroceso exponencial con *jitter* y preservación del `ComandoId`; un rechazo funcional `E-…` nunca se reintenta (`U-01` CA-13). |
| **Aislamiento *Bulkhead* en reportería** | `SICAFIN.Infraestructura.Reportes` delimita la generación concurrente de documentos `QuestPDF` / `ClosedXML` mediante un `SemaphoreSlim` nativo (`SCRUM-147` CA-5), evitando que exportaciones pesadas saturen memoria o CPU de ventanilla. |

---

## 7. Disponibilidad, respaldo, RPO/RTO y failover local

1. **Disponibilidad operativa:** `SICAFIN.Servicio` corre como servicio de Windows (`Microsoft.Extensions.Hosting.WindowsServices`) con recuperación automática ante caída del proceso durante el horario operativo de la oficina.
2. **Objetivos de recuperación en V1:**
   - **RPO (pérdida máxima admisible): 30 minutos de operación (`DEC-98`, `SCRUM-139` CA-9).** El planificador de `SICAFIN.Servicio` respalda según el uso real de la caja:
     1. **Perfil de uso:** cuenta las operaciones confirmadas por franja de 15 minutos y día de la semana (métricas de `U-01` CA-14) y promedia las últimas cuatro semanas; el administrador ve las horas pico y las de poco uso.
     2. **Respaldo en hora de poco uso:** si hubo cambios desde la última copia y la franja actual es de poco uso según el perfil, respalda tras 60 segundos sin escrituras.
     3. **Cortes naturales:** al cerrar cada turno de caja, antes de cada cierre diario y de cada cierre mensual o restauración (`NUCLEO_FINANCIERO.md` §5).
     4. **Tope obligatorio:** si pasan 30 minutos con cambios sin respaldar, respalda aunque sea hora pico; en modo `WAL` la copia lee una foto consistente sin bloquear a los cajeros.
     5. **Sin cambios no hay copia**, y mientras no existan cuatro semanas de datos rigen solo el tope y los cortes.
     Cada copia va cifrada a un segundo disco del servidor y al equipo alterno de la LAN (se conservan las últimas 12 del día); la copia diaria va además a un medio físico externo (sin nube en V1). La retención de largo plazo la formaliza `ADR-12` (`SCRUM-27`). El costo real de cada copia se mide en `SCRUM-26` y `SCRUM-80`.
   - **RTO (tiempo objetivo de recuperación):** restauración verificada en equipo alterno Windows dentro de la oficina utilizando el respaldo cifrado verificado (`SqliteConnection.BackupDatabase` + comprobación no-plaintext + SHA-256 + `PRAGMA integrity_check = ok` + `PRAGMA foreign_key_check` + `v_aud_cadena_rota`) y los **dos custodios de clave de recuperación** (`ADR-031`, `SCRUM-87`, formalizado con `ADR-12` en `SCRUM-27`).

---

## 8. Seguridad (Gatekeeper / Throttling), Health Monitoring y Observabilidad

1. **Gatekeeper y limitación de tasa (*Throttling*, `ADR-032`):**
   - `ValidadorSesion` actúa como *Gatekeeper* único en gRPC: valida el token opaco `sicafin-sesion` por `huella_token` SHA-256, impone expiración deslizante (`30 min` configurable), rechaza la sesión técnica de `sistema` por red y propaga `ctx_sesion()` vía `AsyncLocal`.
   - `Microsoft.AspNetCore.RateLimiting` limita ráfagas por IP/endpoint en `IniciarSesion` y operaciones críticas para prevenir fuerza bruta y denegación local.
2. **Health Endpoint Monitoring (`SCRUM-139` CA-8):** `SICAFIN.Servicio` expone el RPC propio `ConsultarSalud` en `SICAFIN.Contratos` (sin el paquete `Grpc.AspNetCore.HealthChecks`; sin datos sensibles ni PII) que comprueba: apertura de `caja.db`, estado de `reg_fecha_operativa`, tamaño pendiente del archivo `WAL`, espacio libre en disco, antigüedad del último respaldo cifrado verificado y días de vigencia restantes del certificado TLS interno.
3. **Instrumentación y alertas nativas (`.NET 10`, sin paquetes adicionales de observabilidad; `U-01` CA-14):**
   - Métricas de rendimiento (`System.Diagnostics.Metrics`): histograma de duración de espera y ejecución de `BEGIN IMMEDIATE` (calculando el `p95` que gobierna `ADR-001`), tasa de comandos idempotentes repetidos, rechazos funcionales `E-…` y duración de procesos nocturnos.
   - Registro estructurado (`ILogger` con `[LoggerMessage]` y proveedor Windows EventLog, `ADR-037`): cero tokens en claro, cero PII cruda y cero secretos en logs.

---

## 9. Patrones de System Design excluidos en V1 (`ADR-038`)

| Patrón del mapa de System Design | Decisión en SICAFIN V1 | Motivo técnico y normativo |
|---|---|---|
| **CDN, DNS global, Geo-replicación, Geodes, Deployment Stamps** | **Excluido** | Operación estricta en oficina única sobre LAN cableada sin salida a internet (`DEC-01`, `DEC-02`, `ADR-001`). |
| **Load Balancers L4/L7, Horizontal Scaling, Active-Active** | **Excluido** | `1` servidor dedicado y hasta `5` estaciones; SQLite admite un único escritor local (`ADR-001`). |
| **Microservices, Service Discovery, Message Brokers (Kafka/RabbitMQ), Event Sourcing** | **Excluido** | Monolito modular limpio en `SICAFIN.Servicio` + SQLite + `BackgroundService` interno; menor complejidad operativa para equipo de dos personas (`ADR-038`). |
| **NoSQL, Sharding, Federation, Master-Master** | **Excluido** | Esquema relacional único ACID (`181` tablas `STRICT`) con volumen `< 50.000` transacciones anuales por caja (`03_datos/modelo-fisico-sqlite/LEEME.md`). |
| **CQRS distribuido / MediatR** | **Excluido** | Separación simple entre comandos de escritura (`BEGIN IMMEDIATE`) y consultas SQL (`ConsultaSql`), sin MediatR ni buses externos (`ADR-035`, `ADR-037`). |

---

## 10. Trazabilidad con las unidades

Cada propiedad de este documento tiene una unidad que la construye y la prueba.

| Propiedad | Unidad y criterio |
|---|---|
| Transacción única `BEGIN IMMEDIATE`, pragmas y apertura cifrada | `SCRUM-80`, `U-01` CA-4 y CA-10, `ADR-039` |
| Espera de bloqueo `p95 < 500 ms` con 5 estaciones | `SCRUM-26` CA-1 y CA-3 |
| Idempotencia por `ComandoId` | `U-01` CA-5 |
| Reintento acotado y «verificación pendiente» | `U-01` CA-13 |
| Planificador, fecha operativa y reanudación | `U-02` CA-4, `SCRUM-86` |
| Cierre diario de 5.000 socios en 5 minutos | `SCRUM-86` CA-5 |
| Reversos compensatorios | `SCRUM-51`, `SCRUM-152`, `SCRUM-153` |
| Política de caché | `U-01` CA-15 |
| Aislamiento de la reportería | `SCRUM-147` CA-5 |
| Transporte gRPC con TLS, *pinning* y limitación de tasa | `U-01` CA-7 y CA-9 |
| Sesión | `U-01` CA-6, `SCRUM-31` |
| Métricas y registro sin secretos | `U-01` CA-14 |
| Estado de salud del servicio | `SCRUM-139` CA-8 |
| Respaldo, restauración y custodios de clave | `SCRUM-87`, `SCRUM-139`, `ADR-031` |
| RPO de 30 minutos y respaldo según el uso | `DEC-98`, `SCRUM-139` CA-9, `SCRUM-86` |
| RTO y retención | `ADR-12` en `SCRUM-27` |
