-- Ejecutar en CADA conexion, antes de cualquier otra sentencia.
PRAGMA foreign_keys = ON;          -- SQLite las trae apagadas por defecto
PRAGMA journal_mode = WAL;         -- lectores no bloquean al escritor
PRAGMA synchronous = FULL;         -- durabilidad completa: es dinero
PRAGMA busy_timeout = 5000;        -- espera hasta 5 s por el bloqueo de escritura
PRAGMA temp_store = MEMORY;
PRAGMA cache_size = -16000;        -- 16 MB
PRAGMA recursive_triggers = OFF;   -- los disparadores de auditoria no se auto invocan
-- Solo al crear la base:
--   PRAGMA application_id = 1129463873;   -- 'CAJA' en ASCII
--   PRAGMA user_version = 4;              -- version del esquema v1.3 (DEC-101, Issues #61 y #64), para migraciones
--   PRAGMA auto_vacuum = INCREMENTAL;     -- antes de crear tablas
