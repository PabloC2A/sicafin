# SCRUM-81 · Catálogo de errores funcionales

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 3 · 3 · High |

## Objetivo

Cada rechazo de regla de la base se traduce siempre en la aplicación a un código estable (por ejemplo, `E-TES-017`), un mensaje redactado en español de Ecuador con ortografía completa y tildes conforme a `DEC-06`, y una acción sugerida al usuario (como «solicitar reverso»). **Ningún texto de error de la base (ni texto de `RAISE`, ni nombre de tabla, columna o disparador) llega nunca al usuario tal cual.**

> El tipo `Error` (con `Error.Funcional` y `Error.Tecnico`) y el puerto `ITraductorErrores` son de U-01; esta unidad no crea otro tipo de error: implementa `TraductorErrores`, reúne en `CodigosError.cs` las constantes de los códigos estables (`E-…`), redacta en `catalogo_errores.json` todos los mensajes al usuario con ortografía española completa (tildes, `ñ` y puntuación correcta, según `DEC-06`) y registra el traductor en `ModuloComun.cs` en reemplazo del traductor de respaldo de U-01. El catálogo cubre todos los disparadores de `03_datos/modelo-fisico-sqlite/03_disparadores.sql` (familias «Regla de negocio», «Máquina de estados», «Actor y sesión» y genéricos por familia) y las restricciones de integridad; ante cualquier error no catalogado, devuelve `E-DAT-000` con mensaje genérico en español completo y envía el detalle SQL únicamente al log interno de diagnóstico. El traductor resuelve por el nombre del disparador o identificador de restricción, sin depender de mostrar el texto del `RAISE`.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Dominio/Comun/CodigosError.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Errores/TraductorErrores.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Errores/catalogo_errores.json` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)

**QA Engineer**

- `tests/SICAFIN.Pruebas/Infraestructura/TraductorErroresPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-81/CA-n")]`.

- **CA-1.** Todos los disparadores de negocio, máquina de estados y sesión cuentan con código estable (`E-…`) y mensaje en `catalogo_errores.json`; ningún texto crudo de `RAISE`, error SQL ni nombre técnico de tabla, columna o disparador llega al usuario.
- **CA-2.** Todos los mensajes de `catalogo_errores.json` (incluyendo el respaldo genérico `E-DAT-000`) están redactados en español de Ecuador con ortografía completa y tildes conforme a `DEC-06`; `TraductorErroresPruebas.cs` comprueba la cobertura sobre el catálogo de disparadores y la ausencia de texto SQL crudo en las respuestas al usuario.
- **CA-3 (Traducción por código · `ADR-034`).** `ITraductorErrores` identifica cada rechazo por el código `E-…` con que comienza el mensaje del disparador y nunca por su texto; un mensaje sin código se traduce al respaldo genérico `E-DAT-000` y la prueba de cobertura falla, lo que impide incorporar un disparador sin código.

## Depende de o invoca

U-01, SCRUM-80, U-02 (códigos `E-…` en los mensajes de los disparadores)
