#!/usr/bin/env python3
"""Hook PreToolUse para Antigravity y Claude Code: bloquea secretos, rutas protegidas y comandos git inseguros."""

from __future__ import annotations

import json
import os
import pathlib
import posixpath
import re
import sys

REPO_RAIZ = pathlib.Path(__file__).resolve().parents[2]

HERRAMIENTAS_COMANDO = {"run_command", "bash", "execute_command"}
HERRAMIENTAS_LECTURA = {"read_file", "view_file", "read"}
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

CARPETAS_PLANIFICACION = (
    "00_gobernanza",
    "01_diagramas",
    "02_planificacion",
    "03_datos",
    "07_especificaciones_ia",
    "08_agentes",
    "10_producto",
    "leyes",
)

GIT_CON_VALOR = {"-c", "-C", "--git-dir", "--work-tree", "--namespace", "--super-prefix", "--config-env"}
COMMIT_CON_VALOR = {
    "-m",
    "--message",
    "-F",
    "--file",
    "-C",
    "--reuse-message",
    "-c",
    "--reedit-message",
    "-t",
    "--template",
    "--author",
    "--date",
    "--cleanup",
    "--fixup",
    "--squash",
}
PUSH_CON_VALOR = {"-o", "--push-option", "--repo", "--receive-pack", "--exec", "--recurse-submodules"}
RE_UNIDADES_WIN = re.compile(r"^[a-zA-Z]:/")


def _normalizar_texto_ruta(ruta: str) -> str:
    limpia = ruta.strip().strip('"').strip("'").replace("\\", "/")
    while "//" in limpia and not limpia.startswith("//"):
        limpia = limpia.replace("//", "/")
    return limpia


def _es_absoluta(ruta_norm: str) -> bool:
    return ruta_norm.startswith("/") or bool(RE_UNIDADES_WIN.match(ruta_norm))


def _norm_posix(ruta_norm: str) -> str:
    if RE_UNIDADES_WIN.match(ruta_norm):
        unidad = ruta_norm[:2]
        resto = posixpath.normpath(ruta_norm[2:])
        if not resto.startswith("/"):
            resto = "/" + resto
        return f"{unidad}{resto}"
    return posixpath.normpath(ruta_norm)


def _es_subruta(candidata: str, base: str) -> bool:
    return candidata == base or candidata.startswith(base + "/")


def _resolver_rutas(ruta_cruda: str, payload: dict[str, object]) -> tuple[str, str]:
    """Devuelve (ruta_relativa_repo, ruta_absoluta_normalizada) en minusculas."""
    p = _normalizar_texto_ruta(ruta_cruda).lower()
    repo_norm = _norm_posix(_normalizar_texto_ruta(str(REPO_RAIZ)).lower()).rstrip("/")

    cwd_raw = payload.get("cwd")
    cwd_norm = _norm_posix(_normalizar_texto_ruta(cwd_raw).lower()).rstrip("/") if isinstance(cwd_raw, str) and cwd_raw.strip() else repo_norm

    raices: list[str] = [repo_norm]
    ws = payload.get("workspacePaths")
    if isinstance(ws, list):
        for item in ws:
            if isinstance(item, str) and item.strip():
                w_norm = _norm_posix(_normalizar_texto_ruta(item).lower()).rstrip("/")
                if w_norm not in raices:
                    raices.append(w_norm)
    if not _es_subruta(cwd_norm, repo_norm) and cwd_norm not in raices:
        raices.append(cwd_norm)

    if _es_absoluta(p):
        abs_norm = _norm_posix(p)
    else:
        abs_norm = _norm_posix(f"{cwd_norm}/{p}")

    rel = ""
    raices_ordenadas = sorted(raices, key=len, reverse=True)
    encontrada = False
    for raiz in raices_ordenadas:
        if abs_norm == raiz:
            rel = ""
            encontrada = True
            break
        if abs_norm.startswith(raiz + "/"):
            rel = abs_norm[len(raiz) + 1 :]
            encontrada = True
            break

    if not encontrada:
        if "/sicafin/" in abs_norm:
            rel = abs_norm.split("/sicafin/", 1)[1]
        elif not _es_absoluta(p):
            rel = posixpath.normpath(p).lstrip("./")
        else:
            rel = abs_norm

    return rel, abs_norm


def _es_secreto(abs_norm: str) -> bool:
    nombre = posixpath.basename(abs_norm)
    if not nombre:
        return False
    if nombre == ".env" or nombre.startswith(".env."):
        return True
    return nombre.endswith((".key", ".pfx", ".pem", ".p12"))


