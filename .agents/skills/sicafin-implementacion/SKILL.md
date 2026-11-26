---
name: sicafin-implementacion
description: Runbook paso a paso para implementar unidades APPROVED de 07_especificaciones_ia/unidades/ respetando propiedad crea/extiende, estándares .NET 10 y validación cruzada EGM.
---

# Skill: Implementación de Unidades SICAFIN

Este procedimiento guía la implementación limpia, verificable y ordenada de cualquier unidad de especificación en `07_especificaciones_ia/unidades/` (`U-00`, `U-01` o `SCRUM-nn`).

## Paso 1. Verificación de precondiciones y estado
1. Abrir `07_especificaciones_ia/01_PLAN.md` y confirmar:
   - Que la unidad corresponde a la **V1** y posee estado **`APPROVED`** (nunca implementar unidades `DRAFT` de V2 ni tareas exclusivas de diseño o piloto humano como `SCRUM-88`).
   - Que todas sus dependencias declaradas ya están integradas.
2. Leer `07_especificaciones_ia/00_ESPECIFICACION_GENERAL.md` y la ficha completa `07_especificaciones_ia/unidades/<UNIDAD>.md`.
3. Inspeccionar únicamente los diagramas de `01_diagramas/` y tablas de `database/sqlite/` citados en la ficha.

## Paso 2. Auditoría de propiedad de archivos (`crea` vs `extiende`)
1. Listar los archivos permitidos para el rol asignado (`Software Architect`, `Backend Developer`, `Frontend Developer`, `QA Engineer`).
2. Clasificar cada archivo según la marca de la ficha (`DEC-81`):
   - **`crea`:** el archivo se introduce por primera vez en esta unidad.
   - **`extiende`:** el archivo ya fue creado por una unidad anterior (`U-00`, `U-01` u otra previa); agregar únicamente el registro, mapeo, método gRPC o pantalla nueva sin modificar ni eliminar código existente.
3. Si extender exige alterar una firma existente o contradice un disparador SQLite, **detenerse y reportar AMBIGÜEDAD**.

## Paso 3. Ejecución coordinada por rol
1. **Contrato primero (`arquitecto`):**
   - Definir o extender el contrato `.proto` en `src/SICAFIN.Contratos/`.
   - Confirmar reglas de dependencia en `Directory.*.props` y `tests/SICAFIN.Pruebas/Arquitectura/`.
2. **Pruebas y construcción en paralelo (`qa`, `backend`, `frontend`):**
   - **`qa`:** redactar pruebas de aceptación en `tests/SICAFIN.Pruebas/` desde los criterios `CA-n`, marcando `[Trait("Historia", "<UNIDAD>")]` y `[Trait("Criterio", "<UNIDAD>/CA-n")]`, sobre copia temporal de `caja-inicial.db` (`BaseDePrueba`). Verificar códigos exactos de `Error.Funcional` y rechazo de disparadores.
   - **`backend`:** implementar dominio (`long` centavos, `MidpointRounding.AwayFromZero`, `Guid.CreateVersion7()`), reglas de negocio en el dominio (`ADR-034`), aplicación (`Resultado<T>`, puertos en `SICAFIN.Aplicacion/Puertos/`), repositorios con Dapper (`ADR-035`), infraestructura (`Pooling=False`, `AsyncLocal` en `ctx_sesion()`, `BEGIN IMMEDIATE … COMMIT`, `ADR-031`, `ADR-032`) y módulo gRPC en `src/SICAFIN.Servicio/Modulos/`, aplicando `DEC-06` en identificadores.
   - **`frontend`:** implementar ViewModel (`ObservableObject` de `CommunityToolkit.Mvvm`, `IPantalla`) y vista Avalonia/FluentAvalonia en `src/SICAFIN.Escritorio/` contra `SICAFIN.Contratos` (sin bloqueo por maquetas visuales conforme `DEC-78`; prohibido referenciar `Infraestructura.Reportes`, `Datos` o `Dominio`; PDFs recibidos desde servidor).

## Paso 4. Validación técnica obligatoria
Ejecutar en la raíz del repositorio:

```powershell
dotnet restore SICAFIN.slnx --locked-mode
dotnet build SICAFIN.slnx -warnaserror
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"
dotnet format SICAFIN.slnx --verify-no-changes
```

- Ante cualquier fallo, corregir sin superar **`MAX_RETRIES = 2`** intentos consecutivos sobre la misma causa; si persiste al segundo fallo, documentar diagnóstico y escalar.

## Paso 5. Revisión cruzada independiente (`Productor ≠ Revisor`)
1. Transferir el diff, los archivos tocados y la salida de los comandos al agente o rol **`revisor-critico`** (sesión independiente en solo lectura estricta sin `Edit`, `Write` ni `Bash`).
2. Confirmar veredicto **`APROBADO`**, ejecutar revisión cruzada humana (**Pablo Criollo revisa la UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo**) y someter la unidad a aceptación final exclusiva de **Pablo Criollo** (Product Owner).
3. Verificar que ninguna carpeta protegida (`database`, `docs/LICENCIAS_TERCEROS.md`, `00_gobernanza` a `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto`, `Leyes`) ni secretos hayan sido tocados: rige **protección de rama principal (solo PR) + `.github/CODEOWNERS` (`database/**` → `@PabloC2A`) + aprobación obligatoria del propietario + trabajo `proteccion-datos` en CI** (o WSL2). Las excepciones controladas sobre `database/sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras; cada PR exige pruebas antes y después, revisión independiente, aprobación del PO y trazabilidad (`excepcion-scrum-82`, `excepcion-u-02` o referencia de la unidad propietaria en retiros de clase III).
4. En cualquier ajuste documental aprobado, aplicar los cuatro criterios de edición (`SICAFIN_SEGS.md` §26): corregir en el lugar sin marcas históricas, fusionar duplicados, eliminar lo cerrado y registrar trazabilidad solo en control de versiones y una línea por versión en `00_gobernanza/HISTORIAL.md`.
