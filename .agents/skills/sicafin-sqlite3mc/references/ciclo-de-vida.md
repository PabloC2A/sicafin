# Ciclo de vida y migraciones

Probado con 2.7.1. Antes de cualquier cambio: cerrar la aplicación, copiar la base con sus `-wal` y `-journal`, probar sobre la copia y conservarla hasta verificar.

Índice: crear y abrir · rekey · WAL · copias · migraciones · verificación

## Crear y abrir

```sql
PRAGMA cipher = 'aegis';
PRAGMA key = '<clave>';
CREATE TABLE t(a);        -- una base vacía no se cifra hasta escribir
```

Abrir es lo mismo sin crear: el esquema y los parámetros **no se detectan solos**; hay que repetirlos.

## Cambiar clave, rotar cifrado, quitar cifrado

```sql
PRAGMA cipher = 'chacha20';
PRAGMA key = '<actual>';
PRAGMA rekey = '<nueva>';                    -- solo clave

PRAGMA key = '<actual>';                     -- rotar esquema
PRAGMA cipher = 'aegis';                     -- el NUEVO, después de la clave actual
PRAGMA rekey = '<nueva>';

PRAGMA rekey = '';                           -- descifrar: queda en texto plano
```

- No funciona dentro de una transacción (probado: error y la clave antigua se conserva).
- Se rechaza si hay una copia en línea en curso.
- Reescribe la base: prever espacio y tiempo.

## WAL

Probado en WAL: cifrar una base en claro, cambiar clave, rotar `chacha20`→`aegis` y descifrar funcionaron. La documentación advierte que para cifrar o descifrar puede ser necesario salir de WAL: si falla, `PRAGMA journal_mode=DELETE`, operar y restaurar. En WAL la sal se conserva.

## Copias

| Método | Resultado probado |
|---|---|
| `BackupDatabase` entre la **misma** configuración, otra clave | Correcto |
| `BackupDatabase` hacia un destino sin clave u otra configuración | Error `incompatible source and target databases` |
| `VACUUM INTO 'file:copia.db?cipher=aegis&key=…'` | Copia con el cifrado indicado |
| `VACUUM INTO 'ruta'` | Hereda el cifrado de origen |
| `ATTACH 'x.db' AS o` | Hereda el cifrado |
| `ATTACH 'x.db' AS o KEY ''` | Crea en **texto plano**: cuidado |

Verificar cada copia: que abra, `PRAGMA integrity_check` y que la cabecera no sea `SQLite format 3`.

## Migraciones

**SQLite en claro → SQLite3MC**

```sql
PRAGMA journal_mode = DELETE;
PRAGMA cipher = 'aegis';
PRAGMA rekey = '<clave>';
```

El archivo original en claro puede quedar en disco o en copias antiguas: eliminarlas según la política.

**SQLCipher → SQLite3MC** (probado con SQLCipher 4.5.2 community)

```sql
-- abrir tal cual
PRAGMA cipher = 'sqlcipher';
PRAGMA legacy = 4;
PRAGMA key = '<clave>';
-- y, opcional, pasar a un esquema nativo
PRAGMA cipher = 'aegis';
PRAGMA rekey = '<nueva>';
```

SQLCipher 3: `legacy=3`. No hay `sqlcipher_export` en SQLite3MC: usar `rekey` o `VACUUM INTO`.

**SQLite3MC → SQLCipher** (probado: SQLCipher abrió el resultado)

```sql
PRAGMA cipher = 'chacha20';
PRAGMA key = '<actual>';
PRAGMA cipher = 'sqlcipher';
PRAGMA legacy = 4;
PRAGMA rekey = '<clave>';
```

Implica aceptar `legacy` y AES-CBC con HMAC.

## Verificación tras migrar

1. Abrir con la configuración nueva y la clave nueva.
2. `PRAGMA integrity_check;` y conteos por tabla.
3. Comprobar que la clave y la configuración antiguas ya no abren.
4. Comprobar la cabecera del archivo.
5. Actualizar la custodia de la clave y la sal.
