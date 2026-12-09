#!/usr/bin/env python3
"""Verificacion integral de paridad SQLite <-> tablas_base.json <-> documentacion y bloqueos judiciales/UAFE.

Uso recomendado (aislado y UTF-8, solo biblioteca estandar de Python):
    python -I -X utf8 database/sqlite/pruebas/verificar_entrega.py
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import html
import importlib.util
import pathlib
import re
import shutil
import sqlite3
import sys
import tempfile
import urllib.parse
import uuid
import xml.etree.ElementTree as ET
import zipfile
import zlib

SESION_SISTEMA = "01920000-0000-7000-8000-000000000001"
ARCHIVOS_ESQUEMA = ("01_tablas.sql", "02_indices.sql", "03_disparadores.sql", "04_vistas.sql")
NS_XLSX = {"m": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
RE_COL_COORD = re.compile(r"^([A-Z]+)")


def _indice_columna(coord: str) -> int:
    m = RE_COL_COORD.match(coord)
    if not m:
        return 0
    idx = 0
    for ch in m.group(1):
        idx = idx * 26 + (ord(ch) - ord("A") + 1)
    return idx - 1


def _cargar_user_version() -> int:
    ruta = pathlib.Path(__file__).resolve().with_name("construir_base.py")
    spec = importlib.util.spec_from_file_location("construir_base", ruta)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return int(mod.USER_VERSION)


USER_VERSION_ESPERADA = _cargar_user_version()


def sha256_texto(valor: object) -> str | None:
    if valor is None:
        return None
    return hashlib.sha256(str(valor).encode("utf-8")).hexdigest()


def leer_hoja_xlsx(ruta_xlsx: pathlib.Path, nombre_hoja: str) -> list[list[str]]:
    with zipfile.ZipFile(ruta_xlsx) as zf:
        cadenas: list[str] = []
        if "xl/sharedStrings.xml" in zf.namelist():
            raiz_ss = ET.fromstring(zf.read("xl/sharedStrings.xml"))
            for si in raiz_ss.findall("m:si", NS_XLSX):
                cadenas.append("".join(t.text or "" for t in si.findall(".//m:t", NS_XLSX)))

        wb = ET.fromstring(zf.read("xl/workbook.xml"))
        rels = {
            r.attrib["Id"]: r.attrib["Target"]
            for r in ET.fromstring(zf.read("xl/_rels/workbook.xml.rels"))
        }
        objetivo: str | None = None
        for sh in wb.findall(".//m:sheet", NS_XLSX):
            if sh.attrib["name"] == nombre_hoja:
                rid = sh.attrib["{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id"]
                t = rels[rid].lstrip("/")
                objetivo = t if t.startswith("xl/") else f"xl/{t}"
                break
        if objetivo is None:
            raise KeyError(f"Hoja '{nombre_hoja}' no encontrada en {ruta_xlsx}")

        raiz_hoja = ET.fromstring(zf.read(objetivo))
        filas: list[list[str]] = []
        for fila_el in raiz_hoja.findall(".//m:sheetData/m:row", NS_XLSX):
            vals: list[str] = []
            for cel in fila_el.findall("m:c", NS_XLSX):
                coord = cel.attrib.get("r", "")
                pos = _indice_columna(coord) if coord else len(vals)
                while len(vals) < pos:
                    vals.append("")
                tipo = cel.attrib.get("t")
                v = cel.find("m:v", NS_XLSX)
                if v is None:
                    is_el = cel.find("m:is", NS_XLSX)
                    vals.append("".join(x.text or "" for x in is_el.findall(".//m:t", NS_XLSX)) if is_el is not None else "")
                elif tipo == "s":
                    vals.append(cadenas[int(v.text or "0")])
                else:
                    vals.append(v.text or "")
            filas.append(vals)
        return filas


def leer_tablas_drawio(ruta_drawio: pathlib.Path) -> set[str]:
    raiz = ET.fromstring(ruta_drawio.read_text(encoding="utf-8"))
    patron = re.compile(r"\b((?:cmp|reg|gob|per|aho|cre|tes|con|aud|pla|rep)_[a-z0-9_]+)\b")
    encontradas: set[str] = set()
    for diag in raiz.findall("diagram"):
        modelo = diag.find("mxGraphModel")
        if modelo is None and diag.text and diag.text.strip():
            bruto = base64.b64decode(diag.text.strip())
            xml_txt = urllib.parse.unquote(zlib.decompress(bruto, -15).decode("utf-8"))
            modelo = ET.fromstring(xml_txt)
        if modelo is not None:
            for el in modelo.iter():
                for atr in ("value", "label"):
                    val = el.attrib.get(atr, "")
                    if val:
                        limpio = html.unescape(re.sub(r"<[^>]+>", " ", val))
                        encontradas.update(patron.findall(limpio))
    return encontradas


def verificar_paridad_interna(dir_modelo: pathlib.Path) -> dict[str, object]:
    ruta_db = dir_modelo / "caja-inicial.db"
    ruta_schema = dir_modelo / "schema_completo.sql"
    esperado_schema = "\n".join((dir_modelo / n).read_text(encoding="utf-8") for n in ARCHIVOS_ESQUEMA)
    actual_schema = ruta_schema.read_text(encoding="utf-8")
    if actual_schema != esperado_schema:
        raise AssertionError("schema_completo.sql no coincide byte a byte con 01_tablas.sql..04_vistas.sql")

    cn_db = sqlite3.connect(f"file:{ruta_db}?mode=ro", uri=True)
    cn_db.create_function("sha256", 1, sha256_texto, deterministic=True)
    try:
        if cn_db.execute("PRAGMA integrity_check;").fetchone()[0] != "ok":
            raise AssertionError("PRAGMA integrity_check fallo en caja-inicial.db")
        if cn_db.execute("PRAGMA foreign_key_check;").fetchall():
            raise AssertionError("PRAGMA foreign_key_check devolvio errores en caja-inicial.db")
        if cn_db.execute("PRAGMA auto_vacuum;").fetchone()[0] != 2:
            raise AssertionError("PRAGMA auto_vacuum debe ser 2 (INCREMENTAL)")
        if cn_db.execute("PRAGMA user_version;").fetchone()[0] != USER_VERSION_ESPERADA:
            raise AssertionError(f"PRAGMA user_version debe ser {USER_VERSION_ESPERADA}")
        if cn_db.execute("PRAGMA application_id;").fetchone()[0] != 1129463873:
            raise AssertionError("PRAGMA application_id invalido")
        if cn_db.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
            raise AssertionError("v_aud_cadena_rota no esta vacia en caja-inicial.db")
        if cn_db.execute("SELECT count(*) FROM v_aho_conciliacion_saldos;").fetchone()[0] != 0:
            raise AssertionError("v_aho_conciliacion_saldos no esta vacia en caja-inicial.db")

        # Reconstruccion en memoria para confirmar paridad 100% de objetos y filas
        mem = sqlite3.connect(":memory:")
        mem.create_function("sha256", 1, sha256_texto, deterministic=True)
        mem.create_function("ctx_sesion", 0, lambda: SESION_SISTEMA)
        mem.execute("PRAGMA foreign_keys = ON;")
        mem.executescript(actual_schema)
        mem.executescript((dir_modelo / "05_semilla.sql").read_text(encoding="utf-8"))

        objs_db = set(cn_db.execute("SELECT type, name, sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchall())
        objs_mem = set(mem.execute("SELECT type, name, sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchall())
        if objs_db != objs_mem:
            raise AssertionError(
                f"Desfase caja-inicial.db vs SQL: solo_db={len(objs_db - objs_mem)}, solo_sql={len(objs_mem - objs_db)}"
            )

        tablas = sorted(
            r[0] for r in cn_db.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").fetchall()
        )
        columnas_por_tabla: dict[str, list[str]] = {}
        total_filas = 0
        for t in tablas:
            c1 = cn_db.execute(f'SELECT count(*) FROM "{t}"').fetchone()[0]
            c2 = mem.execute(f'SELECT count(*) FROM "{t}"').fetchone()[0]
            if c1 != c2:
                raise AssertionError(f"Conteo de filas distinto en {t}: db={c1} vs sql={c2}")
            total_filas += c1
            columnas_por_tabla[t] = [r[1] for r in cn_db.execute(f'PRAGMA table_info("{t}")').fetchall()]

        without_rowid = cn_db.execute(
            "SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND upper(sql) LIKE '%WITHOUT ROWID%'"
        ).fetchone()[0]
        vistas = cn_db.execute("SELECT count(*) FROM sqlite_master WHERE type='view'").fetchone()[0]
        disparadores = cn_db.execute("SELECT count(*) FROM sqlite_master WHERE type='trigger'").fetchone()[0]
        indices = cn_db.execute("SELECT count(*) FROM sqlite_master WHERE type='index' AND sql IS NOT NULL").fetchone()[0]
        bitacora = cn_db.execute("SELECT count(*) FROM aud_bitacora_auditoria").fetchone()[0]
        mem.close()
    finally:
        cn_db.close()

    return {
        "tablas": len(tablas),
        "lista_tablas": set(tablas),
        "columnas_por_tabla": columnas_por_tabla,
        "without_rowid": without_rowid,
        "vistas": vistas,
        "disparadores": disparadores,
        "indices": indices,
        "bitacora": bitacora,
        "filas_totales": total_filas,
    }


def verificar_paridad_xlsx(ruta_xlsx: pathlib.Path, info_bd: dict[str, object]) -> str:
    filas_tablas = leer_hoja_xlsx(ruta_xlsx, "Tablas")
    tablas_xlsx = {f[0].strip() for f in filas_tablas[1:] if f and f[0].strip()}
    tablas_bd: set[str] = info_bd["lista_tablas"]  # type: ignore[assignment]
    for requerida in ("reg_fecha_operativa", "aud_intencion_financiera"):
        if requerida not in tablas_bd:
            raise AssertionError(f"Falta tabla requerida de U-02 en SQLite: {requerida}")
    if tablas_xlsx != tablas_bd:
        raise AssertionError(
            f"Desfase tablas SQLite vs .xlsx: solo_bd={sorted(tablas_bd - tablas_xlsx)}, solo_xlsx={sorted(tablas_xlsx - tablas_bd)}"
        )

    filas_cols = leer_hoja_xlsx(ruta_xlsx, "Columnas (físico)")
    cols_xlsx: dict[str, set[str]] = {}
    for f in filas_cols[1:]:
        if len(f) >= 3 and f[0].strip() and f[2].strip():
            cols_xlsx.setdefault(f[0].strip(), set()).add(f[2].strip())
    cols_bd: dict[str, list[str]] = info_bd["columnas_por_tabla"]  # type: ignore[assignment]
    diferencias = []
    for t, lista in cols_bd.items():
        if set(lista) != cols_xlsx.get(t, set()):
            diferencias.append((t, sorted(set(lista) - cols_xlsx.get(t, set())), sorted(cols_xlsx.get(t, set()) - set(lista))))
    if diferencias:
        raise AssertionError(f"Desfase de columnas SQLite vs .xlsx: {diferencias[:5]}")
    total_cols = sum(len(v) for v in cols_bd.values())
    total_tablas = len(tablas_bd)
    return f"{total_tablas}/{total_tablas} tablas y {total_cols} columnas coinciden 100 % con diccionario-datos-caja-ahorro.xlsx"


def verificar_paridad_definiciones_json(ruta_json: pathlib.Path, info_bd: dict[str, object]) -> str:
    import json

    datos = json.loads(ruta_json.read_text(encoding="utf-8"))
    tablas_def = datos["tablas"]
    tablas_json = {t["nombre"] for t in tablas_def}
    tablas_bd: set[str] = info_bd["lista_tablas"]  # type: ignore[assignment]
    if tablas_json != tablas_bd:
        raise AssertionError(
            f"Desfase de tablas SQLite vs tablas_base.json: solo_bd={sorted(tablas_bd - tablas_json)}, "
            f"solo_json={sorted(tablas_json - tablas_bd)}"
        )

    cols_bd: dict[str, list[str]] = info_bd["columnas_por_tabla"]  # type: ignore[assignment]
    diferencias = []
    for tabla in tablas_def:
        t = tabla["nombre"]
        cols_json = {c["nombre"] for c in tabla["columnas"]}
        if set(cols_bd.get(t, [])) != cols_json:
            diferencias.append((t, sorted(set(cols_bd.get(t, [])) - cols_json), sorted(cols_json - set(cols_bd.get(t, [])))))
    if diferencias:
        raise AssertionError(f"Desfase de columnas SQLite vs tablas_base.json: {diferencias[:5]}")
    total_cols = sum(len(v) for v in cols_bd.values())
    total_tablas = len(tablas_bd)
    return f"{total_tablas}/{total_tablas} tablas y {total_cols} columnas coinciden 100 % con tablas_base.json (SSOT)"


def verificar_paridad_documentacion(repo_raiz: pathlib.Path, dir_modelo: pathlib.Path, info_bd: dict[str, object]) -> str:
    conteos = (
        str(info_bd["tablas"]),
        str(info_bd["vistas"]),
        str(info_bd["disparadores"]),
        str(info_bd["indices"]),
        str(info_bd["bitacora"]),
        str(info_bd["filas_totales"]),
    )
    rutas_doc = (
        dir_modelo / "LEEME.md",
        repo_raiz / "AGENTS.md",
        repo_raiz / ".agents" / "rules" / "sicafin-core.md",
    )
    for ruta in rutas_doc:
        texto = ruta.read_text(encoding="utf-8")
        for cifra in conteos:
            if not re.search(rf"\b{re.escape(cifra)}\b", texto):
                raise AssertionError(f"{ruta.name} no refleja el conteo vigente {cifra}")
    return f"LEEME.md, AGENTS.md y sicafin-core.md reflejan los conteos vigentes ({info_bd['tablas']} tablas, {info_bd['vistas']} vistas, {info_bd['disparadores']} disparadores, {info_bd['indices']} indices, {info_bd['filas_totales']} filas)"


def verificar_ca13_orden_juez_uafe(ruta_db: pathlib.Path) -> str:
    with tempfile.TemporaryDirectory(prefix="sicafin-ca13-") as tmp:
        copia = pathlib.Path(tmp) / "ca13.db"
        shutil.copy2(ruta_db, copia)
        cn = sqlite3.connect(str(copia))
        cn.create_function("sha256", 1, sha256_texto, deterministic=True)
        cn.create_function("ctx_sesion", 0, lambda: SESION_SISTEMA)
        cn.execute("PRAGMA foreign_keys = ON;")
        try:
            plazo = cn.execute(
                "SELECT valor, unidad FROM reg_parametro_normativo WHERE codigo = 'PLAZO_VIGENCIA_INMOVILIZACION_UAFE'"
            ).fetchone()
            if plazo != (8, "DIAS"):
                raise AssertionError(f"PLAZO_VIGENCIA_INMOVILIZACION_UAFE esperado (8, 'DIAS'), real {plazo}")

            def rechaza(sql: str, params: tuple[object, ...], desc: str) -> None:
                try:
                    cn.execute(sql, params)
                except sqlite3.IntegrityError:
                    return
                raise AssertionError(f"Bloqueo judicial/UAFE debio rechazar: {desc}")

            # 1-3: JUDICIAL y RETENCION_PLA exigen orden completa
            for tipo in ("JUDICIAL", "RETENCION_PLA"):
                rechaza(
                    "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado) VALUES (?, ?, 1000, '2026-11-20', 'VIGENTE')",
                    (str(uuid.uuid4()), tipo),
                    f"{tipo} sin orden",
                )
            rechaza(
                "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad) VALUES (?, 'JUDICIAL', 1000, '2026-11-20', 'VIGENTE', 'OF-1', 'Juez')",
                (str(uuid.uuid4()),),
                "JUDICIAL sin orden_recibida_en",
            )
            # 4-5: Otros tipos (ENCAJE_CREDITO, GARANTE) prohiben orden y levantamiento
            for tipo in ("ENCAJE_CREDITO", "GARANTE"):
                rechaza(
                    "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en) VALUES (?, ?, 1000, '2026-11-20', 'VIGENTE', 'OF-2', 'Juez', '2026-11-20T10:00:00.000Z')",
                    (str(uuid.uuid4()), tipo),
                    f"{tipo} con orden",
                )
            # 6: ratificacion_numero prohibida fuera de RETENCION_PLA
            rechaza(
                "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en, ratificacion_numero) VALUES (?, 'JUDICIAL', 1000, '2026-11-20', 'VIGENTE', 'OF-3', 'Juez', '2026-11-20T10:00:00.000Z', 'RAT-1')",
                (str(uuid.uuid4()),),
                "ratificacion en JUDICIAL",
            )
            # 7-8: Altas validas ENCAJE_CREDITO, JUDICIAL y RETENCION_PLA (con ratificacion)
            cn.execute(
                "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado) VALUES (?, 'ENCAJE_CREDITO', 2000, '2026-11-20', 'VIGENTE')",
                (str(uuid.uuid4()),),
            )
            id_jud = str(uuid.uuid4())
            cn.execute(
                "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en) VALUES (?, 'JUDICIAL', 3000, '2026-11-20', 'VIGENTE', 'OF-J-1', 'Juzgado Civil', '2026-11-20T10:00:00.000Z')",
                (id_jud,),
            )
            id_pla = str(uuid.uuid4())
            cn.execute(
                "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en, ratificacion_numero) VALUES (?, 'RETENCION_PLA', 4000, '2026-11-20', 'VIGENTE', 'UAFE-2026-01', 'UAFE', '2026-11-20T10:00:00.000Z', 'JUEZ-RAT-2026-01')",
                (id_pla,),
            )
            # 9-10: No libera JUDICIAL ni RETENCION_PLA sin levantamiento_numero
            for bid, tipo in ((id_jud, "JUDICIAL"), (id_pla, "RETENCION_PLA")):
                rechaza(
                    "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-25' WHERE bloqueo_id = ?",
                    (bid,),
                    f"liberar {tipo} sin levantamiento_numero",
                )
            # 11: Liberacion valida con levantamiento_numero
            cn.execute(
                "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-25', levantamiento_numero = 'LEV-J-1' WHERE bloqueo_id = ?",
                (id_jud,),
            )
            cn.execute(
                "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-25', levantamiento_numero = 'LEV-UAFE-1' WHERE bloqueo_id = ?",
                (id_pla,),
            )
            if cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
                raise AssertionError("v_aud_cadena_rota rota tras pruebas de bloqueos judiciales/UAFE")
        finally:
            cn.close()
    return "11 escenarios de bloqueo judicial/UAFE verificados + PLAZO_VIGENCIA_INMOVILIZACION_UAFE = 8 DIAS + cadena integra"


def main(argv: list[str] | None = None) -> int:
    dir_modelo = pathlib.Path(__file__).resolve().parent.parent
    repo_raiz = dir_modelo.parent.parent
    parser = argparse.ArgumentParser(description="Verificacion integral de paridad del esquema SQLite y bloqueos judiciales/UAFE.")
    parser.add_argument(
        "--dir-planificacion",
        type=pathlib.Path,
        default=repo_raiz.parent / "Planificacion",
        help="Ruta opcional del paquete Planificacion para contrastar .drawio (si existe en el entorno).",
    )
    args = parser.parse_args(argv)

    info_bd = verificar_paridad_interna(dir_modelo)
    print(
        f"[PASS] Paridad interna SQLite: {info_bd['tablas']} tablas ({info_bd['without_rowid']} WITHOUT ROWID), "
        f"{info_bd['vistas']} vistas, {info_bd['disparadores']} disparadores, {info_bd['indices']} indices, "
        f"{info_bd['bitacora']} bitacora, {info_bd['filas_totales']} filas totales"
    )

    ruta_tablas_json = repo_raiz / "tools" / "generador-esquema" / "definiciones" / "tablas_base.json"
    res_json = verificar_paridad_definiciones_json(ruta_tablas_json, info_bd)
    print(f"[PASS] Paridad SQLite <-> tablas_base.json: {res_json}")

    ruta_xlsx = dir_modelo.parent / "diccionario-datos-caja-ahorro.xlsx"
    if ruta_xlsx.exists():
        res_xlsx = verificar_paridad_xlsx(ruta_xlsx, info_bd)
        print(f"[PASS] Paridad SQLite <-> .xlsx: {res_xlsx}")

    ruta_drawio = args.dir_planificacion / "01_diagramas" / "D_persistencia" / "modelo-bd-caja-ahorro.drawio"
    if ruta_drawio.exists():
        tablas_drawio = leer_tablas_drawio(ruta_drawio)
        tablas_bd: set[str] = info_bd["lista_tablas"]  # type: ignore[assignment]
        faltantes_drawio = sorted(tablas_bd - tablas_drawio)
        if faltantes_drawio:
            raise AssertionError(f"Tablas SQLite ausentes en modelo-bd-caja-ahorro.drawio: {faltantes_drawio}")
        print(f"[PASS] Paridad SQLite <-> .drawio: {len(tablas_bd)}/{len(tablas_bd)} tablas presentes en modelo-bd-caja-ahorro.drawio")
    else:
        print(f"[OMITIDO] Paridad .drawio: {ruta_drawio} no presente en este entorno")

    res_docs = verificar_paridad_documentacion(repo_raiz, dir_modelo, info_bd)
    print(f"[PASS] Paridad SQLite <-> documentacion del repo: {res_docs}")

    res_bloqueos = verificar_ca13_orden_juez_uafe(dir_modelo / "caja-inicial.db")
    print(f"[PASS] Bloqueos judiciales y UAFE (aho_bloqueo_ahorro): {res_bloqueos}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
