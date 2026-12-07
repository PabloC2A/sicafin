# Migración del escritorio por fases
Base master f906a586; rama codex/consultas-escritorio; entrega local sin push; dotnet test (MTP).
## Specs
- S1. «haz por fases si porfavor para implementar» — Entregas verificables, una pantalla por vez.
- S2. «no quiero inventarme nada» — Usar contratos reales y el estilo del SICAFIN Desktop; no simular datos ni cambiar permisos.
- S3. «solo muestre por hoja 8 o 10 registro» — Reutilizar la paginación institucional.
- S4. «solo ellos hazlo igual puedes revisar en el jira» — Consultar usuarios aplica en el servidor la misma política vigente de Administrar usuarios y roles, sin permisos nuevos.
- S5. «**¿aplico al listado de roles la misma política que a Usuarios**   este si porfavor igual revisa en el jira si porfavor para que este seguro como se maneja» — Reutilizar esa política en la consulta de roles; cotejar SCRUM-32.
## Tasks
- T1 S1–S4 · inline, verificación independiente · verificado localmente (2805dfe); revisiones adicionales desactivadas por el usuario.
- T2a S1–S3,S5 · inline, verificación independiente · verificado localmente · Fase 1b: Roles y permisos; cotejo Jira en línea pendiente.
- T2b S1–S3 · pendiente · Fase 1b: Suplencias.
- T3 S1–S3 · pendiente · Fase 1c: Cuentas contables, Gobierno y prevención.
- T4 S1–S3 · pendiente · Fase 2: Socios y ventanilla.
- T5 S1–S3 · pendiente · Fase 3: Crédito y cobranza.
- T6 S1–S3 · pendiente · Fase 4: Contabilidad, tesorería y reportes.
- T7 S1–S3 · pendiente · Fase 5: Cumplimiento, privacidad, auditoría y configuración.
## Log
- L1. «haz por fases si porfavor para implementar»
- Se empieza por consultas de pantallas existentes; la ubicación y el estilo se conservan.
- Cliente: RED observado; 95/95 pruebas de escritorio. Riesgo 2: datos de cuentas y autorización. Se comprobó que el servidor autentica la sesión, pero no autoriza esta lectura; se conserva el borrador sin publicar.
- L2. 2026-12-07: «solo ellos hazlo igual puedes revisar en el jira». Se reutiliza el control de aplicación de SCRUM-32; no se amplía la lista de roles ni se modifica Jira.
- Riesgo 2 (autorización de lectura). RED: una sesión sin permiso obtenía resultados. GREEN: 5/5 consultas gRPC, 95/95 escritorio y 14/14 administración; verificador independiente sin bloqueantes.
- Hallazgo de seguridad: la consulta de usuarios autentica sesión pero no valida rol/permiso en servidor. El cliente queda como borrador local hasta confirmar política de lectura y aplicar pruebas de autorización; no publicar.
- L3. «ya hazlo si porfavor continua con lo siguiente y dime si la fase 1 ya termino». El filtro se vuelve a consultar en el servidor después de un alta confirmada; los fallos transitorios conservan las filas y el comprobante. RED reproducido en las tres variantes; 98/98 pruebas de escritorio.
- L4. «`disable`». Se desactivan las revisiones adicionales por solicitud expresa; las pruebas siguen.
- L5. «**¿aplico al listado de roles la misma política que a Usuarios**   este si porfavor igual revisa en el jira si porfavor para que este seguro como se maneja». Se comprueba SCRUM-32 en la ficha local APPROVED; consulta Jira en línea pendiente de sitio y credencial autorizados.
- Riesgo 2 (consulta de permisos e incompatibilidades). RED cliente y servidor; GREEN 5/5 lecturas gRPC y 99/99 escritorio. Verificación independiente sin bloqueantes. No se modifican permisos, reglas de escritura ni roles de la caja.
