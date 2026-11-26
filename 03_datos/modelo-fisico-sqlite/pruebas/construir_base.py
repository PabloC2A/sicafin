#!/usr/bin/env python3
"""Construye schema_completo.sql y caja-inicial.db desde los SQL versionados (SCRUM-82).

Uso recomendado (aislado y UTF-8):
    python -I -X utf8 03_datos/modelo-fisico-sqlite/pruebas/construir_base.py
"""

from __future__ import annotations

import argparse
import hashlib
import os
import pathlib
import sqlite3
import sys

APPLICATION_ID = 1129463873
USER_VERSION = 2
SESION_INSTALACION = "01920000-0000-7000-8000-000000000001"
ARCHIVOS_ESQUEMA = (
    "01_tablas.sql",
    "02_indices.sql",
    "03_disparadores.sql",
    "04_vistas.sql",
)


def sha256_texto(valor: object) -> str | None:
    if valor is None:
        return None
    return hashlib.sha256(str(valor).encode("utf-8")).hexdigest()


def sha256_archivo(ruta: pathlib.Path) -> str:
    return hashlib.sha256(ruta.read_bytes()).hexdigest()


def registrar_funciones(conexion: sqlite3.Connection, sesion: str = SESION_INSTALACION) -> None:
    conexion.create_function("sha256", 1, sha256_texto, deterministic=True)
    conexion.create_function("ctx_sesion", 0, lambda: sesion)


def concatenar_esquema(dir_sql: pathlib.Path) -> str:
    partes = [(dir_sql / nombre).read_text(encoding="utf-8") for nombre in ARCHIVOS_ESQUEMA]
    return "\n".join(partes)


def construir_base(dir_sql: pathlib.Path, salida_schema: pathlib.Path, salida_db: pathlib.Path) -> dict[str, object]:
    contenido_schema = concatenar_esquema(dir_sql)
    semilla_sql = (dir_sql / "05_semilla.sql").read_text(encoding="utf-8")

    # Escribe schema_completo.sql de forma atomica preservando fin de linea LF.
    schema_tmp = salida_schema.with_suffix(".sql.tmp")
    with schema_tmp.open("w", encoding="utf-8", newline="\n") as fh:
        fh.write(contenido_schema)
    os.replace(schema_tmp, salida_schema)

    db_tmp = salida_db.with_suffix(".db.tmp")
    if db_tmp.exists():
        db_tmp.unlink()

    conexion = sqlite3.connect(str(db_tmp))
    try:
        registrar_funciones(conexion, SESION_INSTALACION)
        conexion.execute(f"PRAGMA application_id = {APPLICATION_ID};")
        conexion.execute(f"PRAGMA user_version = {USER_VERSION};")
        conexion.execute("PRAGMA foreign_keys = ON;")
        conexion.execute("PRAGMA recursive_triggers = OFF;")
        conexion.executescript(contenido_schema)
        conexion.executescript(semilla_sql)
        conexion.execute("PRAGMA auto_vacuum = INCREMENTAL;")
        conexion.execute("VACUUM;")

        integridad = conexion.execute("PRAGMA integrity_check;").fetchone()[0]
        if integridad != "ok":
            raise RuntimeError(f"PRAGMA integrity_check fallo: {integridad!r}")

        fk_errores = conexion.execute("PRAGMA foreign_key_check;").fetchall()
        if fk_errores:
            raise RuntimeError(f"PRAGMA foreign_key_check devolvio {len(fk_errores)} errores: {fk_errores[:5]}")

        cadena_rota = conexion.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0]
        if cadena_rota != 0:
            raise RuntimeError(f"v_aud_cadena_rota devolvio {cadena_rota} filas rotas")

        descuadre_aho = conexion.execute("SELECT count(*) FROM v_aho_conciliacion_saldos;").fetchone()[0]
        if descuadre_aho != 0:
            raise RuntimeError(f"v_aho_conciliacion_saldos devolvio {descuadre_aho} diferencias")

        auto_vacuum = conexion.execute("PRAGMA auto_vacuum;").fetchone()[0]
        user_version = conexion.execute("PRAGMA user_version;").fetchone()[0]
        app_id = conexion.execute("PRAGMA application_id;").fetchone()[0]
        if auto_vacuum != 2 or user_version != USER_VERSION or app_id != APPLICATION_ID:
            raise RuntimeError(
                f"Cabecera SQLite invalida: auto_vacuum={auto_vacuum}, user_version={user_version}, app_id={app_id}"
            )

        tablas = [
            r[0]
            for r in conexion.execute(
                "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name"
            ).fetchall()
        ]
        without_rowid = conexion.execute(
            "SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND upper(sql) LIKE '%WITHOUT ROWID%'"
        ).fetchone()[0]
        vistas = conexion.execute("SELECT count(*) FROM sqlite_master WHERE type='view'").fetchone()[0]
        disparadores = conexion.execute("SELECT count(*) FROM sqlite_master WHERE type='trigger'").fetchone()[0]
        indices_explicitos = conexion.execute(
            "SELECT count(*) FROM sqlite_master WHERE type='index' AND sql IS NOT NULL"
        ).fetchone()[0]
        bitacora = conexion.execute("SELECT count(*) FROM aud_bitacora_auditoria").fetchone()[0]
        filas_totales = sum(conexion.execute(f'SELECT count(*) FROM "{t}"').fetchone()[0] for t in tablas)
    finally:
        conexion.close()

    os.replace(db_tmp, salida_db)

    return {
        "tablas": len(tablas),
        "without_rowid": without_rowid,
        "vistas": vistas,
        "disparadores": disparadores,
        "indices_explicitos": indices_explicitos,
        "bitacora_inicial": bitacora,
        "filas_maestras": filas_totales - bitacora,
        "filas_totales": filas_totales,
        "sha256_schema": sha256_archivo(salida_schema),
        "sha256_db": sha256_archivo(salida_db),
    }


def main(argv: list[str] | None = None) -> int:
    predeterminado = pathlib.Path(__file__).resolve().parent.parent
    parser = argparse.ArgumentParser(description="Regenera schema_completo.sql y caja-inicial.db (SCRUM-82).")
    parser.add_argument("--dir-sql", type=pathlib.Path, default=predeterminado)
    parser.add_argument("--salida-schema", type=pathlib.Path, default=None)
    parser.add_argument("--salida-db", type=pathlib.Path, default=None)
    args = parser.parse_args(argv)

    dir_sql = args.dir_sql.resolve()
    salida_schema = (args.salida_schema or (dir_sql / "schema_completo.sql")).resolve()
    salida_db = (args.salida_db or (dir_sql / "caja-inicial.db")).resolve()

    resumen = construir_base(dir_sql, salida_schema, salida_db)
    print("Base construida y verificada correctamente:")
    for clave, valor in resumen.items():
        print(f"  {clave}: {valor}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
