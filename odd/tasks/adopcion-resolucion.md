# Adopción documental de resoluciones
Rama: feat/escritorio-seguridad-pantallas · base local inicial 4edd79b4 · entrega local, sin publicación.
Runner: .NET 10 Release / Microsoft Testing Platform. Risk: item 2 (evidencia y acta confidencial), item 4 (ciclo de vida del adjunto y recuperación).

## Specs
- S1 — «Continúa»: siguiente pantalla ofrecida «Adoptar resolución, con el acta firmada». Usar el RPC D4, código y controles institucionales; conservar navegación de encabezado, no fabricar consulta de sesiones o política.
- S2 — Antecedente: «sin inventar nada». Implementar solo el flujo documental sin ejecutar efectos monetarios; tratar validación de quórum, votación y política como autoridad del servidor. Mostrar únicamente un comprobante confirmado.
- S3 — Preservar el flujo de captura compartido y las pantallas pendientes locales. Adjuntar bytes mediante selección explícita; descartar adjunto al cambiar sesión registrada u operador. Verificar recuperación de la misma escritura sin reenviar el acta.

## Tasks
- T1 → S1–S3 · inline con QA independiente por riesgo 2/4 · commit 8572b6d4; revisión nativa aprobada y reconocida; verificaciones automatizadas observadas; validación visual manual no realizada.

## Log
L1: Continúa
L2: El contrato vivo D4 permite acta de 20 MiB, con hash de bytes y UUID de retención. No se consultará un catálogo de administrador desde una sesión de Secretario. La pantalla no inferirá firma ni aprobación. Entrega sin subir al PR.
L3: Prueba independiente RED: al cerrar sesión y entrar con otro operador durante el primer RPC, un reintento reaprovechaba los bytes porque el interceptor leía el token vigente. Corrección acotada: fijar identidad para esa captura, cancelar al cambiar usuario y no conservar los bytes en el verificador. Pruebas locales 11/11, recheck independiente exacto 1/1. Risk: item 2 (confidencialidad del acta), item 4 (cambio de sesión durante reintentos).
L4: Release estricto 0 advertencias/errores. Snapshot aislado del índice: restore bloqueado, formato exit 0 y 11/11. Commit 8572b6d4 con solo esta unidad; conservados los cambios previos compartidos y sin subir al PR. No se ejecutó prueba visual manual.
L5: RDD habilitado. Assess high_risk, 11 archivos, ítem 2 explícito. START de esa unidad devolvió consentimiento v3 (etiqueta medium). Pendiente elección única granted/declined. No se inició captura de revisores. El runtime denegó limpiar los dos temporales de pruebas externos; no se intentó otra vía.
L6: Suite general iniciada sin carga, aún sin resultado al registrar este punto (sesión de terminal 85930). No declarar aprobada ni reiniciarla: recuperar la ejecución existente.
L7: Usuario «granted». Las cuatro revisiones terminaron sin bloqueantes. El reconocimiento exacto devolvió gentle-ai.review-acknowledged/v1 con authority=burned (lineage review-040372f9ddced42e). Avisos no bloqueantes: comprobar recuperación si el RPC informa éxito con comprobante inválido; unificar la comparación de ambos comprobantes; reutilizar el rol declarado al filtrar el menú sin quitar la exclusión de Auditor. No se editó el candidato ni se publicó.
L8: Suite Release sin carga finalizada con salida 0: 855 totales, 854 correctas, 0 errores y 1 omitida (VentanillaConcurrentePruebas.ProcesoHijoEscrituraSinConfirmar, auxiliar de CA-2; solo se ejecuta como proceso hijo). Sin prueba manual y sin publicación.
