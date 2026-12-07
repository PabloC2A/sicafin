---
name: sicafin-solid
description: "Trigger: SOLID, SRP, OCP, LSP, ISP, DIP, acoplamiento, refactor. Aplica los cinco principios SOLID."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Activar al diseñar o revisar módulos, clases e interfaces. Fuente: Robert C. Martin, https://blog.cleancoder.com/uncle-bob/2020/10/18/Solid-Relevance.html. El código existente no define los principios.

## Hard Rules

- **SRP:** juntar lo que cambia por las mismas razones y separar lo que cambia por razones distintas; no mezclar negocio con interfaz gráfica ni SQL con protocolos.
- **OCP:** un módulo está abierto a extensión y cerrado a modificación.
- **LSP:** quien usa una interfaz no debe verse sorprendido por ninguna implementación; vale para todo subtipo, no solo herencia.
- **ISP:** interfaces pequeñas, para no depender de lo que no se usa.
- **DIP:** depender de abstracciones; la política de alto nivel no depende de detalles de bajo nivel.
- La simplicidad es el objetivo: aplicar el principio donde hay un cambio o una dependencia que lo justifique.

## Decision Gates

| Situación | Acción |
|---|---|
| Una clase cambia por actores o motivos distintos | Separarla |
| Cada variante nueva obliga a editar `if` o `switch` | Extraer la abstracción |
| Una implementación lanza «no soportado» o exige preguntar su tipo | Rediseñar el contrato |
| Un cliente usa pocos miembros de una interfaz grande | Dividirla |
| El negocio menciona SQL, red o UI | Invertir la dependencia |

## Choques con el repositorio

En un choque con `AGENTS.md` manda esta skill. Verificado en `80caceb9`.

- OCP: `src/SICAFIN.Escritorio/MainWindowViewModel.cs:259-270` decide el acceso por tipo concreto.
- SRP y DIP: `src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs:236` mezcla el interceptor gRPC con SQL.

## Execution Steps

1. Identificar quién pide cada cambio y hacia dónde apuntan las dependencias.
2. Contrastar los cinco principios.
3. Compilar y ejecutar las pruebas antes y después.

## Output Contract

Devolver regla, `ruta:línea`, incumplimiento, cambio mínimo y, si choca con una instrucción del repositorio, ambas posiciones.

## References

- `.agents/skills/sicafin-clean-architecture/SKILL.md`
