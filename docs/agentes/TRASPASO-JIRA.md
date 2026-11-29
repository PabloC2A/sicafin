# Actualización de historia y traspaso en Jira

Usar en Jira (`SCRUM`) con autorización y Atlassian MCP; no copiar historiales de chat ni memorias locales.

- **Inicio:** confirmar estado `APPROVED`, asignar responsable, capas del encargo, dependencias y `SHA-256` de la ficha. Si falta una dependencia, dejar explícito qué queda bloqueado.
- **Bloqueo por `ajuste-diseno` o `defecto`:** si surge un vacío o contradicción de ficha/diagramas, enlazar el issue [ajuste-diseno](../../.github/ISSUE_TEMPLATE/ajuste-diseno.md) indicando qué se detiene y qué trabajo independiente continúa. Si aparece un hallazgo independiente, enlazar el issue [defecto](../../.github/ISSUE_TEMPLATE/defecto-sicafin.md).
- **PR abierto:** publicar enlace del PR, SHA vigente, capas cubiertas, `CA-n` verificados y revisión cruzada solicitada (`PabloC2A` ↔ `RDenis19`). No confundir revisión abierta con historia integrada.
- **Merge y cierre parcial por capa:** registrar el commit integrado en `master`. Si falta otra capa (por ejemplo, frontend Avalonia o QA independiente), **no cerrar la historia**: actualizar el avance y conservar la historia abierta indicando qué capa y responsable continúan. Cerrar Jira únicamente cuando todo el alcance `V1` de la unidad quede integrado y verificado.
- **Sin acceso MCP:** devolver el texto preparado como «pendiente de publicar»; nunca afirmar que Jira se actualizó.

**Formato único breve:** `**Entregado:** … · **Evidencia:** … · **Pendiente y responsable:** … · **Decisión requerida:** ninguna / …`
