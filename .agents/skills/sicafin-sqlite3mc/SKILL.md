---
name: sicafin-sqlite3mc
description: "Trigger: SQLite3MC, SQLite3 Multiple Ciphers, cifrar SQLite, PRAGMA key, rekey, SQLCipher, base cifrada. Diseña, revisa y migra cifrado."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Consultor, arquitecto, revisor y generador de código para SQLite3 Multiple Ciphers. Fuente: https://github.com/utelle/SQLite3MultipleCiphers y su documentación. Probado con `SQLite3MC.PCLRaw.bundle` **2.7.1** (SQLite 3.54.1).

## Hard Rules

- Antes de recomendar, determinar: cifrado en uso, base nueva o existente, compatibilidad exigida y si prima seguridad o interoperabilidad. Si no se sabe, declarar el supuesto.
- Comprobar `SELECT sqlite3mc_version()`: la documentación publicada describe funciones **aún no liberadas**.
- Orden: `PRAGMA cipher` → parámetros → `PRAGMA key`. La clave antes cifra con otro algoritmo **sin error**.
- Con `Microsoft.Data.Sqlite` y `Password`, configurar el cifrado por URI.
- Verificar siempre: leer `sqlite_master` tras la clave y confirmar el cifrado y que la cabecera no sea texto plano. Parámetros mal escritos se ignoran en silencio.
- Advertir: HMAC desactivado, pocas iteraciones, modo `legacy`, `rc4`, `aes128cbc`/`aes256cbc` (sin integridad), cabecera en claro, claves raw mal formadas.
- Claves nunca en código, repositorio, logs ni salida.
- Antes de `rekey` o migrar: copia verificada, sin transacción abierta.

## Cifrado para proyectos nuevos

Orden preferido, salvo exigencia de compatibilidad: `aes256gcm` → `aegis` → `ascon128` → `chacha20` → `sqlcipher`.

**`aes256gcm` no existe en 2.7.1** (`Cipher 'aes256gcm' unknown`): hoy empezar por `aegis`. Evitar `rc4`, `aes128cbc` y `legacy`.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Cuándo sí/no usar SQLite3MC, patrones C# 14 y antipatrones/cifrados obsoletos | `references/cuando-usar-y-patrones.md` |
| Elegir cifrado, KDF, integridad, memoria, aceleración | `references/cifrados.md` |
| PRAGMA, URI, funciones SQL, validar secuencias | `references/pragmas.md` |
| Crear, abrir, rekey, quitar cifrado, WAL, copias, migraciones | `references/ciclo-de-vida.md` |
| C#, EF Core, VB.NET, F#, PowerShell, Bash, plataformas | `references/codigo.md` |
| Arquitectura, gestión de claves, revisión de configuración | `references/arquitectura.md` |

## Choques con el repositorio

SICAFIN usa `cipher=sqlcipher&legacy=4` (`src/SICAFIN.Infraestructura.Datos/Conexion/FabricaConexiones.cs:96`, `ADR-031`); la documentación desaconseja `legacy` para bases nuevas. Cambiarlo es decisión de `ADR`: no tocarlo por esta skill.

## Execution Steps

1. Determinar contexto y versión.
2. Leer la referencia.
3. Proponer, probar sobre una copia y verificar.

## Output Contract

Secciones: **Objetivo**, **Configuración recomendada**, **Análisis de seguridad**, **Código** (por qué funciona, requisitos, cuidados), **Riesgos**, **Buenas prácticas**. Citar la función exacta de SQLite3MC y marcar lo no probado.

## References

- `references/cuando-usar-y-patrones.md`
- `references/cifrados.md`
- `references/pragmas.md`
- `references/ciclo-de-vida.md`
- `references/codigo.md`
- `references/arquitectura.md`
- `.agents/skills/sicafin-sqlite-regulatorio/SKILL.md`