def _es_ruta_protegida(rel: str, abs_norm: str) -> str | None:
    nombre = posixpath.basename(abs_norm)
    if rel == "database" or rel.startswith("database/"):
        return "database/"
    if rel == "docs/licencias_terceros.md":
        return "docs/LICENCIAS_TERCEROS.md"
    if nombre == "packages.lock.json":
        return "packages.lock.json"
    if rel == "directory.packages.props" or nombre == "directory.packages.props":
        return "Directory.Packages.props"
    for carpeta in CARPETAS_PLANIFICACION:
        if rel == carpeta or rel.startswith(carpeta + "/") or rel.startswith(f"../{carpeta}/"):
            return f"{carpeta}/"
        if re.search(rf"(?:^|/)planificacion/{re.escape(carpeta)}(?:/|$)", abs_norm):
            return f"Planificacion/{carpeta}/"
    return None


def _dividir_segmentos_shell(cmd: str) -> list[str]:
    segmentos: list[str] = []
    actual: list[str] = []
    en_simple = False
    en_doble = False
    escape = False
    i = 0
    n = len(cmd)
    while i < n:
        ch = cmd[i]
        if escape:
            actual.append(ch)
            escape = False
            i += 1
            continue
        if ch == "\\" and en_doble and i + 1 < n and cmd[i + 1] in ('"', "\\", "$", "`"):
            escape = True
            actual.append(ch)
            i += 1
            continue
        if ch == "'" and not en_doble:
            en_simple = not en_simple
            actual.append(ch)
            i += 1
            continue
        if ch == '"' and not en_simple:
            en_doble = not en_doble
            actual.append(ch)
            i += 1
            continue
        if not en_simple and not en_doble:
            if cmd[i : i + 2] in ("&&", "||"):
                seg = "".join(actual).strip()
                if seg:
                    segmentos.append(seg)
                actual = []
                i += 2
                continue
            if ch == "&" and (i == 0 or cmd[i - 1] != ">") and (i + 1 >= n or cmd[i + 1] != ">"):
                seg = "".join(actual).strip()
                if seg:
                    segmentos.append(seg)
                actual = []
                i += 1
                continue
            if ch in (";", "|", "\n", "\r"):
                seg = "".join(actual).strip()
                if seg:
                    segmentos.append(seg)
                actual = []
                i += 1
                continue
        actual.append(ch)
        i += 1
    seg = "".join(actual).strip()
    if seg:
        segmentos.append(seg)
    return segmentos


def _tokenizar_segmento(seg: str) -> list[str]:
    tokens: list[str] = []
    actual: list[str] = []
    en_simple = False
    en_doble = False
    tiene_token = False
    i = 0
    n = len(seg)
    while i < n:
        ch = seg[i]
        if ch == "\\" and en_doble and i + 1 < n and cmd_escape(seg[i + 1]):
            actual.append(seg[i + 1])
            tiene_token = True
            i += 2
            continue
        if ch == "'" and not en_doble:
            en_simple = not en_simple
            tiene_token = True
            i += 1
            continue
        if ch == '"' and not en_simple:
            en_doble = not en_doble
            tiene_token = True
            i += 1
            continue
        if not en_simple and not en_doble and ch.isspace():
            if tiene_token:
                tokens.append("".join(actual))
                actual = []
                tiene_token = False
            i += 1
            continue
        actual.append(ch)
        tiene_token = True
        i += 1
    if tiene_token:
        tokens.append("".join(actual))
    return tokens


def cmd_escape(ch: str) -> bool:
    return ch in ('"', "\\")


def _rama_actual_git(cwd_raw: object, dir_override: str | None = None) -> str | None:
    bases: list[pathlib.Path] = []
    if dir_override:
        p_ov = pathlib.Path(dir_override)
        if not p_ov.is_absolute() and isinstance(cwd_raw, str) and cwd_raw.strip():
            p_ov = pathlib.Path(cwd_raw) / p_ov
        bases.append(p_ov)
    if isinstance(cwd_raw, str) and cwd_raw.strip():
        bases.append(pathlib.Path(cwd_raw))
    bases.append(REPO_RAIZ)
    for base in bases:
        try:
            cur = base.resolve()
        except OSError:
            continue
        for candidato in (cur, *cur.parents):
            head = candidato / ".git" / "HEAD"
            if head.is_file():
                try:
                    txt = head.read_text(encoding="utf-8", errors="ignore").strip()
                except OSError:
                    return None
                if txt.startswith("ref:"):
                    ref = txt[4:].strip()
                    if ref.startswith("refs/heads/"):
                        return ref[len("refs/heads/") :].lower()
                    return ref.lower()
                return None
    return None


