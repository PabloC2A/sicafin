# Runbook de respuesta a incidentes (Pablo y Denis)

Guía de 1 página para incidentes de seguridad en frontera `F4` (`ADR.md`), compromiso de sesiones/certificados o exposición de clave. Ninguna evidencia pública ni issue puede incluir contraseñas, tokens, claves privadas, respaldos ni datos personales (`LOPDP`).

## 1. Contención inmediata (primeros minutos)

- **Aislar sin destruir evidencia:** detener acceso remoto o red de la estación comprometida; si el incidente afecta al servidor LAN, suspender acceso de estaciones manteniendo intactos `caja.db` y los logs locales rotados (saneados antes de compartir).
- **Clasificar impacto y UTC:** anotar fecha/hora exacta de detección y de conocimiento en formato UTC (`Z`), equipos afectados, usuario involucrado y si existen datos personales comprometidos.

## 2. Revocación de sesión y certificados (`ADR-032`)

- **Sesiones y credenciales:** revocar de inmediato la `sicafin-sesion` comprometida en `aud_sesion_usuario`, bloquear la cuenta afectada e inspeccionar `aud_bitacora_auditoria` y `v_aud_cadena_rota` para verificar continuidad de eventos.
- **Certificados TLS / CA interna:** si se comprometió el certificado del servidor o la CA interna, emitir nuevo certificado con SAN DNS/IP de la LAN, actualizar el PKCS#12 bajo custodia DPAPI en `sicafin-srv`, reiniciar `SICAFIN` y actualizar el **pinning SPKI** en todas las estaciones cliente.

## 3. Rotación de clave de base de datos (`PRAGMA rekey`, `ADR-031`)

1. Generar y verificar primero un **respaldo cifrado** mediante `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`), validando cabecera no texto plano, `PRAGMA integrity_check = ok` y `SHA-256`.
2. Ejecutar `PRAGMA rekey` (`RotarClave`) con una clave nueva custodiada por **DPAPI (`DataProtectionScope.CurrentUser`)** en la cuenta dedicada `sicafin-srv`.
3. Entregar la nueva clave de recuperación dividida en **dos custodios distintos** de la caja; comprobar que la clave anterior devuelve `SQLite Error 26`.

## 4. Registro obligatorio en `aud_incidente_seguridad` y plazos `LOPDP`

Todo incidente se registra en **`aud_incidente_seguridad`** (solo inserción, sin borrado) junto con referencias saneadas en `aud_evidencia_incidente` (nunca PII cruda ni secretos). Campos obligatorios: `detectado`, `fecha_conocimiento`, `tipo` (`ACCESO_INDEBIDO`, `FUGA`, `ALTERACION`, `PERDIDA`), `afecta_datos_personales`, `titulares_afectados`, `medidas` y, cuando aplique, `riesgo_improbable` con `justificacion_riesgo` (Art. 43).

| Destinatario | Plazo legal (`DEC-68`, LOPDP) | Columna de control |
|---|---|---|
| Encargado → Responsable | **`2` días término** | `notificado_desde_encargado` |
| Autoridad de Protección de Datos, `SEPS` y `CSIRT` | **`5` días término** | `notificado_autoridad`, `notificado_seps`, `notificado_csirt` |
| Titulares afectados (Art. 46) | **`3` días término** (salvo riesgo improbable justificado) | `notificado_titulares` |

## 5. Cierre operativo entre Pablo y Denis

Confirmar integridad de la base (`PRAGMA integrity_check = ok` y `v_aud_cadena_rota` vacía), verificar operación limpia en ventanilla y, si el incidente expuso una falla técnica del software, abrir un issue con [la plantilla de defecto](../../.github/ISSUE_TEMPLATE/defecto-sicafin.md) totalmente saneado para su corrección y revisión cruzada (`@PabloC2A` ↔ `@RDenis19`).

## 4. Postmortem sin culpa (*Blameless Postmortem*)

Tras cualquier incidente de severidad alta o impacto contable/operativo, documentar en máximo 1 página (sin datos personales ni secretos):
1. **Cronología exacta (UTC y hora Ecuador):** detección, contención y recuperación (MTTD / MTTR).
2. **Impacto observado:** ventanas afectadas, usuarios/operaciones impactadas y verificación de `PRAGMA integrity_check` / `v_aud_cadena_rota`.
3. **Causa raíz técnica o de proceso:** por qué falló el sistema o control (nunca culpabilizar personas).
4. **Acciones preventivas con dueño y prueba verificable:** defecto, prueba de regresión y ajuste de runbook.

## 5. Retiro de instalación y disposición segura (*End-of-Life*)

Al retirar un equipo principal o migrar de hardware:
1. Ejecutar cierre de periodo, respaldo cifrado final y verificación `PRAGMA integrity_check = ok` + exportación de reportes legales exigidos por retención (`10`/`15` años en `aud_politica_retencion`).
2. Confirmar restauración íntegra en el hardware destino antes de destruir el origen.
3. Detener y desinstalar el servicio Windows `SICAFIN`, revocar el certificado TLS del servidor retirado, eliminar credenciales DPAPI/archivos `caja.db*` y respaldos locales con borrado seguro, y dejar constancia firmada por ambos custodios (`ADR-031`).
