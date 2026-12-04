# Ajustes de revisión del PR #76
Rama: feat/escritorio-seguridad-pantallas · base revisada: 672b5b32 · estrategia: ask-on-risk
Runner: .NET 10 y Microsoft Testing Platform, validación local sin publicar.

## Specs
- S1: «Mantener visibles y copiables los errores y resultados en Seguridad y Socios, o que los errores no se cierren solos.»
- S2: «Clasificar el aviso según el resultado real de la operación y su código, no por palabras.» También debe poder notificarse otra vez el mismo error; caso señalado: «Ya existe un rol registrado con ese nombre.» (`E-AUD-019`).
- S3: «Permitir copiar los identificadores de rol y de usuario.»
- S4: «Corregir los textos señalados.» Quitar «Mínimo 6 caracteres» no contractual, usar tratamiento de usted y corregir el estado vacío.
- S5: «Resolver el alcance de `SCRUM-142` con el Product Owner.» No inferir aprobación ni cambiar fichas protegidas.
- S6: «Actualizar la rama con `master` y verificar CI.» La descarga requiere autorización, ejecutar verificaciones locales; publicar y modificar la descripción requieren autorización aparte. La descripción debe dejar de atribuir a CI Linux la prueba TLS y no inventar criterios registrados.

## Tasks
- T1 → S1–S3 · inline · implementado en a0a25f0d; verificado localmente · estimado 250–400 líneas.
- T2 → S4 · inline · implementado en a0a25f0d; verificado localmente · estimado 20 líneas.
- T3 → S5 · Product Owner · pendiente.
- T4 → S6 · base descargada: 96687a28 · integrado en de7cbd7b; CI pendiente por decisión del usuario.

## Log
L1 (2026-12-04): entonces haz lo que menmando a corregir si porfavor
L2: Revisión pública para colaboradores en PR #76: `CHANGES_REQUESTED` sobre `672b5b32`; los cuatro checks de ese commit están verdes. La rama rastreada localmente está en ese SHA; el master local `76df548e` no tiene `96687a28`.
L3: Descarga de origin/master autorizada y verificada. RED: el resultado E-AUD-019 se mostraba como Exito. GREEN: Release estricto, formato y diff check, 9 pruebas de Seguridad de Escritorio, 64 de Escritorio.
L4: Se integró origin/master sin conflicto. Compuerta: 711 correctas, 2 omitidas y 2 fallidas. Se corrigió la referencia directa inadmisible a SICAFIN.Contratos introducida por la prueba y se revalidó sin relajar aserciones: 62/62 dependencias y 9/9 Seguridad Escritorio. El fallo TLS de Kestrel (X509Chain.Build) se reprodujo en copia aislada del SHA original 672b5b32. SQLite verificación y 30/30 casos independientes correctos. El usuario ordenó no subir nada hasta revisar; no se publicó código ni se editó el PR.
