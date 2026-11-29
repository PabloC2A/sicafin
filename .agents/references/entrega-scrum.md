# Contrato operativo de entrega SCRUM

AGENTS.md gobierna el alcance y las autorizaciones. El [flujo del piloto](../../docs/PILOTO_AGENTES.md) organiza la entrega; los perfiles de cada herramienta remiten a las skills del repositorio.

1. Resolver SICAFIN_PLAN_ROOT como ruta absoluta local. Si falta o no contiene el plan y exactamente una ficha de la historia, detener únicamente el trabajo dependiente. Las expresiones históricas ../Planificacion/ y <PLAN>/ en instrucciones describen esa raíz lógica, nunca un permiso para buscar en carpetas superiores. En PowerShell combinar $env:SICAFIN_PLAN_ROOT y el subdirectorio con Join-Path. Planificación permanece en solo lectura.
2. Citar la ficha, revisión y páginas de diagramas utilizadas. Comparar con la base de Git y los criterios; elevar contradicciones de alcance al PO.
3. Resolver Engram contra la raíz absoluta del worktree; consultar CodeGraph con projectPath de ese mismo worktree. No copiar memoria o índices entre equipos. Para instalación y traspaso usar la [preparación por equipo](../../docs/agentes/PREPARACION.md).
4. Ante cambios solicitados corregir en el mismo PR. Para un hallazgo independiente buscar duplicados y preparar seguimiento; publicar solo con autorización. Usar el [traspaso Jira](../../docs/agentes/TRASPASO-JIRA.md) y el [procedimiento LAN](../../docs/agentes/OPERACION-LAN.md) cuando correspondan. Revisión cruzada y CODEOWNERS siguen vigentes.
