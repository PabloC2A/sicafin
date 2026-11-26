# ADR-001 · Topología cliente-servidor en red local y persistencia SQLite

- **Estado:** `ACEPTADA` · **Fecha:** `22/10/2026` · **Decidió:** Pablo Criollo, Software Architect
- **Contexto:** SICAFIN opera en cajas de ahorro y cajas comunales de una sola oficina, con hasta cinco estaciones concurrentes conectadas en red local cableada (LAN), sin dependencia de conectividad en la nube ni infraestructura de servidor dedicado administrado externamente. SQLite soporta un único escritor simultáneo y presenta riesgos graves de corrupción ante bloqueos sobre carpetas compartidas en red (SMB).
- **Decisión:** La base de datos `caja.db` reside exclusivamente en el equipo principal dedicado de la caja (`sicafin-srv`, una caja por instalación) utilizando SQLite en modo `WAL` con transacciones explícitas `BEGIN IMMEDIATE … COMMIT`. Únicamente el servicio backend `SICAFIN.Servicio` abre y escribe la base de datos mediante una fábrica única de conexiones (`SCRUM-80`) con `Pooling=False` y propagación determinista de sesión vía `AsyncLocal` en `ctx_sesion()`. Las estaciones de trabajo consumen operaciones exclusivamente a través de `gRPC`.
- **Justificación:** Concentrar el acceso en un único proceso servidor elimina los riesgos de corrupción de bloqueos SMB en red local, reduce el costo de despliegue y mantenimiento en entidades pequeñas y conserva el aislamiento por capas exigido para migrar el adaptador de infraestructura hacia PostgreSQL sin alterar dominio ni casos de uso.
- **Consecuencias:**
  - Las estaciones cliente nunca acceden al archivo `.db` ni comparten carpeta de base de datos.
  - Todo escritor serializa sus transacciones cortas mediante `BEGIN IMMEDIATE` y dispara eventos encadenados SHA-256 bajo sesión autenticada.
  - El equipo activa la migración del adaptador de persistencia hacia PostgreSQL cuando el sistema registra de forma sostenida espera de bloqueo en escritura `p95 > 500 ms` (`SCRUM-26`), operación con más de cinco usuarios concurrentes o necesidad operativa de escritura fuera de la red local.

---

Copia de trabajo de `../Planificacion/00_gobernanza/ADR.md` (registro oficial de los ADR). Se actualiza allí y se vuelve a copiar; los ADR del código que formaliza `SCRUM-27` (ADR-10 a ADR-13) se agregan en esta carpeta.

## Medición SCRUM-26

- **Fecha:** `25/11/2026`
- **Equipo:** `Intel Core i7-11800H @ 2.30 GHz`, `16 GB RAM`, SSD NVMe `WD Blue SN580 1TB`, `Windows 11 Home x64`, `.NET 10.0.15` (`Release`)
- **Escritores:** `5` sesiones humanas concurrentes sobre base cifrada SQLite3 Multiple Ciphers (`clave cruda 256 bits`, `ADR-039`, `Pooling=False`, `WAL`, `BEGIN IMMEDIATE`, `synchronous = FULL`)
- **Duración:** `1,5 min` (`90,1 s`, corrida corta de comprobación previa a la corrida oficial de `30 min` ejecutada por el operador con `SICAFIN_PRUEBA_CARGA=1`)
- **p95:** `16,74 ms` (`p50 = 0,02 ms`, `p99 = 40,90 ms`, `máximo = 144,41 ms`, medido con `MeterListener` sobre `sicafin.bd.begin_immediate.espera_ms` en `784` transacciones confirmadas, `0` errores `SQLITE_BUSY`, `0` escrituras perdidas o duplicadas, `PRAGMA integrity_check = ok` y `v_aud_cadena_rota` vacía)

## Criterio de migración

Se activa la migración del adaptador de persistencia (`SICAFIN.Infraestructura.Datos`) hacia un servidor en la red local o PostgreSQL cuando se cumpla cualquiera de los siguientes umbrales:

- Espera de bloqueo en escritura `p95 > 500 ms` de forma sostenida.
- Más de una estación de escritura fuera de la red local.
- Más de 5 usuarios concurrentes.
