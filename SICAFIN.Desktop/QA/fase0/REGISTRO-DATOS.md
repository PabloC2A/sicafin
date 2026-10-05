# Registro de datos de desarrollo

Campaña: `QA-UX-20261004`. Fase 0: inspección de solo lectura y navegación sin enviar comandos financieros. **No se crearon registros de prueba en esta fase.** Los datos existentes permanecen.

Base confirmada: `C:\Users\DENIS\AppData\Roaming\Sicafin\sicafin.db`. Entorno efectivo: Development, argumento explícito del proceso y configuración inspeccionada. SQLCipher: 4.5.2 community. Ocho migraciones aplicadas, coincidentes con las ocho migraciones locales.

Los snapshots `base-inicial.json` y `base-fin-fase0.json` contienen conteos de las 66 tablas, distribuciones por estado y algunos agregados; no incluyen nombres/documentos/contactos ni secretos. Ambos se obtuvieron en transacciones de lectura con `READONLY` y `query_only=ON`, sin inicializar la aplicación ni aplicar seeds/migraciones.

| Entidad | Cantidad inicial | Estados/nota |
|---|---:|---|
| Socios | 14 | 8 Activo, 2 Cerrado, 1 Pendiente, 1 Rechazado, 1 Retirado, 1 Suspendido |
| Créditos | 8 | 5 Activo, 1 Aprobado, 1 Rechazado, 1 Solicitado |
| Ahorros | 12 | 10 Activa, 2 Cerrada |
| Aportes | 3 | 1 Activa, 2 Cerrada |
| Cuotas | 72 | 24 Pagada, 48 Pendiente |
| Turnos de caja | 4 | El tablero/ventanilla muestran turno de admin abierto |
| Movimientos de caja | 235 | Línea base para futuros movimientos |
| Movimientos de ahorro | 112 | Línea base para depósitos/retiros |
| Movimientos de aporte | 43 | Línea base para certificados/dividendos |
| Transacciones de crédito | 35 | Línea base para desembolsos/pagos/reversos |
| Asientos / partidas | 211 / 482 | Conciliar por referencia/ID en fases posteriores |
| Auditoría de comandos | 931 | Comparar incremento en futuras operaciones |
| Usuarios / roles | 4 / 6 | No se modificaron credenciales ni permisos |
| Sucursales / personal / cajas | 3 / 3 / 2 | Datos anteriores, no creados por esta campaña |
| Productos ahorro / aporte / crédito | 2 / 1 / 1 | Verificar modalidad/vigencia en fase 2 |

Los agregados SQL de dinero son valores diagnósticos de lectura de SQLite, no el oráculo de precisión financiera. Las pruebas de dinero se contrastarán con decimal y los contratos del dominio.

## Registro para fases siguientes

| Caso | Módulo | ID/numero creado | Nombre o referencia QA | Usuario de prueba | Fecha operativa | Resultado/efectos | Evidencia |
|---|---|---|---|---|---|---|---|
| — | — | — | Ningún alta en fase 0 | — | — | Datos conservados | Snapshots |

Crear los datos desde la aplicación/casos de uso, usar nombres ficticios y referencias `QA-UX-20261004-<módulo>-<caso>` donde lo permita el formato. No guardar claves en esta tabla. Los estados terminales necesitan registros separados; los cierres se realizan al final de sus flujos dependientes. No borrar operaciones confirmadas para repetir un caso.
