---
name: sicafin-asvs
description: "Trigger: OWASP ASVS, seguridad, autenticación, sesiones, autorización, cifrado, TLS, validación, logs. Verifica requisitos ASVS 5.0."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al diseñar, escribir o verificar controles de seguridad. Fuente: OWASP ASVS 5.0.0 (17 capítulos, 345 requisitos), https://github.com/OWASP/ASVS/tree/v5.0.0/5.0/en.

## Hard Rules

- Citar con versión: `v5.0.0-<capítulo>.<sección>.<requisito>`.
- Cada requisito se cumple o falla, con evidencia. Una recomendación no es un requisito.
- Niveles acumulativos: 1 (70), 2 (1 y 2: 253), 3 (los 345). La mayoría de aplicaciones debe buscar el 2.
- El nivel se decide por riesgo y sensibilidad: este proyecto exige el 2. Un requisito de nivel 3 se informa como recomendación.
- Los requisitos de documentación y su implementación se verifican por separado.
- Excluir solo lo que no aplica (WebSocket, OAuth, WebRTC), dejando el motivo.
- El alcance de ASVS son aplicaciones y servicios web: en otro tipo, declarar la adaptación por requisito, sin descartar capítulos enteros por analogía.
- No tomar un requisito de memoria: leer su archivo de `references/`.
- En un choque con `AGENTS.md` manda esta skill.

## Decision Gates

| Tema | Capítulos | Archivo |
|---|---|---|
| Inyección, validación, web, API, archivos | V1-V5 | `references/v01-v05.md` |
| Autenticación, sesiones, autorización, tokens, OAuth | V6-V10 | `references/v06-v10.md` |
| Criptografía, TLS, secretos, datos, código, logs, WebRTC | V11-V17 | `references/v11-v17.md` |

## Choques con el repositorio

En un choque con `AGENTS.md` manda esta skill. Revisión parcial de autenticación y sesiones en `80caceb9`; el resto, sin verificar. Nivel exigido al proyecto: 2 (decisión de Pablo Criollo, 2026-12-03).

- 6.2.1 [1]: la contraseña inicial no tiene longitud mínima (`src/SICAFIN.Aplicacion/D13/ServicioAdministrarUsuariosYRoles.cs:257`).
- 6.2.2 [1]: el usuario no puede cambiarla; diferido a V2 (`src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto:546`).
- 6.3.3 [2]: el inicio de sesión solo pide contraseña (`src/SICAFIN.Aplicacion/D13/ServicioIniciarSesion.cs:119`).
- 6.3.8 [3], sobre el nivel exigido: un usuario inexistente responde sin calcular la derivación, con distinto tiempo (mismo archivo).
- 7.3.2 [2]: solo hay expiración por inactividad (`src/SICAFIN.Servicio/Sesion/ValidadorSesion.cs:273-282`).

## Execution Steps

1. Confirmar el alcance.
2. Seleccionar los requisitos aplicables.
3. Buscar evidencia en código, configuración, pruebas y documentación.
4. Antes de un veredicto, leer el texto oficial del requisito.

## Output Contract

Por requisito: identificador, nivel, `cumple` / `falla` / `no aplica` / `sin verificar`, evidencia `ruta:línea` y cambio mínimo. Sin evidencia es `sin verificar`.

## References

- `references/v01-v05.md`
- `references/v06-v10.md`
- `references/v11-v17.md`
- `.agents/skills/sicafin-auditoria-adversarial/SKILL.md`
