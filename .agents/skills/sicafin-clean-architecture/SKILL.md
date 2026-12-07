---
name: sicafin-clean-architecture
description: "Trigger: Clean Architecture, capas, regla de dependencia, casos de uso, adaptadores, puertos. Aplica Clean Architecture."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Activar al ubicar código o revisar dependencias entre capas. Fuente: Robert C. Martin, https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html.

## Hard Rules

- **Regla de dependencia:** las dependencias de código apuntan solo hacia adentro; un círculo interno no nombra nada de uno externo.
- **Entidades:** reglas de negocio generales, las que menos cambian.
- **Casos de uso:** reglas propias de la aplicación; orquestan entidades.
- **Adaptadores:** controladores, presentadores y gateways convierten formatos; todo SQL queda en su parte de base de datos.
- **Frameworks y drivers:** UI, web y base de datos son detalles externos, con poco código de pegamento.
- Cruzar fronteras invirtiendo la dependencia: puerto declarado adentro, implementación afuera.
- Cruzar con datos simples en la forma que conviene al círculo interno; nunca entidades ni filas de base de datos.
- El negocio se prueba sin UI, base de datos ni servidor.
- Los cuatro círculos son esquemáticos; la regla de dependencia no es opcional.

## Decision Gates

| Situación | Acción |
|---|---|
| Un caso de uso necesita E/S | Declarar un puerto adentro |
| Un controlador o interceptor decide negocio o consulta SQL | Moverlo a su círculo |
| Un tipo del framework entra a un caso de uso | Convertirlo en el adaptador |

## Choques con el repositorio

En un choque con `AGENTS.md` manda esta skill. Verificado en `80caceb9`.

- `src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs:236-316`: el interceptor abre conexiones y ejecuta SQL.
- Las carpetas de `src/SICAFIN.Aplicacion/` se llaman `D3`, `D4`, `D8`: no expresan el caso de uso (Screaming Architecture).

## Execution Steps

1. Asignar cada tipo a un círculo.
2. Revisar nombres importados y datos que cruzan.
3. Compilar y ejecutar las pruebas.

## Output Contract

Devolver regla, `ruta:línea`, incumplimiento, cambio mínimo y, si choca con una instrucción del repositorio, ambas posiciones.

## References

- `.agents/skills/sicafin-solid/SKILL.md`
