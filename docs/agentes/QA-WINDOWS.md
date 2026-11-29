# QA de escritorio y servicio
**Decisión de liberación:** registrar por separado (1) resultado funcional de SICAFIN, (2) ciclo de soporte de la edición del SO y (3) soporte de esa combinación por .NET. Un resultado positivo en una columna no cambia las otras. Si falta evidencia de soporte, no anunciar ese destino como soportado; elevar la decisión de distribución una sola vez.

Referencia consultada el 28-11-2026: el [soporte general de Windows 10 22H2](https://learn.microsoft.com/en-us/lifecycle/announcements/windows-10-22h2-end-of-support-update) terminó el 14-10-2025. Las ediciones LTSC tienen ciclos propios. [ESU](https://learn.microsoft.com/en-us/windows/whats-new/extended-security-updates) proporciona actualizaciones de seguridad a equipos elegibles inscritos, no soporte general. La [matriz del proveedor para .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md#windows) no enumera Windows 10 22H2 en su tabla de escritorio consultada. No extender las excepciones de Windows Server a los clientes. Para Windows 11 también se debe identificar versión y edición, no solo la marca comercial. Revisar ambas fuentes cuando cambie el destino o antes de una liberación, no en cada tarea.

Para cada criterio registrar precondición, acción, resultado esperado y efecto observable. Vincular prueba y SHA. El rol QA obtiene el resultado esperado de la ficha y del diagrama, no del mensaje del implementador.

| Destino | Edición/build y arquitectura | Artefacto SHA-256 | CA y escenario | Resultado / evidencia |
|---|---|---|---|---|
| Windows 10 x64 | pendiente | pendiente | pendiente | no ejecutado |
| Windows 11 x64 | pendiente | pendiente | pendiente | no ejecutado |

Usar la matriz para cambios de escritorio, instalación, distribución o integración Windows. Registrar por separado el equipo cliente y el servidor cuando sean distintos. No mezclar resultados de binarios diferentes. Sin ejecución en un destino, la compatibilidad de ese destino queda pendiente.

En Avalonia verificar el efecto visible; en gRPC el resultado y código de error; en SQLite el estado persistido y la auditoría aplicable. Usar datos sintéticos. Para un defecto: adjuntar evidencia saneada, esperado/observado y entorno. No repetir toda la matriz por un cambio de documentación.
