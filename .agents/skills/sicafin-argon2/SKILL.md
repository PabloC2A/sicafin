---
name: sicafin-argon2
description: "Trigger: Argon2, Argon2id, Konscious.Security.Cryptography.Argon2, hash de contraseñas, password hashing, KDF, PHC, salt, FixedTimeEquals. Enseña cuándo, dónde y cómo usar Konscious.Security.Cryptography.Argon2 1.3.1 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y audita hashing de contraseñas y derivación de claves (*KDF*) en C# 14 / .NET 10 con **`Konscious.Security.Cryptography.Argon2` 1.3.1** (`net8.0`). Fuentes: XML docs compilados de `Konscious.Security.Cryptography.Argon2 1.3.1` (20 miembros, 0 obsoletos) y recomendaciones OWASP Password Storage / RFC 9106.

## Hard Rules

- **Usar siempre `Argon2id`**, nunca `Argon2d` (vulnerable a *side-channel* de caché) ni `Argon2i` (más débil frente a GPUs/ASICs que `Argon2id`).
- **Generar una sal criptográfica única por contraseña** de al menos 16 bytes con `RandomNumberGenerator.GetBytes(16)` (nunca `Random`, nunca sal fija, nunca reutilizar sal).
- **Configurar `MemorySize` en KiB** (NO en bytes ni en MiB) respetando pisos OWASP mínimos: p. ej. `MemorySize = 19_456` (19 MiB), `Iterations = 2`, `DegreeOfParallelism = 1` o `MemorySize = 65_536` (64 MiB), `Iterations = 3`, `DegreeOfParallelism = 4`, y salida `GetBytes(32)` (256 bits).
- **Persistir en formato PHC estándar** (`$argon2id$v=19$m=<kib>,t=<iter>,p=<par>$<salt-b64>$<hash-b64>`) para soportar migración transparente de parámetros y re-hash automático al autenticar.
- **Comparar hashes en tiempo constante**: usar `CryptographicOperations.FixedTimeEquals(esperado, calculado)` (nunca `SequenceEqual` ni `==` sobre strings).
- **Liberar memoria sensible**: envolver `Argon2id` en `using var`, limpiar arreglos de bytes de contraseña/clave con `CryptographicOperations.ZeroMemory(buffer)` en `finally`.
- **Cuándo SÍ vs cuándo NO usar Argon2**: usar para **contraseñas humanas** y **derivación de claves desde passphrases**; **no usar** para hashes de integridad de archivos/cadenas de auditoría (usar `SHA256`), ni para tokens aleatorios de alta entropía/JWT/API keys (usar `HMACSHA256`/`SHA256`), ni para claves ya aleatorias de 256 bits (usar `HKDF`).

## Decision Gates

| Necesidad | Leer |
|---|---|
| API completa de `Argon2id` 1.3.1, formato PHC, verificación en tiempo constante, parámetros OWASP y antipatrones en C# 14 | `references/api-y-patrones.md` |

## Execution Steps

1. Confirmar que el secreto es una contraseña o *passphrase* de baja entropía (si es dato público o token aleatorio de 256 bits, usar `SHA256`/`HMACSHA256`).
2. Elegir parámetros (`MemorySize` en KiB, `Iterations`, `DegreeOfParallelism`) medidos en el hardware objetivo (~100–300 ms por hash).
3. Implementar `Hashear` (sal aleatoria + `Argon2id` + formato PHC) y `Verificar` (parsear parámetros almacenados + `FixedTimeEquals` + `ZeroMemory`).
4. Probar que dos hashes de la misma contraseña son distintos, que la verificación acepta la correcta, rechaza alteraciones de 1 bit y soporta re-hash cuando suben los parámetros.

## Output Contract

Implementación completa de `Argon2id` 1.3.1 en C# 14 con formato PHC, comparación en tiempo constante, limpieza de memoria y pruebas verificadas.

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-asvs/SKILL.md`
