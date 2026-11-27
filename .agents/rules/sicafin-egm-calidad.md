---
trigger: always_on
description: Reglas obligatorias EGM de calidad, separación Productor ≠ Revisor, tiering económico y circuito anti-bucle.
---

# Reglas EGM de Calidad y Orquestación (Antigravity)

Todo flujo multi-agente o individual sobre **SICAFIN** cumple estas reglas de ingeniería y eficiencia (**EGM**):

## 1. Separación estricta `Productor ≠ Revisor` y revisión cruzada humana
- El agente o rol que produce código de producción o pruebas de aceptación **nunca aprueba su propio trabajo**. En la verificación humana rige revisión cruzada (**Pablo Criollo revisa la UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo**) y aprobación final exclusiva de Pablo Criollo como Product Owner.
- Toda unidad implementada exige doble validación independiente:
  1. **Pruebas de aceptación (`qa`):** redactadas desde los criterios de la ficha `07_especificaciones_ia/unidades/<UNIDAD>.md`, comprobando códigos exactos de `Error.Funcional` y rechazo real de los disparadores SQLite sobre copia temporal de `caja-inicial.db`.
  2. **Auditoría crítica (`revisor-critico`):** revisión en solo lectura estricta sobre el diff, arquitectura, dinero `long`, seguridad (`ADR-031`, `ADR-032`), `crea`/`extiende` y compilación limpia, emitiendo `APROBADO` o `CAMBIOS_REQUERIDOS`.

## 2. Asignación económica de modelos por complejidad
- **Modelo económico (ligero):** búsquedas puntuales en fichas, índices o catálogos y lecturas mecánicas.
- **Modelo intermedio (estándar):** implementación diaria de dominio, aplicación, persistencia, UI Avalonia, pruebas xUnit y análisis de producto/normativo.
- **Modelo potente (avanzado):** reservado exclusivamente para revisión crítica independiente (`revisor-critico`), diseño de contratos/arquitectura (`arquitecto`) o escalamiento tras dos fallos consecutivos.

## 3. Circuito anti-bucle (`MAX_RETRIES = 2`)
- Límite máximo de reintentos automáticos sobre un mismo error de compilación, fallo de prueba o bloqueo SQLite: **`MAX_RETRIES = 2`**.
- Al producirse un segundo fallo consecutivo sobre el mismo punto:
  1. Detener inmediatamente la edición repetitiva del código.
  2. Documentar el comando ejecutado, el mensaje de error exacto, la traza relevante y la causa raíz observada.
  3. Escalar la incidencia al rol `arquitecto`, al `revisor-critico` o al responsable humano (revisión cruzada Pablo Criollo ↔ Denis Ruiz; aprobación final exclusiva de Pablo Criollo como PO).

## 4. Propiedad de archivos y verificación mínima
- **Propiedad compartida (`DEC-81`):** respetar estrictamente la etiqueta **crea** vs **extiende** de cada unidad. Queda prohibido reescribir o eliminar código aportado por unidades previas al extender archivos compartidos (`Program.cs`, `RegistroServicios.cs`, `ModuloComun.cs`, `MainWindow`, `ManejadoresDeTipo`).
- **Compuerta de calidad local:** antes de entregar cualquier cambio para revisión crítica, verificar:
  - `dotnet build SICAFIN.slnx -warnaserror` (cero advertencias)
  - `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"` (100 % en verde, con `[Trait("Historia", ...)]` y `[Trait("Criterio", ...)]`)
  - `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"`
  - `dotnet format SICAFIN.slnx --verify-no-changes`
