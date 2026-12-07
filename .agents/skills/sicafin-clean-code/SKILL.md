---
name: sicafin-clean-code
description: "Trigger: clean code, código limpio, Uncle Bob, funciones largas, nombres, comentarios, duplicación. Aplica Clean Code 2.ª edición."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "3.0"
---

## Activation Contract

Activar al escribir o revisar legibilidad. Fuente: Robert C. Martin, «Clean Code», **segunda edición** (Pearson, 2026). El código existente no sirve de justificación. Antes de citar una regla, ver en `references/segunda-edicion.md` cuánto de ella está verificado.

## Hard Rules

- Son **guías, no leyes**: se aplican según el problema; con todo lo demás igual, mandan.
- **Todo pequeño, bien nombrado, organizado y ordenado**, pensando en quien no conoce el código.
- **Funciones:** pequeñas, casi todas de pocas líneas; si un fragmento puede nombrarse bien, extraerlo. El nombre es un verbo y la llamada se lee como prosa.
- **Argumentos:** cada uno añade carga para entender; cuantos menos, mejor. Sin banderas.
- **Nombres:** revelan intención, no desinforman y forman un sistema coherente.
- **Comentarios:** un mal necesario; primero expresarse en código. Sin código comentado ni historial.
- **Errores:** preferir excepciones a códigos de error, atendiendo sus reservas; separar el `try/catch`.
- **Diseño:** SRP (separar lo que pide gente distinta), OCP y DIP: la política de alto nivel no depende de detalles.
- **YAGNI** es una pregunta: ¿y si no hace falta? Dar espacio al cambio solo si el negocio lo va a pedir.
- La estructura extra tiene costo cognitivo: justificarla.
- **Pruebas** antes de refactorizar y en verde en cada paso; limpias y poco acopladas.
- **Boy Scout:** dejar el código mejor de lo que se encontró.

## Decision Gates

| Situación | Acción |
|---|---|
| Hace falta un comentario para explicar qué hace | Extraer y nombrar |
| Un `switch` cuyos casos van a crecer | Considerar OCP |
| La abstracción no responde a un cambio previsible | No añadirla |

## Choques con el repositorio

En un choque con `AGENTS.md` manda esta skill. Verificado en `80caceb9`.

- Errores: `AGENTS.md` exige `Resultado<T>` y cero excepciones de flujo. El libro matiza esta preferencia en un apartado cuyo texto no está verificado: no cambiar el manejo de errores sin leerlo.
- Tamaño (conteo aproximado en `src/`): 89 métodos pasan de 60 líneas, 27 de 100; `AdoptarResolucion` en `src/SICAFIN.Aplicacion/D4/ServicioRegistrarSesionYResoluciones.cs:590` tiene 248.
- Argumentos: `Reconstruir` (25) y `Crear` (21) en `src/SICAFIN.Dominio/PersonasSociosYOrganos/Persona.cs:775` y `:597`.
- DRY: `MostrarMensaje` duplicado en dos ViewModels; la idempotencia por huella se repite en servicios de `D3`, `D12` y `D13`.

## Execution Steps

1. Tener pruebas en verde.
2. Refactorizar en pasos pequeños.
3. Compilar y ejecutar las pruebas.

## Output Contract

Devolver regla, `ruta:línea`, incumplimiento, cambio mínimo y, si choca con una instrucción del repositorio, ambas posiciones.

## References

- `references/segunda-edicion.md`
- `.agents/skills/sicafin-solid/SKILL.md`
