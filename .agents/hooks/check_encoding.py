#!/usr/bin/env python3
"""Hook PostToolUse para Antigravity y Claude Code: verifica BOM UTF-8 y fines de línea sin bloquear."""

from __future__ import annotations

import json
import os
import posixpath
import sys

REPO_RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
HERRAMIENTAS_ESCRITURA = {
    "edit_file",
    "write_file",
    "edit",
    "write",
    "multiedit",
    "notebookedit",
    "replace_file_content",
    "multi_replace_file_content",
    "write_to_file",
    "create_new_file",
    "apply_patch",
}
CLAVES_RUTA = (
    "Path",
    "path",
    "file_path",
    "TargetFile",
    "target_file",
    "AbsolutePath",
    "notebook_path",
    "FilePath",
)
BOM_UTF8 = b"\xef\xbb\xbf"


def _norm_slash(texto: str) -> str:
    return texto.strip().strip('"').strip("'").replace("\\", "/")


def _resolver_archivo(ruta_cruda: str, payload: dict[str, object]) -> tuple[str, str, str]:
    limpia = _norm_slash(ruta_cruda)
    if not os.path.isabs(limpia):
        base = REPO_RAIZ
        cwd_raw = payload.get("cwd")
        if isinstance(cwd_raw, str) and cwd_raw.strip():
            base = cwd_raw
        else:
            ws = payload.get("workspacePaths")
            if isinstance(ws, list) and ws and isinstance(ws[0], str) and ws[0].strip():
                base = ws[0]
        ruta_abs = os.path.normpath(os.path.join(base, limpia))
    else:
        ruta_abs = os.path.normpath(limpia)

    abs_norm = ruta_abs.replace("\\", "/").lower()
    rel = abs_norm
    raices = [REPO_RAIZ.replace("\\", "/").lower().rstrip("/")]
    cwd_raw = payload.get("cwd")
    if isinstance(cwd_raw, str) and cwd_raw.strip():
        raices.append(_norm_slash(cwd_raw).lower().rstrip("/"))
    for raiz in sorted(raices, key=len, reverse=True):
        if abs_norm.startswith(raiz + "/"):
            rel = abs_norm[len(raiz) + 1 :]
            break
    return ruta_abs, posixpath.normpath(rel), abs_norm


def _es_workflow_yml(ruta: str) -> bool:
    idx = ruta.find(".github/workflows/")
    if idx < 0:
        return False
    if idx > 0 and ruta[idx - 1] != "/":
        return False
    resto = ruta[idx + len(".github/workflows/") :]
    return bool(resto) and "/" not in resto and resto.endswith(".yml")


def _es_sql_modelo(ruta: str) -> bool:
    idx = ruta.find("database/sqlite/")
    if idx < 0:
        return False
    if idx > 0 and ruta[idx - 1] != "/":
        return False
    return ruta.endswith(".sql")


def _verificar_archivo(ruta_abs: str, rel_norm: str, abs_norm: str) -> list[str]:
    es_cs = rel_norm.endswith(".cs")
    es_sql_modelo = _es_sql_modelo(rel_norm) or _es_sql_modelo(abs_norm)
    es_workflow = _es_workflow_yml(rel_norm) or _es_workflow_yml(abs_norm)
    es_lf_utf8 = rel_norm.endswith((".md", ".json", ".py")) or abs_norm.endswith((".md", ".json", ".py"))

    if not (es_cs or es_sql_modelo or es_workflow or es_lf_utf8):
        return []

    try:
        with open(ruta_abs, "rb") as fh:
            datos = fh.read()
    except OSError:
        return []

    tiene_bom = datos.startswith(BOM_UTF8)
    crlf = datos.count(b"\r\n")
    lf_suelto = datos.count(b"\n") - crlf
    cr_suelto = datos.count(b"\r") - crlf
    problemas: list[str] = []

    if es_cs:
        if not tiene_bom:
            problemas.append("agregar BOM UTF-8")
        if lf_suelto > 0 or cr_suelto > 0:
            problemas.append(f"convertir a CRLF ({lf_suelto} LF suelto)")
    elif es_sql_modelo or es_lf_utf8:
        if tiene_bom:
            problemas.append("quitar BOM UTF-8")
        if crlf > 0 or cr_suelto > 0:
            problemas.append(f"convertir a LF puro ({crlf} CRLF)")
    elif es_workflow:
        if tiene_bom:
            problemas.append("quitar BOM UTF-8")
        if lf_suelto > 0 or cr_suelto > 0:
            problemas.append(f"convertir a CRLF ({lf_suelto} LF suelto)")

    return problemas


def _extraer_ruta(args: dict[str, object]) -> str | None:
    for clave in CLAVES_RUTA:
        val = args.get(clave)
        if isinstance(val, str) and val.strip():
            return val.strip()
    return None


def main() -> int:
    crudo = sys.stdin.read()
    es_claude_code = False
    try:
        payload = json.loads(crudo) if crudo.strip() else {}
    except json.JSONDecodeError:
        payload = {}

    if isinstance(payload, dict):
        es_antigravity = isinstance(payload.get("toolCall"), dict)
        es_claude_code = ("tool_name" in payload) and not es_antigravity
        if es_antigravity:
            tc = payload["toolCall"]
            herramienta = str(tc.get("name", "")).strip().lower()
            args = tc.get("args") if isinstance(tc.get("args"), dict) else {}
        else:
            herramienta = str(payload.get("tool_name", "")).strip().lower()
            args = payload.get("tool_input") if isinstance(payload.get("tool_input"), dict) else {}

        if herramienta in HERRAMIENTAS_ESCRITURA:
            ruta_cruda = _extraer_ruta(args)
            if ruta_cruda:
                ruta_abs, rel_norm, abs_norm = _resolver_archivo(ruta_cruda, payload)
                if os.path.isfile(ruta_abs):
                    problemas = _verificar_archivo(ruta_abs, rel_norm, abs_norm)
                    if problemas:
                        sys.stderr.write(
                            f"[check_encoding] {ruta_cruda}: {', '.join(problemas)}.\n"
                        )

    if not es_claude_code:
        sys.stdout.write("{}\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
