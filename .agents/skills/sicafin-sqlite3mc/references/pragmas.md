# PRAGMA, URI y funciones SQL

## Secuencia correcta

```sql
PRAGMA cipher = 'sqlcipher';   -- 1. esquema (si no es el predeterminado, chacha20)
PRAGMA legacy = 4;             -- 2. parámetros del esquema
PRAGMA key = '<clave>';        -- 3. clave
SELECT count(*) FROM sqlite_master;   -- 4. comprobar
```

`PRAGMA key` responde `ok` **aunque la clave sea errónea**: solo la lectura lo revela (`file is not a database`).

| Secuencia incorrecta | Efecto probado | Corrección |
|---|---|---|
| `key` antes de `cipher` | La base queda cifrada con `chacha20`, aunque `PRAGMA cipher` diga otra cosa | `cipher` primero |
| `Password` en la cadena y luego `PRAGMA cipher` | Igual: la biblioteca ya envió la clave | Cifrado en la URI |
| PRAGMA mal escrito (`kfd_iter`) | Sin error, sin efecto | Leer el valor de vuelta |
| Parámetro URI mal escrito (`legcy=4`) | Sin error: se usa el valor por defecto | Verificar tras abrir |
| `cipher` inexistente | Error explícito | |
| PRAGMA de cifrado en una transacción | No se deshace; `rekey` falla | Fuera de transacciones |

## Clave

| PRAGMA | Función | Notas |
|---|---|---|
| `key` / `hexkey` | Abre o define la clave | Vacía = **sin cifrado** |
| `rekey` / `hexrekey` | Cifra, cambia clave o quita cifrado | Vacía = descifra |

Clave raw: `raw:<64 hex>` o `x'<64 hex>'` (con sal, 96). Solo `chacha20`, `sqlcipher`, `ascon128`, `aegis`, `aes256gcm`. Probado:

- `raw:` con longitud errónea: error.
- `x'...'` con longitud errónea: **se acepta como frase corriente**.
- `raw:` con `aes256cbc`: **se acepta como frase corriente**.

## Generales

| PRAGMA | Función |
|---|---|
| `cipher` | Selecciona el esquema |
| `cipher_salt` | Lee o fija la sal (32 hex) |
| `hmac_check` | `0` solo para recuperar datos, sobre una copia |
| `encrypt_temp_db` | Cifra temporales; solo se puede activar |
| `rekey_salt` | Regenerar o borrar la sal antes de `rekey` |
| `memory_security` | `0`, `1`/`FILL`, `2`/`LOCK`; requiere compilación específica |

## Parámetros por esquema

| Parámetro | Esquemas | Por defecto | Nota |
|---|---|---|---|
| `legacy` | `sqlcipher` 0-4, `chacha20`, `aes*cbc`, `rc4` fijo 1 | 0 | Solo compatibilidad |
| `legacy_page_size` | los anteriores | 4096 o 0 | Potencia de 2 |
| `kdf_iter` | `sqlcipher`, `chacha20`, `ascon128`, `aes256cbc`, `aes256gcm` | 256000 / 64007 / 4001 | |
| `fast_kdf_iter` | `sqlcipher` | 2 | Clave del HMAC |
| `hmac_use` | `sqlcipher` | 1 | No desactivar |
| `hmac_pgno` | `sqlcipher` | 1 | 0 nativo, 1 LE, 2 BE |
| `hmac_salt_mask` | `sqlcipher` | 0x3a | |
| `kdf_algorithm` | `sqlcipher` | 2 (`sha512`) | 0 SHA1, 1 SHA256 |
| `hmac_algorithm` | `sqlcipher` | 2 (`sha512`) | |
| `hmac_algorithm_compat` | `sqlcipher` | 1 | Deriva como SQLCipher original |
| `plaintext_header_size` | AEAD, `chacha20`, `sqlcipher` | 0 | `sqlcipher`: múltiplo de 16 |
| `tcost`, `mcost`, `pcost` | `aegis`, `aes256gcm` | 2, 19456, 1 | Argon2id |
| `algorithm` | `aegis` 1-6, `aes256gcm` 1-2 | `aegis-256`, `aes-256-gcm-siv` | |
| `kdf` | `aes256gcm` | `argon2id` | **No en 2.7.1** |
| `revision` | `aegis`, `ascon128` | 0 | **No en 2.7.1** (se ignora) |

## No disponible en 2.7.1 (aparece en la documentación)

`aes256gcm`, `kdf`, `revision`, la forma `PRAGMA cipher='nombre{p=v}'` (error «unknown») y SQLCipher 5.

## URI

```
file:/ruta/base.db?cipher=sqlcipher&legacy=4
```

Parámetros: `cipher`, `key`, `hexkey`, `textkey` (precedencia `hexkey`, `key`, `textkey`), `cipher_salt`, `hmac_check`, `encrypt_temp_db`, `mc_chacha20_hwaccel` y los del esquema. El orden no importa. Preferir la clave fuera de la URI (puede acabar en logs).

## Funciones SQL

| Función | Uso |
|---|---|
| `sqlite3mc_version()` | Versión de la biblioteca |
| `sqlite3mc_config(nombre[, valor])` | Parámetros globales; con tres argumentos, los de un esquema |
| `sqlite3mc_codec_data('cipher_salt')` | Sal de la base abierta |

Desde SQLite 3.48.0 un `SELECT` accede al archivo: en una base cifrada existente, `sqlite3mc_config` **antes** de la clave falla (probado). Configurar con PRAGMA o URI.