def _refspec_apunta_master(refspec: str, rama_actual: str | None) -> tuple[bool, bool]:
    forzado_mas = refspec.startswith("+")
    limpio = refspec.lstrip("+")
    destino = limpio.split(":", 1)[1] if ":" in limpio else limpio
    dest_norm = destino.strip().lower()
    if dest_norm in {"master", "refs/heads/master"}:
        return True, forzado_mas
    if dest_norm in {"head", "@"} and rama_actual == "master":
        return True, forzado_mas
    return False, forzado_mas


def _evaluar_tokens_git(tokens: list[str], cwd_raw: object) -> str | None:
    if not tokens:
        return None
    idx = 0
    while idx < len(tokens) and (
        tokens[idx] == "&" or ("=" in tokens[idx] and not tokens[idx].startswith("-"))
    ):
        idx += 1
    if idx < len(tokens) and tokens[idx].lower() == "env":
        idx += 1
        while idx < len(tokens) and (tokens[idx] == "&" or "=" in tokens[idx]):
            idx += 1
    if idx >= len(tokens):
        return None

    exe = posixpath.basename(tokens[idx].replace("\\", "/")).lower()
    if exe in {"cmd", "cmd.exe", "pwsh", "pwsh.exe", "powershell", "powershell.exe"}:
        for j in range(idx + 1, len(tokens) - 1):
            if tokens[j].lower() in {"/c", "-c", "-command"}:
                return _evaluar_comando(" ".join(tokens[j + 1 :]), cwd_raw)
        return None

    if exe not in {"git", "git.exe"}:
        return None

    dir_override: str | None = None
    i = idx + 1
    while i < len(tokens):
        tok = tokens[i]
        if tok == "--":
            i += 1
            break
        if tok == "-C" and i + 1 < len(tokens):
            dir_override = tokens[i + 1]
            i += 2
            continue
        if tok.startswith("-C") and len(tok) > 2:
            dir_override = tok[2:]
            i += 1
            continue
        if tok in GIT_CON_VALOR:
            i += 2
            continue
        if tok.startswith("-c") and len(tok) > 2:
            i += 1
            continue
        if any(tok.startswith(f + "=") for f in GIT_CON_VALOR if f.startswith("--")):
            i += 1
            continue
        if tok.startswith("-"):
            i += 1
            continue
        break

    if i >= len(tokens):
        return None

    subcmd = tokens[i].lower()
    args = tokens[i + 1 :]

    if subcmd == "commit":
        j = 0
        while j < len(args):
            tok = args[j]
            if tok == "--":
                break
            if tok == "--no-verify":
                return "git commit con --no-verify está prohibido."
            if tok in COMMIT_CON_VALOR:
                j += 2
                continue
            if tok.startswith("--"):
                j += 1
                continue
            if tok.startswith("-") and len(tok) > 1:
                salto_siguiente = False
                for pos, ch in enumerate(tok[1:]):
                    if ch == "n":
                        return "git commit con -n (--no-verify) está prohibido."
                    if ch in "uS":
                        break
                    if ch in "mFCct":
                        if pos == len(tok[1:]) - 1:
                            salto_siguiente = True
                        break
                j += 2 if salto_siguiente else 1
                continue
            j += 1
        return None

    if subcmd == "push":
        tiene_force = False
        tiene_lease = False
        posicionales: list[str] = []
        solo_posicionales = False
        j = 0
        while j < len(args):
            tok = args[j]
            if solo_posicionales:
                posicionales.append(tok)
                j += 1
                continue
            if tok == "--":
                solo_posicionales = True
                j += 1
                continue
            if tok == "--force":
                tiene_force = True
                j += 1
                continue
            if tok == "--force-with-lease" or tok.startswith("--force-with-lease="):
                tiene_lease = True
                j += 1
                continue
            if tok in PUSH_CON_VALOR:
                j += 2
                continue
            if tok.startswith("--"):
                j += 1
                continue
            if tok.startswith("-") and len(tok) > 1:
                salto_siguiente = False
                for pos, ch in enumerate(tok[1:]):
                    if ch == "f":
                        tiene_force = True
                    if ch == "o":
                        if pos == len(tok[1:]) - 1:
                            salto_siguiente = True
                        break
                j += 2 if salto_siguiente else 1
                continue
            posicionales.append(tok)
            j += 1

        rama_actual = _rama_actual_git(cwd_raw, dir_override)
        refspecs = posicionales[1:] if len(posicionales) >= 2 else posicionales
        apunta_master = False
        forzado_refspec = False
        for ref in refspecs:
            es_m, mas_m = _refspec_apunta_master(ref, rama_actual)
            if es_m:
                apunta_master = True
                if mas_m:
                    forzado_refspec = True

        if apunta_master and (tiene_force or forzado_refspec or tiene_lease):
            return "git push forzado hacia master está prohibido."

        if (tiene_force or tiene_lease) and len(posicionales) <= 1 and not apunta_master:
            if rama_actual == "master":
                return "git push forzado desde la rama master está prohibido."

    return None


