---
name: sicafin-windows
description: "Trigger: certificado, CA, TLS, PKI, DPAPI, servicio Windows, firewall, NTFS, visor de eventos, firma, instalador. Opera Windows seguro."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.1"
---

## Activation Contract

Activar al diseñar, programar u operar certificados, secretos, servicios o red en Windows 11 (26H2). Fuente: documentación de Microsoft en https://learn.microsoft.com/.

## Hard Rules

- Cambiar un equipo (almacenes de certificados, servicios, firewall, permisos, hora) exige destino identificado y autorización explícita; probar antes en memoria.
- Claves privadas, PKCS#12, contraseñas y claves de base nunca van al repositorio, a la salida ni a los logs.
- A las estaciones llega solo la parte pública de la CA y su huella SPKI.
- El certificado de servidor lleva SAN con DNS e IP y uso «autenticación de servidor».
- Nunca desactivar la validación TLS para «que conecte».
- DPAPI `CurrentUser` solo lo descifra la misma cuenta; planificar recuperación antes de cambiar cuenta o equipo.
- Servicios con cuenta de mínimo privilegio, nunca `LocalSystem` por comodidad.
- Firmar siempre con SHA-256 y sello de tiempo.
- La firma con CA interna no satisface Smart App Control: comprobar su estado en cada equipo antes de distribuir.
- Los hechos con fecha se comprueban de nuevo con búsqueda web antes de decidir.

## Decision Gates

| Necesidad | Leer |
|---|---|
| CA, emisión, SAN, cadena, pinning, rotación | `references/certificados.md` |
| Servicio, cuenta, perfil, DPAPI, visor de eventos | `references/servicio-dpapi.md` |
| Firewall, permisos, hora, firma, instalador | `references/red-instalacion.md` |
| Versión vigente, vencimientos y cambios recientes | `references/vigencia-2026-12.md` |

## Pendientes en el repositorio

Observado, sin cambiar reglas:

- La firma con CA interna decidida (`D3` en `docs/agentes/OPERACION-LAN.md`) no contempla Smart App Control.
- No hay instalador (`.iss`), reglas de firewall ni permisos NTFS sobre la base, ni el paso a paso de la CA en `docs/agentes/OPERACION-LAN.md`.
- Esa guía pide `LoadUserProfile = true`; Microsoft indica que el administrador de servicios ya carga el perfil.
- El origen de eventos `SICAFIN` (`src/SICAFIN.Servicio/Host/ServidorGrpc.cs:374`) no se registra en el código.
- El cliente no comprueba revocación (`src/SICAFIN.Escritorio/Servicios/CanalServicio.cs:746`).

## Execution Steps

1. Identificar equipo, cuenta y si hay autorización.
2. Consultar el estado actual.
3. Probar fuera del equipo real.
4. Aplicar, verificar y anotar cómo revertir.

## Output Contract

Devolver comandos, equipo destino, resultado observado, reversión y lo no verificado.

## References

- `references/certificados.md`
- `references/servicio-dpapi.md`
- `references/red-instalacion.md`
- `references/vigencia-2026-12.md`
- `.agents/skills/sicafin-devops-operacion/SKILL.md`
- `docs/agentes/OPERACION-LAN.md`
