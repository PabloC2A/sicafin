#!/usr/bin/env python3
"""Generador reproducible del esquema SQLite de SICAFIN (U-02 / SCRUM-156, ADR-038).

Solo usa biblioteca estandar de Python 3.13+.

Uso:
    python -I -X utf8 tools/generador-esquema/generar.py
    python -I -X utf8 tools/generador-esquema/generar.py --verificar
"""

from __future__ import annotations

import sys

sys.dont_write_bytecode = True

import argparse
import hashlib
import importlib.util
import json
import os
import pathlib
import re
import shutil
import sqlite3
import tempfile
import xml.etree.ElementTree as ET
import zipfile

NS_XLSX = {"m": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
RE_COORD = re.compile(r"^([A-Z]+)")
RE_RAISE = re.compile(r"RAISE\s*\(\s*(ABORT|FAIL|ROLLBACK)\s*,\s*'([^']*)'\s*\)", re.I)
RE_CODIGO_ERROR = re.compile(r"^E-[A-Z]{3}-[0-9]{3}:\s+")
CODIGOS_CLASE_I = {
    "no_delete": "E-DAT-001",
    "solo_insercion": "E-DAT-002",
    "versionado": "E-DAT-003",
    "cierre_vigencia": "E-DAT-004",
    "corte_congelado": "E-DAT-005",
    "sin_solape": "E-DAT-006",
    "actor_sesion": "E-SEG-001",
}
ARCHIVOS_GENERADOS_SQL = (
    "01_tablas.sql",
    "02_indices.sql",
    "03_disparadores.sql",
    "04_vistas.sql",
    "05_semilla.sql",
)
SQL_ACTOR_SESION_ACTIVA = (
    "(SELECT s.usuario_id FROM aud_sesion_usuario s "
    "JOIN aud_usuario u ON u.usuario_id = s.usuario_id "
    "WHERE s.sesion_usuario_id = ctx_sesion() "
    "AND s.fin IS NULL AND s.resultado = 'EXITO' "
    "AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)"
)


def _col_index(coord: str) -> int:
    m = RE_COORD.match(coord)
    if not m:
        return 0
    idx = 0
    for ch in m.group(1):
        idx = idx * 26 + (ord(ch) - ord("A") + 1)
    return idx - 1


def leer_hoja_xlsx(ruta_xlsx: pathlib.Path, nombre_hoja: str) -> list[list[str]]:
    """Lee una hoja .xlsx usando solo biblioteca estandar respetando coordenadas de columna."""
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
                pos = _col_index(coord) if coord else len(vals)
                while len(vals) < pos:
                    vals.append("")
                tipo = cel.attrib.get("t")
                v = cel.find("m:v", NS_XLSX)
                if v is None:
                    is_el = cel.find("m:is", NS_XLSX)
                    texto = "".join(x.text or "" for x in is_el.findall(".//m:t", NS_XLSX)) if is_el is not None else ""
                elif tipo == "s":
                    texto = cadenas[int(v.text or "0")]
                else:
                    texto = v.text or ""
                vals.append(texto)
            filas.append(vals)
        return filas


def validar_diccionario_vs_tablas(ruta_xlsx: pathlib.Path, tablas_def: dict[str, object]) -> None:
    """Comprueba paridad 100 % entre diccionario-datos-caja-ahorro.xlsx y definiciones/tablas_base.json."""
    hoja_tablas = leer_hoja_xlsx(ruta_xlsx, "Tablas")
    tablas_xlsx = {f[0].strip() for f in hoja_tablas[1:] if f and f[0].strip()}

    lista_def = tablas_def["tablas"]
    assert isinstance(lista_def, list)
    tablas_json = {t["nombre"] for t in lista_def}
    if tablas_xlsx != tablas_json:
        raise AssertionError(
            f"Desfase tablas .xlsx vs definiciones: solo_xlsx={sorted(tablas_xlsx - tablas_json)}, "
            f"solo_def={sorted(tablas_json - tablas_xlsx)}"
        )

    hoja_cols = leer_hoja_xlsx(ruta_xlsx, "Columnas (físico)")
    cols_xlsx: dict[str, list[tuple[str, str, str, str, str, str]]] = {}
    for raw in hoja_cols[1:]:
        if len(raw) >= 3 and raw[0].strip() and raw[2].strip():
            f = raw + [""] * max(0, 14 - len(raw))
            cols_xlsx.setdefault(f[0].strip(), []).append(
                (f[2].strip(), f[3].strip(), f[4].strip(), f[5].strip(), f[10].strip(), f[13].strip())
            )

    hoja_data = leer_hoja_xlsx(ruta_xlsx, "Data")
    listas_data: dict[tuple[str, str], set[str]] = {}
    for f in hoja_data[1:]:
        if len(f) >= 4 and f[0].strip() and f[1].strip().startswith("Lista de valores de "):
            if f[2].strip() == "(encabezado)" or not f[3].strip():
                continue
            col_lista = f[1].strip()[len("Lista de valores de ") :]
            listas_data.setdefault((f[0].strip(), col_lista), set()).add(f[3].strip())

    ddl_cols_map: dict[str, dict[str, str]] = {}
    for tabla in lista_def:
        nombre = tabla["nombre"]
        cols_def = tabla["columnas"]
        rest_str = "\n".join(tabla["restricciones"])
        esperadas = cols_xlsx.get(nombre, [])
        nombres_def = [c["nombre"] for c in cols_def]
        nombres_xlsx = [c[0] for c in esperadas]
        if nombres_def != nombres_xlsx:
            raise AssertionError(
                f"Desfase de columnas en {nombre}: def={nombres_def} vs xlsx={nombres_xlsx}"
            )
        ddl_cols_map[nombre] = {c["nombre"]: c["ddl"] for c in cols_def}
        for col_def, (c_nom, pk_xlsx, fk_xlsx, tipo_xlsx, nulo_xlsx, ref_xlsx) in zip(cols_def, esperadas):
            ddl = col_def["ddl"]
            tipo_ddl = ddl.split()[1] if len(ddl.split()) > 1 else ""
            if tipo_xlsx and tipo_ddl != tipo_xlsx:
                raise AssertionError(f"Tipo distinto en {nombre}.{c_nom}: def={tipo_ddl} vs xlsx={tipo_xlsx}")
            es_not_null_ddl = " NOT NULL" in ddl or " PRIMARY KEY" in ddl
            es_not_null_xlsx = nulo_xlsx.lower() == "no"
            if es_not_null_ddl != es_not_null_xlsx:
                raise AssertionError(
                    f"Nulabilidad inconsistente en {nombre}.{c_nom}: ddl_not_null={es_not_null_ddl} vs xlsx_nulo={nulo_xlsx}"
                )
            es_fk_ddl = f"FOREIGN KEY ({c_nom})" in rest_str
            if (fk_xlsx == "✓") != es_fk_ddl:
                raise AssertionError(f"FK inconsistente en {nombre}.{c_nom}: xlsx={fk_xlsx!r}, ddl={es_fk_ddl}")
            if es_fk_ddl and ref_xlsx and "." in ref_xlsx:
                ref_tbl, ref_col = [p.strip() for p in ref_xlsx.split(".", 1)]
                if f"REFERENCES {ref_tbl} ({ref_col})" not in rest_str:
                    raise AssertionError(f"Referencia FK distinta en {nombre}.{c_nom}: xlsx={ref_xlsx}")
            es_pk_ddl = " PRIMARY KEY" in ddl or re.search(rf"PRIMARY KEY\s*\([^)]*\b{re.escape(c_nom)}\b", rest_str) is not None
            if (pk_xlsx == "✓") != es_pk_ddl:
                raise AssertionError(f"PK inconsistente en {nombre}.{c_nom}: xlsx={pk_xlsx!r}, ddl={es_pk_ddl}")

    for (tbl, col), vals_xlsx in listas_data.items():
        ddl_col = ddl_cols_map[tbl][col]
        m = re.search(rf"CHECK\s*\(\s*{re.escape(col)}\s+IN\s*\(([^)]+)\)\s*\)", ddl_col)
        if not m:
            raise AssertionError(f"Falta CHECK IN en {tbl}.{col} para valores de Data")
        vals_ddl = set(re.findall(r"'([^']*)'", m.group(1)))
        if vals_ddl != vals_xlsx:
            raise AssertionError(f"Desfase de valores en {tbl}.{col}: ddl={sorted(vals_ddl)} vs data={sorted(vals_xlsx)}")


def generar_01_tablas(tablas_def: dict[str, object]) -> str:
    lineas = [str(tablas_def["cabecera_tablas"])]
    for tabla in tablas_def["tablas"]:  # type: ignore[attr-defined]
        nombre = tabla["nombre"]
        cols = [c["ddl"] for c in tabla["columnas"]]
        rest = list(tabla["restricciones"])
        entradas = cols + rest
        lineas.append(f"CREATE TABLE {nombre} (")
        for idx, item in enumerate(entradas):
            coma = "," if idx < len(entradas) - 1 else ""
            lineas.append(f"    {item}{coma}")
        lineas.append(f") {tabla['clausula_final']};")
    return "\n".join(lineas) + "\n"


def generar_02_indices(tablas_def: dict[str, object]) -> str:
    lineas = [str(tablas_def["cabecera_indices"])]
    lineas.extend(tablas_def["indices"])  # type: ignore[arg-type]
    return "\n".join(lineas) + "\n"


def _expresion_rid(aud_cfg: dict[str, object], prefijo: str) -> str:
    pk = aud_cfg["pk"]
    assert isinstance(pk, list)
    if len(pk) == 1:
        col_expr = f"{prefijo}.{pk[0]}"
        return col_expr if aud_cfg.get("raw_pk") else f"CAST({col_expr} AS TEXT)"
    unido = " || '|' || ".join(f"{prefijo}.{c}" for c in pk)
    return f"CAST({unido} AS TEXT)"


def _render_aud_disparador(
    aud_cfg: dict[str, object],
    cols_tabla: list[str],
    politica_id: str,
    accion: str,
) -> str:
    tabla = str(aud_cfg["tabla"])
    cols = list(aud_cfg["cols_subset"]) if aud_cfg.get("cols_subset") else cols_tabla  # type: ignore[arg-type]
    campos_json = aud_cfg.get("campos_json")
    prefijo_rid = "OLD" if accion == "DELETE" else "NEW"
    rid_expr = _expresion_rid(aud_cfg, prefijo_rid)

    def _json_obj(pref: str, contexto: str) -> str:
        if isinstance(campos_json, list):
            pares = []
            for campo in campos_json:
                clave = campo["clave"]
                expr_key = f"expr_{contexto}"
                expr = campo.get(expr_key) or campo["expr"]
                pares.append(f"'{clave}', {str(expr).replace('{P}', pref)}")
            return f"json_object({', '.join(pares)})"
        pares = ", ".join(f"'{c}', {pref}.{c}" for c in cols)
        return f"json_object({pares})"

    if accion == "INSERT":
        sufijo = "aud_insert"
        ant_nue = f"               NULL AS ant, {_json_obj('NEW', 'insert_nue')} AS nue,"
    elif accion == "UPDATE":
        sufijo = "aud_update"
        ant_nue = f"               {_json_obj('OLD', 'update_ant')} AS ant, {_json_obj('NEW', 'update_nue')} AS nue,"
    else:
        sufijo = "aud_delete"
        ant_nue = f"               {_json_obj('OLD', 'delete_ant')} AS ant, NULL AS nue,"

    return "\n".join(
        [
            f"CREATE TRIGGER trg_{tabla}__{sufijo} AFTER {accion} ON {tabla}",
            "BEGIN",
            "  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)",
            f"  SELECT x.ses, '{politica_id}', x.t, '{tabla}', x.rid, '{accion}', x.ant, x.nue, x.prev,",
            f"         sha256(COALESCE(x.prev, '') || '|' || x.t || '|{tabla}|' || x.rid || '|{accion}|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))",
            f"  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, {rid_expr} AS rid,",
            ant_nue,
            "               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;",
            "END;",
        ]
    )


def _prefijar_raise_si_falta(texto_sql: str, codigo: str) -> str:
    def _reemplazar(m: re.Match[str]) -> str:
        accion = m.group(1).upper()
        msg = m.group(2)
        if RE_CODIGO_ERROR.match(msg):
            return m.group(0)
        return f"RAISE({accion}, '{codigo}: {msg}')"

    return RE_RAISE.sub(_reemplazar, texto_sql)


def _validar_todos_raise_con_codigo(sql_disparadores: str) -> None:
    sin_codigo: list[str] = []
    for m in RE_RAISE.finditer(sql_disparadores):
        msg = m.group(2)
        if not RE_CODIGO_ERROR.match(msg):
            sin_codigo.append(msg)
    if sin_codigo:
        raise AssertionError(
            f"Hay {len(sin_codigo)} RAISE sin codigo estable E-XXX-NNN: {sin_codigo[:5]}"
        )


def generar_03_disparadores(
    tablas_def: dict[str, object],
    clase_i: dict[str, object],
    especificos_def: dict[str, object],
) -> str:
    cols_por_tabla = {
        t["nombre"]: [c["nombre"] for c in t["columnas"]]
        for t in tablas_def["tablas"]  # type: ignore[attr-defined]
    }
    politica_id = str(clase_i["politica_retencion_auditoria"])
    bloques: list[str] = [str(clase_i["cabecera"]), "-- ===== Clase I · Integridad generica generada desde clase_i.json ====="]

    for item in clase_i["no_delete"]:  # type: ignore[attr-defined]
        tbl = item["tabla"]
        regla = item["regla"]
        msg = item.get("mensaje") or f"{tbl}: registro no eliminable ({regla})"
        when_cl = f"\nWHEN {item['when']}" if item.get("when") else ""
        cod = CODIGOS_CLASE_I["no_delete"]
        bloques.append(
            f"CREATE TRIGGER trg_{tbl}__no_delete BEFORE DELETE ON {tbl}{when_cl}\n"
            f"BEGIN SELECT RAISE(ABORT, '{cod}: {msg}'); END;"
        )

    for aud_cfg in clase_i["aud_bitacora"]:  # type: ignore[attr-defined]
        tbl = aud_cfg["tabla"]
        cols = cols_por_tabla[tbl]
        for accion in aud_cfg["acciones"]:
            bloques.append(_render_aud_disparador(aud_cfg, cols, politica_id, accion))

    for item in clase_i["solo_insercion"]:  # type: ignore[attr-defined]
        tbl = item["tabla"]
        cols = item.get("columnas")
        msg = (
            f"{tbl}: registro inmutable; corregir con reverso o ajuste"
            if item.get("modo") == "reverso_ajuste"
            else f"{tbl}: registro inmutable"
        )
        of_clause = f" OF {', '.join(cols)}" if cols else ""
        cod = CODIGOS_CLASE_I["solo_insercion"]
        bloques.append(
            f"CREATE TRIGGER trg_{tbl}__solo_insercion BEFORE UPDATE{of_clause} ON {tbl}\n"
            f"BEGIN SELECT RAISE(ABORT, '{cod}: {msg}'); END;"
        )

    for item in clase_i["versionado"]:  # type: ignore[attr-defined]
        tbl = item["tabla"]
        cols = ", ".join(item["columnas"])
        cod_ver = CODIGOS_CLASE_I["versionado"]
        cod_cie = CODIGOS_CLASE_I["cierre_vigencia"]
        bloques.append(
            f"CREATE TRIGGER trg_{tbl}__versionado BEFORE UPDATE OF {cols} ON {tbl}\n"
            f"BEGIN SELECT RAISE(ABORT, '{cod_ver}: {tbl}: version inmutable; cerrar vigente_hasta y crear una nueva'); END;"
        )
        bloques.append(
            f"CREATE TRIGGER trg_{tbl}__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON {tbl}\n"
            f"WHEN OLD.vigente_hasta IS NOT NULL\n"
            f"BEGIN SELECT RAISE(ABORT, '{cod_cie}: {tbl}: la vigencia ya estaba cerrada'); END;"
        )

    cod_cor = CODIGOS_CLASE_I["corte_congelado"]
    for tbl in clase_i["corte_congelado"]:  # type: ignore[attr-defined]
        if "periodo_contable_id" in cols_por_tabla[tbl]:
            bloques.append(
                f"CREATE TRIGGER trg_{tbl}__corte_congelado BEFORE UPDATE ON {tbl}\n"
                f"WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = OLD.periodo_contable_id) <> 'ABIERTO'\n"
                f"BEGIN SELECT RAISE(ABORT, '{cod_cor}: {tbl}: el periodo contable ya no esta abierto'); END;"
            )
        else:
            bloques.append(
                f"CREATE TRIGGER trg_{tbl}__corte_congelado BEFORE UPDATE ON {tbl}\n"
                f"BEGIN SELECT RAISE(ABORT, '{cod_cor}: {tbl}: foto de corte congelada'); END;"
            )

    cod_sol = CODIGOS_CLASE_I["sin_solape"]
    for item in clase_i["sin_solape"]:  # type: ignore[attr-defined]
        bloques.append(
            f"CREATE TRIGGER {item['nombre']} BEFORE INSERT ON {item['tabla']}\n"
            f"WHEN {item['when']}\n"
            f"BEGIN SELECT RAISE(ABORT, '{cod_sol}: {item['mensaje']}'); END;"
        )

    cod_seg = CODIGOS_CLASE_I["actor_sesion"]
    for item in clase_i["actor_sesion"]:  # type: ignore[attr-defined]
        tbl = item["tabla"]
        col = item["columna"]
        nullable = bool(item.get("nullable"))
        if item.get("en_insert", True):
            nombre_ins = item.get("sufijo_ins") or f"actor_sesion_{col}_ins"
            cond_null = f"NEW.{col} IS NOT NULL\n AND " if nullable else ""
            bloques.append(
                f"CREATE TRIGGER trg_{tbl}__{nombre_ins} BEFORE INSERT ON {tbl}\n"
                f"WHEN {cond_null}NEW.{col} IS NOT {SQL_ACTOR_SESION_ACTIVA}\n"
                f"BEGIN\n"
                f"  SELECT RAISE(ABORT, '{cod_seg}: {tbl}.{col}: el actor debe coincidir con el usuario de la sesion activa');\n"
                f"END;"
            )
        if item.get("en_update", False):
            bloques.append(
                f"CREATE TRIGGER trg_{tbl}__actor_sesion_{col}_upd BEFORE UPDATE OF {col} ON {tbl}\n"
                f"WHEN NEW.{col} IS NOT NULL\n"
                f" AND NEW.{col} IS NOT OLD.{col}\n"
                f" AND NEW.{col} IS NOT {SQL_ACTOR_SESION_ACTIVA}\n"
                f"BEGIN\n"
                f"  SELECT RAISE(ABORT, '{cod_seg}: {tbl}.{col}: el actor debe coincidir con el usuario de la sesion activa');\n"
                f"END;"
            )

    bloques.append("-- ===== Clase II y III · Reglas especificas de integridad y negocio =====")
    for esp in especificos_def["disparadores"]:  # type: ignore[attr-defined]
        sql_esp = str(esp["sql"]).strip()
        if esp.get("codigo_error"):
            sql_esp = _prefijar_raise_si_falta(sql_esp, str(esp["codigo_error"]))
        bloques.append(sql_esp)

    resultado = "\n\n".join(bloques) + "\n"
    _validar_todos_raise_con_codigo(resultado)
    return resultado


def escribir_lf(ruta: pathlib.Path, contenido: str) -> None:
    ruta.parent.mkdir(parents=True, exist_ok=True)
    tmp = ruta.with_suffix(ruta.suffix + ".tmp")
    with tmp.open("w", encoding="utf-8", newline="\n") as fh:
        fh.write(contenido.replace("\r\n", "\n"))
    os.replace(tmp, ruta)


def _cargar_construir_base(raiz: pathlib.Path):
    ruta_mod = raiz / "database" / "sqlite" / "pruebas" / "construir_base.py"
    spec = importlib.util.spec_from_file_location("construir_base", ruta_mod)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def _sha256_archivo(ruta: pathlib.Path) -> str:
    return hashlib.sha256(ruta.read_bytes()).hexdigest()


def emitir_todo(
    raiz: pathlib.Path,
    dir_sql_destino: pathlib.Path,
    dir_despliegue_destino: pathlib.Path,
) -> dict[str, object]:
    dir_def = raiz / "tools" / "generador-esquema" / "definiciones"
    ruta_xlsx = raiz / "database" / "diccionario-datos-caja-ahorro.xlsx"

    tablas_def = json.loads((dir_def / "tablas_base.json").read_text(encoding="utf-8"))
    clase_i = json.loads((dir_def / "clase_i.json").read_text(encoding="utf-8"))
    especificos_def = json.loads((dir_def / "disparadores_especificos.json").read_text(encoding="utf-8"))
    vistas_sql = (dir_def / "vistas.sql").read_text(encoding="utf-8")
    semilla_sql = (dir_def / "semilla.sql").read_text(encoding="utf-8")

    if "'now'" in vistas_sql.lower() or "current_date" in vistas_sql.lower() or "current_timestamp" in vistas_sql.lower():
        raise AssertionError("04_vistas.sql no puede contener 'now' ni CURRENT_* (ADR-036 / U-02 CA-4)")

    validar_diccionario_vs_tablas(ruta_xlsx, tablas_def)

    pragmas_origen = raiz / "database" / "sqlite" / "00_pragmas.sql"
    if not pragmas_origen.exists():
        raise FileNotFoundError(f"Falta archivo base {pragmas_origen}")

    dir_sql_destino.mkdir(parents=True, exist_ok=True)
    if (dir_sql_destino / "00_pragmas.sql").resolve() != pragmas_origen.resolve():
        shutil.copy2(pragmas_origen, dir_sql_destino / "00_pragmas.sql")

    escribir_lf(dir_sql_destino / "01_tablas.sql", generar_01_tablas(tablas_def))
    escribir_lf(dir_sql_destino / "02_indices.sql", generar_02_indices(tablas_def))
    escribir_lf(dir_sql_destino / "03_disparadores.sql", generar_03_disparadores(tablas_def, clase_i, especificos_def))
    escribir_lf(dir_sql_destino / "04_vistas.sql", vistas_sql)
    escribir_lf(dir_sql_destino / "05_semilla.sql", semilla_sql)

    construir = _cargar_construir_base(raiz)
    resumen = construir.construir_base(
        dir_sql_destino,
        dir_sql_destino / "schema_completo.sql",
        dir_sql_destino / "caja-inicial.db",
    )

    dir_despliegue_destino.mkdir(parents=True, exist_ok=True)
    shutil.copy2(pragmas_origen, dir_despliegue_destino / "00_pragmas.sql")
    shutil.copy2(dir_sql_destino / "schema_completo.sql", dir_despliegue_destino / "schema_completo.sql")
    shutil.copy2(dir_sql_destino / "caja-inicial.db", dir_despliegue_destino / "caja-inicial.db")

    manifiesto = {
        "unidad": "U-02",
        "user_version": construir.USER_VERSION,
        "application_id": construir.APPLICATION_ID,
        "conteos": {
            "tablas": resumen["tablas"],
            "without_rowid": resumen["without_rowid"],
            "vistas": resumen["vistas"],
            "disparadores": resumen["disparadores"],
            "indices_explicitos": resumen["indices_explicitos"],
            "bitacora_inicial": resumen["bitacora_inicial"],
            "filas_maestras": resumen["filas_maestras"],
            "filas_totales": resumen["filas_totales"],
        },
        "sha256": {
            "00_pragmas.sql": _sha256_archivo(dir_despliegue_destino / "00_pragmas.sql"),
            "01_tablas.sql": _sha256_archivo(dir_sql_destino / "01_tablas.sql"),
            "02_indices.sql": _sha256_archivo(dir_sql_destino / "02_indices.sql"),
            "03_disparadores.sql": _sha256_archivo(dir_sql_destino / "03_disparadores.sql"),
            "04_vistas.sql": _sha256_archivo(dir_sql_destino / "04_vistas.sql"),
            "05_semilla.sql": _sha256_archivo(dir_sql_destino / "05_semilla.sql"),
            "schema_completo.sql": str(resumen["sha256_schema"]),
        },
    }
    escribir_lf(dir_despliegue_destino / "manifiesto.json", json.dumps(manifiesto, ensure_ascii=False, indent=2) + "\n")

    catalogo = {
        "codigos_clase_i": CODIGOS_CLASE_I,
        "resumen": {
            "clase_i": resumen["disparadores"] - len(especificos_def["disparadores"]),  # type: ignore[operator]
            "clase_ii": sum(1 for d in especificos_def["disparadores"] if d["clase"] == "II"),  # type: ignore[attr-defined]
            "clase_iii": sum(1 for d in especificos_def["disparadores"] if d["clase"] == "III"),  # type: ignore[attr-defined]
            "total": resumen["disparadores"],
        },
        "especificos": [
            {
                "nombre": d["nombre"],
                "tabla": d["tabla"],
                "clase": d["clase"],
                "codigo_error": d.get("codigo_error"),
                "unidad_propietaria": d["unidad_propietaria"],
                "regla": d["regla"],
            }
            for d in especificos_def["disparadores"]  # type: ignore[attr-defined]
        ],
    }
    escribir_lf(
        dir_despliegue_destino / "catalogo_disparadores.json",
        json.dumps(catalogo, ensure_ascii=False, indent=2) + "\n",
    )
    return resumen


def _verificar_paridad_sqlite(db_a: pathlib.Path, db_b: pathlib.Path) -> None:
    def _sha256_texto(v: object) -> str | None:
        return None if v is None else hashlib.sha256(str(v).encode("utf-8")).hexdigest()

    cn_a = sqlite3.connect(f"file:{db_a}?mode=ro", uri=True)
    cn_b = sqlite3.connect(f"file:{db_b}?mode=ro", uri=True)
    for c in (cn_a, cn_b):
        c.create_function("sha256", 1, _sha256_texto, deterministic=True)
    try:
        objs_a = set(cn_a.execute("SELECT type, name, sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchall())
        objs_b = set(cn_b.execute("SELECT type, name, sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'").fetchall())
        if objs_a != objs_b:
            raise AssertionError(
                f"Desfase estructural sqlite_master: solo_versionado={len(objs_a - objs_b)}, solo_generado={len(objs_b - objs_a)}"
            )

        tablas = [r[0] for r in cn_a.execute("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name").fetchall()]
        for t in tablas:
            if t == "aud_bitacora_auditoria":
                # Ignora fecha_hora_utc y cadena de hashes dependiente del timestamp (U-02 CA-1)
                cols = "sesion_usuario_id, politica_retencion_id, tabla, registro_id, accion, valor_anterior, valor_nuevo"
                fa = cn_a.execute(f"SELECT {cols} FROM {t} ORDER BY evento_id").fetchall()
                fb = cn_b.execute(f"SELECT {cols} FROM {t} ORDER BY evento_id").fetchall()
            else:
                fa = cn_a.execute(f'SELECT * FROM "{t}"').fetchall()
                fb = cn_b.execute(f'SELECT * FROM "{t}"').fetchall()
                fa.sort(key=repr)
                fb.sort(key=repr)
            if fa != fb:
                raise AssertionError(f"Desfase de datos en tabla {t}: filas_versionadas={len(fa)} vs regeneradas={len(fb)}")

        for eti, cn in (("versionado", cn_a), ("regenerado", cn_b)):
            if cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
                raise AssertionError(f"v_aud_cadena_rota no esta vacia en {eti}")
    finally:
        cn_a.close()
        cn_b.close()


def verificar_reproducibilidad(raiz: pathlib.Path) -> int:
    dir_sql_repo = raiz / "database" / "sqlite"
    dir_despliegue_repo = raiz / "sqlite"

    with tempfile.TemporaryDirectory(prefix="sicafin-u02-verif-") as tmp:
        tmp_path = pathlib.Path(tmp)
        dir_sql_tmp = tmp_path / "database_sqlite"
        dir_desp_tmp = tmp_path / "sqlite"
        resumen = emitir_todo(raiz, dir_sql_tmp, dir_desp_tmp)

        archivos_sql = list(ARCHIVOS_GENERADOS_SQL) + ["schema_completo.sql"]
        for nombre in archivos_sql:
            b_repo = (dir_sql_repo / nombre).read_bytes()
            b_gen = (dir_sql_tmp / nombre).read_bytes()
            if b_repo != b_gen:
                raise AssertionError(f"Divergencia en database/sqlite/{nombre} frente al generador")

        for nombre in ("00_pragmas.sql", "schema_completo.sql", "manifiesto.json", "catalogo_disparadores.json"):
            b_repo = (dir_despliegue_repo / nombre).read_bytes()
            if nombre.endswith(".json"):
                # Git en Windows (core.autocrlf=true) puede convertir JSON a CRLF al hacer checkout.
                b_repo = b_repo.replace(b"\r\n", b"\n")
            b_gen = (dir_desp_tmp / nombre).read_bytes()
            if b_repo != b_gen:
                raise AssertionError(f"Divergencia en sqlite/{nombre} frente al generador")

        _verificar_paridad_sqlite(dir_sql_repo / "caja-inicial.db", dir_sql_tmp / "caja-inicial.db")
        _verificar_paridad_sqlite(dir_despliegue_repo / "caja-inicial.db", dir_desp_tmp / "caja-inicial.db")

    print(
        "[PASS] Regeneracion reproducible verificada: "
        f"{resumen['tablas']} tablas ({resumen['without_rowid']} WITHOUT ROWID), "
        f"{resumen['vistas']} vistas, {resumen['disparadores']} disparadores, "
        f"{resumen['indices_explicitos']} indices, {resumen['bitacora_inicial']} bitacora, "
        f"{resumen['filas_totales']} filas totales"
    )
    return 0


def main(argv: list[str] | None = None) -> int:
    raiz = pathlib.Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description="Generador reproducible del esquema SQLite (U-02 / SCRUM-156).")
    parser.add_argument(
        "--verificar",
        action="store_true",
        help="Regenera en temporal y verifica paridad exacta sin modificar los archivos versionados.",
    )
    args = parser.parse_args(argv)

    if args.verificar:
        return verificar_reproducibilidad(raiz)

    resumen = emitir_todo(raiz, raiz / "database" / "sqlite", raiz / "sqlite")
    print("Esquema SQLite y artefactos sqlite/ generados correctamente:")
    for clave, valor in resumen.items():
        print(f"  {clave}: {valor}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
