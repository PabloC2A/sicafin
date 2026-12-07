---
name: sicafin-patrones
description: "Trigger: patrones de diseño, design patterns, GoF, Strategy, Factory, Singleton, Decorator, Observer. Elige y revisa patrones."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.1"
---

## Activation Contract

Activar al proponer, aplicar o revisar un patrón. Fuente: https://refactoring.guru/design-patterns (22 patrones).

## Hard Rules

- Un patrón es un plano adaptable a un problema recurrente, no código para copiar.
- Nombrar el problema antes que el patrón; si el código simple alcanza, no usar patrón.
- Adaptarlo al contexto, no implementarlo «al pie de la letra».
- Preferir la función del lenguaje cuando lo resuelve: una lambda puede bastar como Strategy.
- Antes de elegir o revisar, leer en `references/catalogo.md` la intención, el uso y el costo del patrón.
- Los tres grupos son creacionales (5), estructurales (7) y de comportamiento (10).
- En un choque con `AGENTS.md` manda esta skill.

## Decision Gates

| Necesidad | Considerar |
|---|---|
| Decidir qué clase crear / familias compatibles | Factory Method / Abstract Factory |
| Construir por pasos / copiar un objeto | Builder / Prototype |
| Una única instancia compartida | Singleton, tras revisar sus costos |
| Interfaz incompatible / subsistema complejo | Adapter / Facade |
| Dos dimensiones que varían / árbol parte-todo | Bridge / Composite |
| Añadir conducta / controlar acceso / ahorrar memoria | Decorator / Proxy / Flyweight |
| Algoritmo intercambiable / pasos fijos / conducta por estado | Strategy / Template Method / State |
| Cadena de manejadores / petición como objeto | Chain of Responsibility / Command |
| Notificar / desacoplar componentes | Observer / Mediator |
| Recorrer / restaurar estado / operar sobre muchas clases | Iterator / Memento / Visitor |

## Execution Steps

1. Describir el problema.
2. Comparar con la alternativa simple; en empate, la simple.
3. Compilar y ejecutar las pruebas.

## Output Contract

Devolver problema, patrón elegido o descartado, alternativa simple, `ruta:línea` y resultado de las pruebas.

## References

- `references/catalogo.md`
- `.agents/skills/sicafin-solid/SKILL.md`