def _evaluar_comando(cmd: str, cwd_raw: object) -> str | None:
    if re.search(r"co-authored-by", cmd, re.IGNORECASE):
        return "Se prohíbe incluir Co-Authored-By o atribución IA en comandos o commits."
    for seg in _dividir_segmentos_shell(cmd):
        tokens = _tokenizar_segmento(seg)
        motivo = _evaluar_tokens_git(tokens, cwd_raw)
        if motivo:
            return motivo
    return None


def _extraer_ruta(args: dict[str, object]) -> str | None:
    for clave in CLAVES_RUTA:
        val = args.get(clave)
        if isinstance(val, str) and val.strip():
            return val.strip()
    return None


def _extraer_comando(args: dict[str, object]) -> str | None:
    for clave in ("CommandLine", "command", "cmd", "commandLine"):
        val = args.get(clave)
        if isinstance(val, str) and val.strip():
            return val
    return None


def _responder(es_antigravity: bool, decision: str, reason: str | None = None) -> int:
    if es_antigravity:
        salida: dict[str, object] = {"decision": decision}
        if reason and decision != "allow":
            salida["reason"] = reason
        sys.stdout.write(json.dumps(salida, ensure_ascii=False) + "\n")
        return 0
    if decision in ("deny", "ask"):
        if reason:
            sys.stderr.write(f"[guard_seguridad] {reason}\n")
        return 2
    return 0


def main() -> int:
    crudo = sys.stdin.read()
    if not crudo.strip():
        sys.stdout.write('{"decision": "allow"}\n')
        return 0
    try:
        payload = json.loads(crudo)
    except json.JSONDecodeError:
        sys.stdout.write('{"decision": "allow"}\n')
        return 0

    if not isinstance(payload, dict):
        sys.stdout.write('{"decision": "allow"}\n')
        return 0

    es_antigravity = isinstance(payload.get("toolCall"), dict)
    if es_antigravity:
        tc = payload["toolCall"]
        herramienta = str(tc.get("name", "")).strip().lower()
        args = tc.get("args") if isinstance(tc.get("args"), dict) else {}
    else:
        herramienta = str(payload.get("tool_name", "")).strip().lower()
        args = payload.get("tool_input") if isinstance(payload.get("tool_input"), dict) else {}

    if herramienta in HERRAMIENTAS_COMANDO:
        cmd = _extraer_comando(args)
        if cmd:
            motivo = _evaluar_comando(cmd, payload.get("cwd"))
            if motivo:
                return _responder(es_antigravity, "deny", motivo)
        return _responder(es_antigravity, "allow")

    es_lectura = herramienta in HERRAMIENTAS_LECTURA
    es_escritura = herramienta in HERRAMIENTAS_ESCRITURA
    if not (es_lectura or es_escritura):
        return _responder(es_antigravity, "allow")

    ruta_cruda = _extraer_ruta(args)
    if not ruta_cruda:
        return _responder(es_antigravity, "allow")

    rel, abs_norm = _resolver_rutas(ruta_cruda, payload)

    if _es_secreto(abs_norm):
        return _responder(
            es_antigravity,
            "deny",
            f"Acceso bloqueado a archivo de secretos: {ruta_cruda}",
        )

    if es_escritura:
        ruta_protegida = _es_ruta_protegida(rel, abs_norm)
        if ruta_protegida and os.environ.get("SICAFIN_EXCEPCION_AUTORIZADA") != "1":
            return _responder(
                es_antigravity,
                "ask",
                f"Ruta protegida ({ruta_protegida}): requiere autorización explícita o SICAFIN_EXCEPCION_AUTORIZADA=1.",
            )

    return _responder(es_antigravity, "allow")


if __name__ == "__main__":
    sys.exit(main())
