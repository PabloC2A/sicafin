# Cifrados y análisis de seguridad

Resumen propio de la documentación de SQLite3MC (MIT). «Probado» = comprobado con 2.7.1 en Windows 11.

## Los ocho esquemas

| `cipher` | Algoritmo | Integridad por página | Derivación de clave (por defecto) | Bytes reservados | En 2.7.1 | Uso |
|---|---|---|---|---|---|---|
| `aes256gcm` | AES-GCM-SIV o XAES-256-GCM | Etiqueta GCM | Argon2id o PBKDF2-SHA512 | 28 o 40 | **No** | Próxima versión (2.8.0) |
| `aegis` | AEGIS-256 (y variantes) | Etiqueta | Argon2id `tcost=2 mcost=19456 pcost=1` | 48 o 64 | Sí | Nuevo |
| `ascon128` | Ascon-128 | Etiqueta | PBKDF2 con hash Ascon, 64007 (aún no estandarizado) | 32 | Sí | Nuevo, equipos modestos |
| `chacha20` | ChaCha20-Poly1305 | Poly1305 | PBKDF2-SHA256, 64007 | 32 | Sí | **Predeterminado** de la biblioteca |
| `sqlcipher` | AES-256-CBC | HMAC-SHA512 | PBKDF2-SHA512, 256000 | 16 a 80 | Sí | Interoperar con SQLCipher |
| `aes256cbc` | AES-256-CBC | **Ninguna** | SHA256, 4001 | 0 | Sí | Solo compatibilidad |
| `aes128cbc` | AES-128-CBC | **Ninguna** | MD5/RC4 | 0 | Sí | Solo compatibilidad |
| `rc4` | RC4 | **Ninguna** | SHA1 | 0 | Sí | Desaconsejado; solo `legacy` |

## Integridad: la diferencia que importa

Probado: se alteró un byte de una página y se leyó la tabla.

| Esquema | Resultado |
|---|---|
| `chacha20`, `sqlcipher`, `ascon128`, `aegis` | Error `database disk image is malformed` |
| `aes256cbc` | **Lee sin error**: la manipulación pasa inadvertida |
| Cualquiera con `hmac_check=0` | Lee sin error |

Sin autenticación tampoco se detecta con seguridad una clave equivocada.

## Cómo elegir

| Perfil | Elección |
|---|---|
| Base nueva, solo SQLite3MC | `aegis` (`aes256gcm` cuando se libere) |
| Memoria muy limitada (móvil antiguo) | `chacha20` o `ascon128`; si `aegis`, `mcost` ≤ 48128 en iOS |
| Debe abrirla SQLCipher | `sqlcipher` con `legacy=4` |
| Abrir datos heredados | El que corresponda, y migrar |

## Derivación de clave

- Argon2id (`aegis`, `aes256gcm`) exige memoria y resiste mejor la fuerza bruta que PBKDF2. Requiere `mcost >= 8 * pcost`.
- Subir parámetros midiendo el tiempo en el equipo más lento que abrirá la base. Cada conexión nueva sin agrupación paga la derivación.
- Probado: `kdf_iter=1` y `hmac_use=0` **se aceptan sin aviso**. La biblioteca no protege de una mala configuración.
- Con clave raw no hay derivación: la clave debe ser aleatoria de 32 bytes.

## Sal

- Aleatoria, 16 bytes, en la cabecera de la base (salvo cabecera en claro).
- Si se dañan esos bytes, la base no abre: guardar la sal (`PRAGMA cipher_salt`) aparte.
- `rekey` conserva la sal desde 2.7.0; `PRAGMA rekey_salt` permite regenerarla (en WAL, guardarla antes).

## Memoria, temporales y aceleración

- `memory_security` solo actúa si la biblioteca se compiló con `SQLITE3MC_SECURE_MEMORY=1`. En el paquete 2.7.1 la consulta **no devolvió nada**: tratarlo como no disponible.
- Desde 2.6.0 los temporales van a memoria por defecto; `encrypt_temp_db=1` cifra los que se escriban, y hay que activarlo antes de crearlos.
- El sistema puede paginar o hibernar memoria con claves: SQLite3MC no lo evita. Cifrar el disco.
- AES usa instrucciones de CPU cuando existen; `chacha20` se puede ajustar con `mc_chacha20_hwaccel`. El resultado cifrado es el mismo.
